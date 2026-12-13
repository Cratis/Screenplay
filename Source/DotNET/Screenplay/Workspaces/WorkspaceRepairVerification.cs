// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Workspaces;

internal static class WorkspaceRepairVerification
{
    // Weak keys are snapshot-local, including attachments. Values contain no candidates or write plans.
    // Each key comes from an actual diagnostic and occurrence, so storage is bounded by the snapshot.
    static readonly ConditionalWeakTable<ScreenplayWorkspace, Verification> _verification = [];

    internal static int TransactionCount(ScreenplayWorkspace workspace) => _verification.GetOrCreateValue(workspace).Transactions;

    internal static WorkspaceAuthoringResult Propose(ScreenplayWorkspace workspace, WorkspaceAuthoringRequest request)
    {
        Interlocked.Increment(ref _verification.GetOrCreateValue(workspace).Transactions);
        return workspace.ProposeAuthoring(request);
    }

    internal static WorkspaceAuthoringResult Verify(WorkspaceSyntaxIndex index, WorkspaceDiagnosticRepair repair, WorkspaceAuthoringRequest request)
    {
        var result = VerifyTransaction(index, repair, request);

        // Only publish verdicts for the discovery recipe, not auxiliary edits or alternate formatting.
        if (MatchesDiscoveryRecipe(request, repair.RequiredFormatting))
        {
            _verification.GetOrCreateValue(index.Workspace).Subjects.GetOrAdd(
                (repair.Subject, repair.DiagnosticCode, request.Validation, request.ReferencePolicy),
                static (_, value) => new Lazy<Verdict>(value),
                Verdict.From(result));
        }

        return result;
    }

    internal static ImmutableArray<WorkspaceDiagnosticRepair> Discover(WorkspaceSyntaxIndex index, WorkspaceDiagnosticRepair repair, bool verifyRepair)
    {
        if (!verifyRepair)
        {
            return [repair];
        }

        var workspace = index.Workspace;
        var request = new WorkspaceAuthoringRequest
        {
            ExpectedRevision = workspace.Revision,
            ExpectedCatalogRevision = workspace.IdentityCatalog.Revision,
            Validation = WorkspaceAuthoringValidation.Authoring,
            Formatting = repair.RequiredFormatting
        };
        var verdict = _verification.GetOrCreateValue(workspace).Subjects.GetOrAdd(
            (repair.Subject, repair.DiagnosticCode, request.Validation, request.ReferencePolicy),
            static (_, state) => new Lazy<Verdict>(() => Verdict.From(VerifyTransaction(state.Index, state.Repair, state.Request))),
            (Index: index, Repair: repair, Request: request)).Value;

        return verdict.Accepted ? [repair] : [];
    }

    internal static WorkspaceAuthoringResult RequireComments(WorkspaceAuthoringResult result)
    {
        if (result.Accepted && !SameComments(result.WritePlan!))
        {
            return Refuse(result, WorkspaceConflictKind.RepairWouldDropComments, "The proposal must preserve each comment exactly once; it would drop or duplicate comments in the touched documents.");
        }

        return result;
    }

    internal static WorkspaceAuthoringResult Refuse(WorkspaceAuthoringResult result, WorkspaceConflictKind kind, string message) => result with
    {
        Workspace = null,
        WritePlan = null,
        Conflicts = [new WorkspaceConflict { Kind = kind, Message = message }]
    };

    internal static bool SameModel(ScreenplayWorkspace before, ScreenplayWorkspace after) =>
        before.Compilation.Value is { } original && after.Compilation.Value is { } candidate &&
        SemanticModelSerializer.Serialize(original.Model).AsSpan().SequenceEqual(SemanticModelSerializer.Serialize(candidate.Model));

