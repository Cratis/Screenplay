// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.Workspaces;

internal sealed partial class WorkspaceTransaction(ScreenplayWorkspace workspace)
{
    readonly ScreenplayWorkspace _workspace = workspace;

    internal WorkspaceTransactionResult Propose(WorkspaceTransactionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (ValidateRequest(request) is { } invalidRequest)
        {
            return invalidRequest;
        }

        if (request.Operations.IsEmpty && !HasIdentityMigrations(request))
        {
            return ProposeUnchanged();
        }

        var mappingOperations = request.Operations.OfType<UpdateProducedEventMappingSource>().ToArray();
        if (mappingOperations.Length > 0 && !AllowsMappingPatch(request))
        {
            return WorkspaceTransactionOperations.Failure(
                WorkspaceConflictKind.InvalidOperation,
                "A produced-event mapping patch must be the only operation and cannot include identity migrations.");
        }

        var (changes, failure) = ApplyDocumentOperations(request.Operations);
        return failure ?? CompileCandidate(request, changes!, mappingOperations.SingleOrDefault());
    }

    static bool HasTransactionArrays(WorkspaceTransactionRequest request) => request is
    {
        Operations.IsDefault: false,
        SemanticRenames.IsDefault: false,
        EventRenames.IsDefault: false,
        EventRevisionAdvancements.IsDefault: false,
        RetiredSemanticAddresses.IsDefault: false,
        RetiredEventAddresses.IsDefault: false
    };

    static bool HasIdentityMigrations(WorkspaceTransactionRequest request) => request is not
    {
        SemanticRenames.IsEmpty: true,
        EventRenames.IsEmpty: true,
        EventRevisionAdvancements.IsEmpty: true,
        RetiredSemanticAddresses.IsEmpty: true,
        RetiredEventAddresses.IsEmpty: true
    };

    static bool AllowsMappingPatch(WorkspaceTransactionRequest request) =>
        request.Operations.Length == 1 && !HasIdentityMigrations(request);

    WorkspaceTransactionResult? ValidateRequest(WorkspaceTransactionRequest request)
    {
        if (request.ExpectedRevision != _workspace.Revision)
        {
            return WorkspaceTransactionOperations.Failure(
                WorkspaceConflictKind.StaleWorkspaceRevision,
                $"Workspace revision '{request.ExpectedRevision}' is stale; current revision is '{_workspace.Revision}'.");
        }

        if (request.ExpectedCatalogRevision != _workspace.IdentityCatalog.Revision)
        {
            return WorkspaceTransactionOperations.Failure(
                WorkspaceConflictKind.StaleCatalogRevision,
                $"Identity-catalog revision '{request.ExpectedCatalogRevision}' is stale; current revision is '{_workspace.IdentityCatalog.Revision}'.");
        }

        return HasTransactionArrays(request)
            ? null
            : WorkspaceTransactionOperations.Failure(WorkspaceConflictKind.InvalidOperation, "Workspace transaction arrays must be non-default.");
    }

    WorkspaceTransactionResult ProposeUnchanged() => _workspace.Compilation.Success
        ? Success(_workspace, [])
        : WorkspaceTransactionOperations.Failure(
            WorkspaceConflictKind.CompilationFailed,
            "An executable-only transaction requires successful semantic compilation, including when no changes are requested.") with
        {
            Diagnostics = [.. _workspace.Compilation.Diagnostics]
        };

    WorkspaceTransactionResult CompileCandidate(
        WorkspaceTransactionRequest request,
        DocumentChanges changes,
        UpdateProducedEventMappingSource? mapping)
    {
        var (provisional, failure) = CompileProvisional(changes.Documents);
        if (failure is not null)
        {
            return failure;
        }

        SemanticIdentityCatalog migratedCatalog;
        CompilationResult<SemanticCompilation> compilation;
        try
        {
            var (catalog, migrationFailure) = MigrateIdentities(request, changes, provisional!);
            if (migrationFailure is not null)
            {
                return migrationFailure;
            }

            migratedCatalog = catalog!;
            compilation = Compile(changes.Documents, migratedCatalog);
        }
        catch (InvalidSemanticContract exception)
        {
            return WorkspaceTransactionOperations.Failure(
                WorkspaceConflictKind.InvalidIdentityMigration,
                exception.Message,
                exception.IdentityMigrationIssues);
        }

        return compilation.Success
            ? VerifyCandidate(changes.Documents, migratedCatalog, compilation, mapping)
            : WorkspaceTransactionOperations.CompilationFailure(compilation.Diagnostics, changes.Documents);
    }

    (SemanticCompilation? Compilation, WorkspaceTransactionResult? Failure) CompileProvisional(ImmutableArray<WorkspaceDocument> documents)
    {
        CompilationResult<SemanticCompilation> compilation;
        try
        {
            var provisionalCatalog = SemanticIdentityCatalog.Create(
                _workspace.IdentityCatalog.Application,
                [
                    .. documents.Select(document => new DocumentIdentityAssignment(
                        document.StableKey,
                        document.Id,
                        SemanticIdentityOrigin.Persisted))
                ],
                [],
                []);
            compilation = Compile(documents, provisionalCatalog);
        }
        catch (Exception exception) when (exception is InvalidSemanticContract or InvalidScreenplayWorkspace)
        {
            return (null, WorkspaceTransactionOperations.Failure(WorkspaceConflictKind.InvalidOperation, exception.Message));
        }

        return compilation.Success
            ? (compilation.Value, null)
            : (null, WorkspaceTransactionOperations.CompilationFailure(compilation.Diagnostics, documents));
    }

    WorkspaceTransactionResult VerifyCandidate(
        ImmutableArray<WorkspaceDocument> documents,
        SemanticIdentityCatalog catalog,
        CompilationResult<SemanticCompilation> compilation,
        UpdateProducedEventMappingSource? mapping)
    {
        var candidate = ScreenplayWorkspace.CreateValidated(
            _workspace.ApplicationName,
            documents,
            catalog,
            compilation,
            _workspace.AttachmentContents,
            options: _workspace.Options);
        if (mapping is not null && ProducedEventMappingPatch.Verify(mapping, _workspace, candidate) is { } mappingConflict)
        {
            return WorkspaceTransactionOperations.Failure(mappingConflict);
        }

        return Success(candidate, WorkspaceTransactionOperations.WriteEntries(_workspace.Documents, candidate.Documents));
    }

    CompilationResult<SemanticCompilation> Compile(
        ImmutableArray<WorkspaceDocument> documents,
        SemanticIdentityCatalog identityCatalog) =>
        new SemanticModelCompiler().Compile(
            _workspace.ApplicationName,
            ScreenplayWorkspace.CreateDocumentSet(documents, identityCatalog, _workspace.AttachmentContents),
            _workspace.Options);

    WorkspaceTransactionResult Success(
        ScreenplayWorkspace candidate,
        ImmutableArray<WorkspaceWriteEntry> entries) =>
        new()
        {
            Workspace = candidate,
            WritePlan = new WorkspaceWritePlan
            {
                BeforeRevision = _workspace.Revision,
                AfterRevision = candidate.Revision,
                BeforeCatalogRevision = _workspace.IdentityCatalog.Revision,
                AfterCatalogRevision = candidate.IdentityCatalog.Revision,
                Entries = entries
            }
        };
}
