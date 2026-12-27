// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Workspaces;

sealed class WorkspaceAuthoringTransaction(
    ScreenplayWorkspace workspace,
    IReadOnlyDictionary<SemanticAddress, SemanticAddress>? referenceRenames = null,
    IReadOnlySet<DocumentId>? shapePreservingReplacements = null,
    IReadOnlyDictionary<(DocumentId Document, string Path), (DocumentId Document, string Path)>? movedOccurrences = null)
{
    readonly ImmutableArray<Diagnostic>.Builder _diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();

    internal static void RequireShape(WorkspaceSyntaxIndex before, WorkspaceSyntaxIndex after, DocumentId document)
    {
        var original = before.Entries.Where(entry => entry.Handle.Document == document).ToDictionary(entry => entry.Handle.Path, entry => entry.Kind, StringComparer.Ordinal);
        var candidate = after.Entries.Where(entry => entry.Handle.Document == document).ToDictionary(entry => entry.Handle.Path, entry => entry.Kind, StringComparer.Ordinal);
        if (original.Count != candidate.Count || original.Any(pair => candidate.GetValueOrDefault(pair.Key) != pair.Value))
        {
            throw new InvalidWorkspaceAuthoring("A generated rename rewrite changed the syntax shape of a document, so its absence-key correspondence cannot be proven.");
        }
    }

    internal WorkspaceAuthoringResult Propose(WorkspaceAuthoringRequest request)
    {
        if (request is null)
        {
            return Failure(WorkspaceConflictKind.InvalidOperation, "An authoring request is required.");
        }

        if (request.ExpectedRevision != workspace.Revision)
        {
            return Failure(WorkspaceConflictKind.StaleWorkspaceRevision, "The authoring request has a stale workspace revision.");
        }

        if (request.ExpectedCatalogRevision != workspace.IdentityCatalog.Revision)
        {
            return Failure(WorkspaceConflictKind.StaleCatalogRevision, "The authoring request has a stale identity catalog revision.");
        }

        if (!HasKnownOptions(request) || !HasInitializedArrays(request))
        {
            return Failure(WorkspaceConflictKind.InvalidOperation, "Authoring options must be known and request arrays must be non-default.");
        }

        if (HasMissingMigrationAddresses(request))
        {
            return Failure(WorkspaceConflictKind.InvalidIdentityMigration, "Identity migration endpoints and retirement addresses must be present.");
        }

        try
        {
            return ProposeCore(request);
        }
        catch (InvalidSemanticContract exception)
        {
            return Failure(WorkspaceConflictKind.InvalidIdentityMigration, exception.Message, exception.IdentityMigrationIssues);
        }
        catch (InvalidWorkspaceAuthoring exception)
        {
            return Failure(WorkspaceConflictKind.InvalidOperation, exception.Message, document: exception.Document, path: exception.Path);
        }
        catch (Exception exception) when (IsInvalidOperation(exception))
        {
            return Failure(WorkspaceConflictKind.InvalidOperation, exception.Message);
        }
    }

    static bool HasKnownOptions(WorkspaceAuthoringRequest request) =>
        Enum.IsDefined(request.Validation) && Enum.IsDefined(request.Formatting) && Enum.IsDefined(request.ReferencePolicy);

    static bool HasInitializedArrays(WorkspaceAuthoringRequest request) =>
        !request.Operations.IsDefault && !request.Documents.IsDefault && !request.SemanticRenames.IsDefault &&
        !WorkspaceAuthoringEventValidation.ArraysAreDefault(request) && !request.RetiredSemanticAddresses.IsDefault && !request.RetiredEventAddresses.IsDefault;

    static bool HasMissingMigrationAddresses(WorkspaceAuthoringRequest request) =>
        request.SemanticRenames.Any(rename => rename is null || rename.PreviousAddress is null || rename.CurrentAddress is null) ||
        WorkspaceAuthoringEventValidation.EndpointsAreMissing(request) ||
        request.RetiredSemanticAddresses.Any(address => address is null) || request.RetiredEventAddresses.Any(address => address is null);

    static bool IsInvalidOperation(Exception exception) =>
        exception is InvalidScreenplayWorkspace or InvalidWorkspaceDocument or InvalidPortablePlayPath or JsonException or ArgumentException or InvalidOperationException ||
        string.Equals(exception.GetType().Namespace, "Cratis.Screenplay.Syntax.Serialization", StringComparison.Ordinal);

    // A typed replacement of a keyed query's 'by' argument that changes only its name renames that one argument
    // occurrence. When the query keys a read model named by an absence assertion, this is the absence identifier
    // repair; supply its address migration so the argument's own references keep their correspondence.
    static IReadOnlyDictionary<SemanticAddress, SemanticAddress>? IdentifierMigrations(WorkspaceSyntaxIndex index, WorkspaceAstEdits edits, IReadOnlyDictionary<SemanticAddress, SemanticAddress>? referenceRenames)
    {
        var views = index.Entries.Select(entry => entry.Node).OfType<SpecificationAbsentReadModelSyntax>().Select(assertion => assertion.Name.Split('.')[^1]).ToHashSet(StringComparer.Ordinal);
        var migrations = new Dictionary<SemanticAddress, SemanticAddress>();
        foreach (var (target, value) in edits.Replacements)
        {
            if (IdentifierMigration(index, views, target, value) is { } migration)
            {
                migrations[migration.Previous] = migration.Current;
            }
        }

        if (migrations.Count == 0)
        {
            return referenceRenames;
        }

        foreach (var (previous, current) in referenceRenames ?? new Dictionary<SemanticAddress, SemanticAddress>())
        {
            migrations[previous] = current;
        }

        return migrations;
    }

    static (SemanticAddress Previous, SemanticAddress Current)? IdentifierMigration(WorkspaceSyntaxIndex index, HashSet<string> views, WorkspaceSyntaxEntry target, SyntaxNode value)
    {
        if (!string.Equals(target.Member, "by", StringComparison.Ordinal) || target is not { Address: { } previous, Node: QueryParameterSyntax original }) return null;
        if (value is not QueryParameterSyntax replacement || !IsNameOnlyReplacement(original, replacement)) return null;
        if (target.Parent is not { } parent || index.Find(parent) is not { Node: QuerySyntax query, Address: { } owner }) return null;
        return views.Contains(query.ReturnType.Name.Split('.')[^1])
            ? (previous, SemanticAddress.ForQueryArgument(owner, replacement.Name))
            : null;
    }

    static bool IsNameOnlyReplacement(QueryParameterSyntax original, QueryParameterSyntax replacement) =>
        !string.Equals(original.Name, replacement.Name, StringComparison.Ordinal) && SyntaxJson.StructurallyEqual(original with { Name = replacement.Name }, replacement);

    static WorkspaceConflictKind BaselineConflictKind(ReleaseBaselineResult check)
    {
        if (!check.Violations.IsEmpty)
        {
            return Enum.Parse<WorkspaceConflictKind>(check.Violations[0].Kind);
        }

        return check.Failure == "UnreadableReleaseBaseline" ? WorkspaceConflictKind.UnreadableReleaseBaseline : WorkspaceConflictKind.CompilationFailed;
    }

    static void ValidateSpellingRepairInputs(ImmutableArray<WorkspaceAstOperation> operations)
    {
        if (operations.OfType<MigrateOptionalTypeSpelling>().Any(operation => operation.Target is null || operation.Expected is null))
        {
            throw new InvalidWorkspaceAuthoring("Optionality migrations require a target and expected type.");
        }

        if (operations.OfType<MigrateComplianceMarkerSpelling>().Any(operation => operation.Target is null || operation.Expected is null))
        {
            throw new InvalidWorkspaceAuthoring("Compliance migrations require a target and expected concept.");
        }

        if (operations.OfType<RemoveDuplicateComplianceMarkers>().Any(operation => operation.Target is null || operation.Expected is null))
        {
            throw new InvalidWorkspaceAuthoring("Duplicate compliance repairs require a target and expected concept.");
        }

        if (operations.Any(WorkspaceRedundantSpellingRepairs.IsMalformed))
        {
            throw new InvalidWorkspaceAuthoring("Redundant spelling repairs require a target and expected syntax.");
        }
    }

    static void StageCreation(AuthoringEdits proposal, CreateWorkspaceSyntaxDocument create)
    {
        var document = WorkspaceDocument.Create(create.StableKey, create.Path, []);
        if (!proposal.Targeted.Add(document.Id) || !proposal.Candidates.TryAdd(document.Id, document))
        {
            throw new InvalidWorkspaceAuthoring("A typed document creation duplicates an existing or targeted document identity.");
        }

        proposal.Creations.Add(create);
    }

    static void StageReplacement(AuthoringEdits proposal, ReplaceWorkspaceSyntaxDocument replace)
    {
        var edits = proposal.AstEdits;
        if (!proposal.Candidates.ContainsKey(replace.Document) || !proposal.Targeted.Add(replace.Document) || (edits.Touched.Contains(replace.Document) && !edits.OnlyPendingRuleRemovals(replace.Document)))
        {
            throw new InvalidWorkspaceAuthoring("A typed replacement requires an existing document not targeted by another document operation or node edit.");
        }

        proposal.Replacements.Add(replace);
    }

    static Dictionary<SemanticAddress, SemanticAddress> TransitionMigrations(
        WorkspaceAuthoringRequest request,
        IReadOnlyDictionary<SemanticAddress, SemanticAddress>? renames)
    {
        var migrations = renames?.ToDictionary(pair => pair.Key, pair => pair.Value) ?? [];
        foreach (var rename in request.SemanticRenames)
        {
            migrations[rename.PreviousAddress] = rename.CurrentAddress;
        }

        return migrations;
    }

    WorkspaceAuthoringResult? ReleaseBaselineFailure(WorkspaceAuthoringRequest request, ScreenplayWorkspace candidate)
    {
        if (request.ReleaseBaseline is not { } baseline)
        {
            return null;
        }

        var check = WorkspaceReleaseBaseline.Check(workspace, candidate, baseline);
        if (check.Success)
        {
            return null;
        }

        var kind = BaselineConflictKind(check);
        return Failure(kind, check.Reason ?? $"{kind}: the candidate does not preserve every admitted revision.") with { ReleaseBaselineResult = check };
    }

    WorkspaceAuthoringResult ProposeCore(WorkspaceAuthoringRequest request)
    {
        var index = WorkspaceSyntaxIndex.Create(workspace);
        var edits = new WorkspaceAstEdits(index, request.RelocatesCompositionComments);
        ValidateSpellingRepairInputs(request.Operations);
        var repairs = new SpellingRepairs(request.Operations);
        edits.Prepare([.. request.Operations.Where(operation => operation is not (MigrateOptionalTypeSpelling or MigrateComplianceMarkerSpelling or RemoveDuplicateComplianceMarkers or RemoveRedundantKeyBraces or InsertExplicitAuthorizationConjunction))]);
        var proposal = new AuthoringEdits(index, edits, workspace.Documents.ToDictionary(document => document.Id));
        var conflict = StageDocuments(request.Documents, proposal);
        if (conflict is not null)
        {
            return new() { Conflicts = [conflict] };
        }

        repairs.Apply(proposal, request.Formatting, _diagnostics);

        // The logical move planner supplies exact occurrence lineage and proves all fragments and
        // identities survive. Positional rename checks cannot interpret a reparented header.
        if (movedOccurrences is null)
        {
            edits.ValidateFragmentRenames(proposal.Replacements);
        }

        var printed = PrintEdits(proposal, request.Formatting);
        return CompileProposal(request, proposal, printed);
    }

    WorkspaceConflict? StageDocuments(ImmutableArray<WorkspaceOperation> operations, AuthoringEdits proposal)
    {
        foreach (var operation in operations)
        {
            var conflict = StageDocument(operation, proposal);
            if (conflict is not null) return conflict;
        }

        return null;
    }

    WorkspaceConflict? StageDocument(WorkspaceOperation operation, AuthoringEdits proposal)
    {
        switch (operation)
        {
            case CreateWorkspaceSyntaxDocument create:
                StageCreation(proposal, create);
                return null;
            case ReplaceWorkspaceSyntaxDocument replace:
                StageReplacement(proposal, replace);
                return null;
            case RemoveWorkspaceDocument remove when proposal.AstEdits.Touched.Contains(remove.Document):
                throw new InvalidWorkspaceAuthoring("A removed document cannot also own an AST source or destination handle.");
            case MoveWorkspaceDocument or RenameWorkspaceDocument or RemoveWorkspaceDocument:
                return WorkspaceTransactionOperations.Apply(operation, workspace, proposal.Candidates, proposal.Targeted, [], proposal.DocumentRenames, proposal.RetiredDocuments);
            default:
                throw new InvalidWorkspaceAuthoring("Authoring admits typed document creation/replacement, move, rename, or removal only. Raw source replacements and text patches belong to strict Propose.");
        }
    }

    PrintedDocuments PrintEdits(AuthoringEdits proposal, WorkspaceAuthoringFormatting formatting)
    {
        // Printing uses the original placement to identify authored tokens. Structural validation waits
        // until all source edits and document moves have settled the final import placements.
        var (index, edits, candidates) = proposal;
        var replacements = proposal.Replacements;
        var creations = proposal.Creations;
        var intendedDocuments = new Dictionary<DocumentId, ApplicationSyntax>();
        var applied = edits.Apply().ToList();
        var sinks = WorkspaceSinks.For(index, applied.Select(edit => ((DocumentId?)edit.Key, edit.Value)).Concat(replacements.Select(replacement => ((DocumentId?)replacement.Document, replacement.Syntax))).Concat(creations.Select(creation => ((DocumentId?)null, creation.Syntax))));

        // Every handle, expectation, typed slot, overlap and original anchor has now been validated.
        foreach (var (id, syntax) in applied)
        {
            if (replacements.Exists(replacement => replacement.Document == id))
            {
                continue;
            }

            var document = candidates[id];
            intendedDocuments[id] = syntax;
            candidates[id] = WorkspaceAuthoringPrinter.Print(id, document.StableKey, document.Path, document.Encoding, syntax, formatting, _diagnostics, document, index.Placement(workspace.Documents.Single(original => original.Id == id)), validatePlacement: false, candidates: index.StreamCandidates, sinks: sinks);
        }

        foreach (var replacement in replacements)
        {
            var document = candidates[replacement.Document];
            intendedDocuments[document.Id] = replacement.Syntax;
            candidates[document.Id] = WorkspaceAuthoringPrinter.Print(document.Id, document.StableKey, document.Path, document.Encoding, replacement.Syntax, formatting, _diagnostics, document, index.Placement(workspace.Documents.Single(original => original.Id == document.Id)), validatePlacement: false, candidates: index.StreamCandidates, sourceWitness: replacement.SourceWitness, sinks: sinks, isRename: replacement.IsRename);
        }

        foreach (var creation in creations)
        {
            var document = WorkspaceDocument.Create(creation.StableKey, creation.Path, []);
            intendedDocuments[document.Id] = creation.Syntax;
            candidates[document.Id] = WorkspaceAuthoringPrinter.Print(document.Id, document.StableKey, document.Path, creation.Encoding, creation.Syntax, formatting, _diagnostics, validatePlacement: false, sourceWitness: creation.SourceWitness);
        }

        var ordered = candidates.Values.OrderBy(document => document.Id.ToString(), StringComparer.Ordinal).ToImmutableArray();
        return new(ordered, intendedDocuments, sinks);
    }

    WorkspaceAuthoringResult CompileProposal(WorkspaceAuthoringRequest request, AuthoringEdits proposal, PrintedDocuments printed)
    {
        var ordered = printed.Ordered;
        var collision = WorkspaceTransactionOperations.PortablePathCollision(ordered, workspace.Documents);
        if (collision is not null)
        {
            return new() { Conflicts = [collision], AuthoringDiagnostics = _diagnostics.ToImmutable() };
        }

        if (ordered.Select(document => document.StableKey).Distinct(StringComparer.Ordinal).Count() != ordered.Length)
        {
            throw new InvalidWorkspaceAuthoring("The final documents have duplicate stable keys.");
        }

        var compiler = new ScreenplayCompiler();
        var draftAuthoring = request.Validation == WorkspaceAuthoringValidation.Authoring && request.ReferencePolicy == WorkspaceAuthoringReferencePolicy.Draft;
        var texts = ordered.OrderBy(document => document.Path.Value, StringComparer.Ordinal).ToDictionary(document => document.Path.Value, document => document.Text, StringComparer.Ordinal);
        var (placed, placementDiagnostics) = PlayImports.Resolve(texts.Keys, new InMemoryPlayDocumentSource(texts), compiler.Languages);
        if (placed.Any(document => !document.IsPlacementResolved))
        {
            _diagnostics.AddRange(placementDiagnostics);
            return Failure(WorkspaceConflictKind.CompilationFailed, "UnresolvedPlacement: repair conflicting or cyclic imports in the final document set before committing syntax edits.");
        }

        ValidatePrintedEdits(printed, compiler, placed, request.Formatting);

        var (_, merged) = PlayApplicationAssembly.Compile(compiler, texts.Keys, new InMemoryPlayDocumentSource(texts), draftAuthoring);
        _diagnostics.AddRange(merged.Diagnostics);
        if (!merged.Success || merged.Value is null)
        {
            var failed = Failure(WorkspaceConflictKind.CompilationFailed, "The final document set is not valid full-language Screenplay source.");
            var ownership = WorkspaceTransactionOperations.OwnershipConflict(merged.Diagnostics, ordered);
            return ownership is null ? failed : failed with { Conflicts = [ownership] };
        }

        return CompleteProposal(request, proposal, ordered, merged.Value);
    }

    void ValidatePrintedEdits(PrintedDocuments printed, ScreenplayCompiler compiler, IReadOnlyList<PlacedPlayDocument> placed, WorkspaceAuthoringFormatting formatting)
    {
        var (ordered, intendedDocuments, sinks) = printed;
        var placements = placed.ToDictionary(document => document.Path, document => document.Placement, StringComparer.Ordinal);
        var streamCandidates = ((ICommandStreamCandidateParser)compiler).CaptureCandidates(placed.Select(document => (SourceLineSplitter.Split(document.Source, path: document.Path), document.Placement)));
        foreach (var document in ordered.Where(document => intendedDocuments.ContainsKey(document.Id)))
        {
            WorkspaceAuthoringPrinter.Validate(document.Text, document.Path, intendedDocuments[document.Id], placements[document.Path.Value], _diagnostics, formatting, streamCandidates, sinks.Intended);
        }
    }

    WorkspaceAuthoringResult CompleteProposal(WorkspaceAuthoringRequest request, AuthoringEdits proposal, ImmutableArray<WorkspaceDocument> ordered, ApplicationSyntax application)
    {
        var catalog = WorkspaceAuthoringIdentity.Migrate(workspace, request, ordered, application, proposal.DocumentRenames.ToImmutable(), proposal.RetiredDocuments.ToImmutable());

        // Original-source loader warnings are not evidence for different candidate sources.
        var attachments = request.AttachmentLoader?.Invoke(ordered) ?? new AttachmentFileResult
        {
            Contents = workspace.AttachmentContents,
            Diagnostics = []
        };
        var compilation = ordered.IsEmpty
            ? ScreenplayWorkspace.EmptyCompilation()
            : new SemanticModelCompiler().Compile(workspace.ApplicationName, ScreenplayWorkspace.CreateDocumentSet(ordered, catalog, attachments.Contents), workspace.Options);
        compilation = compilation with { Diagnostics = [.. compilation.Diagnostics, .. attachments.Diagnostics] };
        if (request.Validation == WorkspaceAuthoringValidation.Executable && !compilation.Success)
        {
            return Failure(WorkspaceConflictKind.CompilationFailed, "The final source is authorable but is not executable by the semantic backend.") with
            {
                ExecutableDiagnostics = [.. compilation.Diagnostics]
            };
        }

        var candidate = ScreenplayWorkspace.CreateValidated(workspace.ApplicationName, ordered, catalog, compilation, attachments.Contents, attachments.Diagnostics, workspace.Options);
        var migrations = IdentifierMigrations(proposal.Index, proposal.AstEdits, referenceRenames);

        // A logical move uses planner-owned object lineage, not address/ordinal guesses. The planner
        // checks every original reference against its exact candidate occurrence before returning it.
        if (movedOccurrences is null)
        {
            WorkspaceAuthoringReferences.Validate(workspace, candidate, request, _diagnostics, migrations);
        }
        ValidateSourceTransitions(request, proposal, candidate, migrations);
        return ReleaseBaselineFailure(request, candidate) ?? new()
        {
            Workspace = candidate,
            WritePlan = new()
            {
                BeforeRevision = workspace.Revision,
                AfterRevision = candidate.Revision,
                BeforeCatalogRevision = workspace.IdentityCatalog.Revision,
                AfterCatalogRevision = catalog.Revision,
                Entries = WorkspaceTransactionOperations.WriteEntries(workspace.Documents, candidate.Documents)
            },
            AuthoringDiagnostics = _diagnostics.ToImmutable(),
            ExecutableReady = compilation.Success,
            ExecutableDiagnostics = [.. compilation.Diagnostics]
        };
    }

    // Source transition obligations are validated beside, not through, the generic reference engine.
    // Correspondence comes only from this transaction's operations; see WorkspaceEditProvenance.
    void ValidateSourceTransitions(
        WorkspaceAuthoringRequest request,
        AuthoringEdits proposal,
        ScreenplayWorkspace candidate,
        IReadOnlyDictionary<SemanticAddress, SemanticAddress>? renames)
    {
        var before = proposal.Index;
        var edits = proposal.AstEdits;
        var replacements = proposal.Replacements;
        var after = WorkspaceSyntaxIndex.Shared(candidate);
        var provenance = new WorkspaceEditProvenance();
        var replaced = replacements.Select(replacement => replacement.Document).ToHashSet();
        var survivors = candidate.Documents.Select(document => document.Id).ToHashSet();
        foreach (var document in workspace.Documents.Where(document => survivors.Contains(document.Id) && !replaced.Contains(document.Id) && !edits.Touched.Contains(document.Id)))
        {
            provenance.Subtree(before, (document.Id, string.Empty), (document.Id, string.Empty));
        }

        var generatedReplacements = replaced.Where(document => shapePreservingReplacements?.Contains(document) == true).ToArray();
        foreach (var document in generatedReplacements)
        {
            RequireShape(before, after, document);
            provenance.Subtree(before, (document, string.Empty), (document, string.Empty));
        }

        edits.Record(provenance, after);
        foreach (var document in replaced.Where(document => shapePreservingReplacements?.Contains(document) != true))
        {
            provenance.Region(before, (document, string.Empty), after, (document, string.Empty));
        }

        var migrations = TransitionMigrations(request, renames);
        var ruleSources = new WorkspaceEditProvenance();
        edits.RecordPendingRuleSources(ruleSources, replacements);

        // Only the trusted generated rewrites that passed RequireShape above carry positional
        // lineage. Ordinary document replacements must still prove pending-rule correspondence.
        foreach (var document in generatedReplacements)
        {
            ruleSources.Subtree(before, (document, string.Empty), (document, string.Empty));
        }

        RecordMovedSources(before, after, provenance, ruleSources);

        var removals = edits.PendingRuleRemovals.Select(entry => entry.Handle).ToHashSet();
        var ruleRegions = edits.Replacements.Select(replacement => replacement.Target.Handle)
            .Concat(replaced.Select(document => new WorkspaceNodeHandle(workspace.Revision, document, string.Empty))).ToHashSet();
        WorkspacePendingRuleTransitions.Validate(before, after, ruleSources, provenance, migrations, removals, ruleRegions);

        if (WorkspaceAbsenceKeyBindings.Present(before) || WorkspaceAbsenceKeyBindings.Present(after))
        {
            WorkspaceAbsenceKeyValidation.Validate(before, after, WorkspaceReferenceLayout.Equivalent(workspace, candidate), provenance, request.ReferencePolicy, migrations, _diagnostics);
        }
    }

    // Move lineage comes from retained JSON objects, never a positional guess after reparenting.
    void RecordMovedSources(WorkspaceSyntaxIndex before, WorkspaceSyntaxIndex after, WorkspaceEditProvenance provenance, WorkspaceEditProvenance ruleSources)
    {
        var previousOccurrences = movedOccurrences is null ? null : before.Entries.ToDictionary(entry => (entry.Handle.Document, entry.Handle.Path));
        var candidateOccurrences = movedOccurrences is null ? null : after.Entries.ToDictionary(entry => (entry.Handle.Document, entry.Handle.Path));
        foreach (var (original, current) in movedOccurrences ?? new Dictionary<(DocumentId Document, string Path), (DocumentId Document, string Path)>())
        {
            var previous = previousOccurrences![original];
            var candidateEntry = candidateOccurrences!.GetValueOrDefault(current);
            if (candidateEntry?.Kind != previous.Kind)
            {
                throw new InvalidWorkspaceAuthoring("A generated move changed an occurrence kind or lost its source correspondence.");
            }
            provenance.Map(current, original);
            ruleSources.Map(current, original);
        }
    }

    WorkspaceAuthoringResult Failure(WorkspaceConflictKind kind, string message, ImmutableArray<IdentityMigrationIssue> identityMigrationIssues = default, DocumentId? document = null, PortablePlayPath? path = null) => new()
    {
        Conflicts = [new WorkspaceConflict { Kind = kind, Message = message, Document = document, Path = path, IdentityMigrationIssues = identityMigrationIssues.IsDefault ? [] : identityMigrationIssues }],
        AuthoringDiagnostics = _diagnostics.ToImmutable()
    };

    sealed record AuthoringEdits(WorkspaceSyntaxIndex Index, WorkspaceAstEdits AstEdits, Dictionary<DocumentId, WorkspaceDocument> Candidates)
    {
        internal ImmutableArray<DocumentIdentityRename>.Builder DocumentRenames { get; } = ImmutableArray.CreateBuilder<DocumentIdentityRename>();

        internal ImmutableArray<string>.Builder RetiredDocuments { get; } = ImmutableArray.CreateBuilder<string>();

        internal HashSet<DocumentId> Targeted { get; } = [];

        internal List<CreateWorkspaceSyntaxDocument> Creations { get; } = [];

        internal List<ReplaceWorkspaceSyntaxDocument> Replacements { get; } = [];
    }

    sealed record PrintedDocuments(ImmutableArray<WorkspaceDocument> Ordered, Dictionary<DocumentId, ApplicationSyntax> Intended, WorkspaceSinks Sinks);

    sealed class SpellingRepairs(ImmutableArray<WorkspaceAstOperation> operations)
    {
        readonly IGrouping<DocumentId, WorkspaceAstOperation>[] _redundantSpellings = operations.Where(operation => WorkspaceRedundantSpellingRepairs.TargetOf(operation) is not null)
            .GroupBy(operation => WorkspaceRedundantSpellingRepairs.TargetOf(operation)!.Document).ToArray();
        readonly IGrouping<DocumentId, RemoveDuplicateComplianceMarkers>[] _duplicateComplianceRemovals = operations.OfType<RemoveDuplicateComplianceMarkers>().GroupBy(operation => operation.Target.Document).ToArray();
        readonly IGrouping<DocumentId, MigrateOptionalTypeSpelling>[] _spellingMigrations = operations.OfType<MigrateOptionalTypeSpelling>().GroupBy(operation => operation.Target.Document).ToArray();
        readonly IGrouping<DocumentId, MigrateComplianceMarkerSpelling>[] _complianceMigrations = operations.OfType<MigrateComplianceMarkerSpelling>().GroupBy(operation => operation.Target.Document).ToArray();

        internal void Apply(AuthoringEdits proposal, WorkspaceAuthoringFormatting formatting, ImmutableArray<Diagnostic>.Builder diagnostics)
        {
            ApplyOptionality(proposal, formatting, diagnostics);
            ApplyCompliance(proposal, formatting, diagnostics);
            ApplyDuplicateCompliance(proposal, formatting, diagnostics);
            ApplyRedundantSpellings(proposal, formatting, diagnostics);
        }

        void ApplyOptionality(AuthoringEdits proposal, WorkspaceAuthoringFormatting formatting, ImmutableArray<Diagnostic>.Builder diagnostics)
        {
            var (index, edits, candidates) = proposal;
            foreach (var spellings in _spellingMigrations)
            {
                if (edits.Touched.Contains(spellings.Key) || proposal.Targeted.Contains(spellings.Key) || !candidates.TryGetValue(spellings.Key, out var document))
                {
                    throw new InvalidWorkspaceAuthoring("A spelling migration requires an existing document not targeted by another edit.");
                }

                candidates[spellings.Key] = WorkspaceOptionalityRepairs.Print(index, document, [.. spellings], formatting, diagnostics);
            }
        }

        void ApplyCompliance(AuthoringEdits proposal, WorkspaceAuthoringFormatting formatting, ImmutableArray<Diagnostic>.Builder diagnostics)
        {
            var (index, edits, candidates) = proposal;
            foreach (var spellings in _complianceMigrations)
            {
                if (edits.Touched.Contains(spellings.Key) || proposal.Targeted.Contains(spellings.Key) || _spellingMigrations.Any(group => group.Key == spellings.Key) || !candidates.TryGetValue(spellings.Key, out var document))
                {
                    throw new InvalidWorkspaceAuthoring("A compliance migration requires an existing document not targeted by another edit.");
                }

                candidates[spellings.Key] = WorkspaceComplianceRepairs.Print(index, document, [.. spellings], formatting, diagnostics);
            }
        }

        void ApplyDuplicateCompliance(AuthoringEdits proposal, WorkspaceAuthoringFormatting formatting, ImmutableArray<Diagnostic>.Builder diagnostics)
        {
            var (index, edits, candidates) = proposal;
            foreach (var removals in _duplicateComplianceRemovals)
            {
                if (edits.Touched.Contains(removals.Key) || proposal.Targeted.Contains(removals.Key) || _spellingMigrations.Any(group => group.Key == removals.Key) ||
                    _complianceMigrations.Any(group => group.Key == removals.Key) || !candidates.TryGetValue(removals.Key, out var document))
                {
                    throw new InvalidWorkspaceAuthoring("A duplicate compliance repair requires an existing document not targeted by another edit.");
                }

                candidates[removals.Key] = WorkspaceDuplicateComplianceRepairs.Print(index, document, [.. removals], formatting, diagnostics);
            }
        }

        void ApplyRedundantSpellings(AuthoringEdits proposal, WorkspaceAuthoringFormatting formatting, ImmutableArray<Diagnostic>.Builder diagnostics)
        {
            var (index, edits, candidates) = proposal;
            foreach (var spellings in _redundantSpellings)
            {
                if (edits.Touched.Contains(spellings.Key) || proposal.Targeted.Contains(spellings.Key) || _spellingMigrations.Any(group => group.Key == spellings.Key) ||
                    _complianceMigrations.Any(group => group.Key == spellings.Key) || _duplicateComplianceRemovals.Any(group => group.Key == spellings.Key) ||
                    !candidates.TryGetValue(spellings.Key, out var document))
                {
                    throw new InvalidWorkspaceAuthoring("A redundant spelling repair requires an existing document not targeted by another edit.");
                }

                candidates[spellings.Key] = WorkspaceRedundantSpellingRepairs.Print(index, document, [.. spellings], formatting, diagnostics);
            }
        }
    }
}