    internal static bool KeepsCatalog(ScreenplayWorkspace before, ScreenplayWorkspace after)
    {
        var catalog = before.IdentityCatalog;
        if (catalog.Revision == after.IdentityCatalog.Revision)
        {
            return true;
        }

        // Authoring establishes missing document assignments after failed ESM admission. Permit only
        // those exact existing IDs; every prior assignment, origin and event revision must remain intact.
        var established = SemanticIdentityCatalog.Create(
            catalog.Application,
            [.. catalog.Documents, .. before.Documents
                .Where(document => !catalog.Documents.Any(assignment => assignment.Key == document.StableKey))
                .Select(document => new DocumentIdentityAssignment(document.StableKey, document.Id, SemanticIdentityOrigin.Persisted))],
            catalog.Semantics,
            catalog.EventContracts);

        return established.Revision == after.IdentityCatalog.Revision;
    }

    static bool MatchesDiscoveryRecipe(WorkspaceAuthoringRequest request, WorkspaceAuthoringFormatting formatting) =>
        request.AttachmentLoader is null && request.Formatting == formatting && HasNoAuxiliaryEdits(request) &&
        Enum.IsDefined(request.Validation) && Enum.IsDefined(request.ReferencePolicy);

    static bool HasNoAuxiliaryEdits(WorkspaceAuthoringRequest request) => request is
    {
        Documents: { IsDefault: false, Length: 0 },
        SemanticRenames: { IsDefault: false, Length: 0 },
        EventRenames: { IsDefault: false, Length: 0 },
        RetiredSemanticAddresses: { IsDefault: false, Length: 0 },
        RetiredEventAddresses: { IsDefault: false, Length: 0 }
    };

    static bool SameComments(WorkspaceWritePlan plan)
    {
        static IEnumerable<string> Comments(IEnumerable<WorkspaceDocument> documents) => documents
            .SelectMany(document => WorkspaceSourceTokenizer.Tokenize(document).Tokens)
            .Where(token => token.Kind == WorkspaceSourceTokenKind.Comment).Select(token => token.Text).Order(StringComparer.Ordinal);
        return Comments(plan.Entries.Select(entry => entry.Before).OfType<WorkspaceDocument>())
            .SequenceEqual(Comments(plan.Entries.Select(entry => entry.After).OfType<WorkspaceDocument>()));
    }

    static WorkspaceAuthoringResult VerifyTransaction(WorkspaceSyntaxIndex index, WorkspaceDiagnosticRepair repair, WorkspaceAuthoringRequest request)
    {
        var result = RequireComments(Propose(index.Workspace, request with
        {
            Operations = repair.Operations,
            RetiredSemanticAddresses = request.RetiredSemanticAddresses.IsDefault ? default : [.. request.RetiredSemanticAddresses, .. repair.RetiredSemanticAddresses]
        }));
        if (repair.DiagnosticCode == DiagnosticCodes.LegacyCommandReadsRepairAvailable)
        {
            result = VerifyCommandReads(result);
        }

        if (!result.Accepted)
        {
            return result;
        }

        result = repair.DiagnosticCode switch
        {
            DiagnosticCodes.EventSourceIdInPayload => VerifyEventPayload(index, repair, result),
            DiagnosticCodes.LowGenerationEntropy or DiagnosticCodes.LowGeneratedIdentifierEntropy => VerifyGenerationEntropy(index.Workspace, result),
            DiagnosticCodes.OmittedProductionDestination => VerifyProductionDestination(index, repair, result),
            DiagnosticCodes.RedundantEventId => VerifyRedundantEventId(index.Workspace, result),
            DiagnosticCodes.EventFromLaterSlice => VerifyTimeline(index, repair, result),
            _ => result
        };

        return VerifyActionSubjectRepair(index, repair, result);
    }

    static WorkspaceAuthoringResult VerifyCommandReads(WorkspaceAuthoringResult result)
    {
        var reasons = result.ExecutableDiagnostics.Where(WorkspaceCommandReadsRepairs.IsReadRefusal)
            .Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}").ToArray();
        if (reasons.Length > 0)
        {
            return Refuse(result, WorkspaceConflictKind.InvalidOperation, $"Cannot prove every command read admissible: {string.Join("; ", reasons)}");
        }

        return !result.Accepted && result.ExecutableDiagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            ? Refuse(result, WorkspaceConflictKind.CompilationFailed, WorkspaceCommandReadsRepairs.UnrelatedExecutableBlockers)
            : result;
    }

    static WorkspaceAuthoringResult VerifyEventPayload(WorkspaceSyntaxIndex index, WorkspaceDiagnosticRepair repair, WorkspaceAuthoringResult result) =>
        WorkspaceEventRepairs.HasConsumers(index, repair) || !result.ExecutableReady ||
        !WorkspaceProductionRepairs.KeepsDestinations(index, index.Find(index.Find(repair.Subject)!.Parent!)!, result, true, true)
            ? Refuse(result, WorkspaceConflictKind.InvalidOperation, "Removing the payload property changes the event contract. Consumer, opaque implementation or routing impact cannot be proven safe. To keep the original generation, remove the property with propose-property and newGeneration, which drafts a new event generation.")
            : result;

    static WorkspaceAuthoringResult VerifyGenerationEntropy(ScreenplayWorkspace before, WorkspaceAuthoringResult result) =>
        IntroducesRefutedRule(before, result.Workspace!)
            ? Refuse(result, WorkspaceConflictKind.InvalidOperation, "Raising generation entropy would refute a concept validation rule.")
            : result;

    static bool IntroducesRefutedRule(ScreenplayWorkspace before, ScreenplayWorkspace after) =>
        after.Compilation.Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.RefutedGeneratedConceptRule &&
            !before.Compilation.Diagnostics.Any(original => original.Code == diagnostic.Code && original.Message == diagnostic.Message));

    static WorkspaceAuthoringResult VerifyProductionDestination(WorkspaceSyntaxIndex index, WorkspaceDiagnosticRepair repair, WorkspaceAuthoringResult result) =>
        WorkspaceProductionRepairs.KeepsOtherDestinations(index, index.Find(repair.Subject)!, result)
            ? result
            : Refuse(result, WorkspaceConflictKind.InvalidOperation, "The diagnostic repair would change language or semantic version, or another production's destination.");

    static WorkspaceAuthoringResult VerifyRedundantEventId(ScreenplayWorkspace before, WorkspaceAuthoringResult result) =>
        SameModel(before, result.Workspace!) && before.IdentityCatalog.Revision == result.Workspace!.IdentityCatalog.Revision
            ? result
            : Refuse(result, WorkspaceConflictKind.InvalidOperation, "Cannot prove that removing the redundant id preserves the executable model and catalog.");

    static WorkspaceAuthoringResult VerifyTimeline(WorkspaceSyntaxIndex index, WorkspaceDiagnosticRepair repair, WorkspaceAuthoringResult result) =>
        WorkspaceTimelineRepairs.KeepsTimeline(index, repair, result)
            ? result
            : Refuse(result, WorkspaceConflictKind.InvalidOperation, "Cannot prove that the timeline repair preserves the model, catalog, readiness, placements and simulated ranks without introducing findings or problems.");

    static WorkspaceAuthoringResult VerifyActionSubjectRepair(WorkspaceSyntaxIndex index, WorkspaceDiagnosticRepair repair, WorkspaceAuthoringResult result)
    {
        if (RequiresActionSubjectVerification(repair, result) && !WorkspaceActionSubjectRepairs.Preserves(index, repair, result))
        {
            return Refuse(result, WorkspaceConflictKind.InvalidOperation, "Cannot prove that the action subject repair preserves the model, catalog, comments and other diagnostics.");
        }

        return result;
    }

    static bool RequiresActionSubjectVerification(WorkspaceDiagnosticRepair repair, WorkspaceAuthoringResult result) =>
        result.Accepted && WorkspaceActionSubjectRepairs.Supports(repair.DiagnosticCode);

    sealed record Verdict(bool Accepted, ImmutableArray<WorkspaceConflict> Conflicts)
    {
        internal static Verdict From(WorkspaceAuthoringResult result) => new(result.Accepted, result.Accepted ? [] : result.Conflicts);
    }

    sealed class Verification
    {
        internal int Transactions;
        internal ConcurrentDictionary<(WorkspaceNodeHandle Subject, string Code, WorkspaceAuthoringValidation Validation, WorkspaceAuthoringReferencePolicy ReferencePolicy), Lazy<Verdict>> Subjects { get; } = [];
    }
}
