// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.Workspaces;

internal sealed partial class WorkspaceTransaction
{
    (DocumentChanges? Changes, WorkspaceTransactionResult? Failure) ApplyDocumentOperations(ImmutableArray<WorkspaceOperation> operations)
    {
        var candidates = _workspace.Documents.ToDictionary(document => document.Id);
        var targeted = new HashSet<DocumentId>();
        var semanticTargeted = new HashSet<DocumentId>();
        var documentRenames = ImmutableArray.CreateBuilder<DocumentIdentityRename>();
        var retiredDocumentKeys = ImmutableArray.CreateBuilder<string>();
        foreach (var operation in operations)
        {
            var conflict = WorkspaceTransactionOperations.Apply(
                operation,
                _workspace,
                candidates,
                targeted,
                semanticTargeted,
                documentRenames,
                retiredDocumentKeys);
            if (conflict is not null)
            {
                return (null, WorkspaceTransactionOperations.Failure(conflict));
            }
        }

        if (candidates.Count == 0)
        {
            return (null, WorkspaceTransactionOperations.Failure(
                WorkspaceConflictKind.InvalidOperation,
                "A workspace transaction cannot remove every source document."));
        }

        var ordered = candidates.Values.OrderBy(document => document.Id.ToString(), StringComparer.Ordinal).ToImmutableArray();
        var collision = WorkspaceTransactionOperations.PortablePathCollision(ordered, _workspace.Documents);
        if (collision is not null)
        {
            return (null, WorkspaceTransactionOperations.Failure(collision));
        }

        if (ordered.Select(document => document.StableKey).Distinct(StringComparer.Ordinal).Count() != ordered.Length)
        {
            return (null, WorkspaceTransactionOperations.Failure(
                WorkspaceConflictKind.InvalidOperation,
                "A workspace transaction produced duplicate stable document keys."));
        }

        return (new(ordered, documentRenames.ToImmutable(), retiredDocumentKeys.ToImmutable()), null);
    }

    sealed record DocumentChanges(
        ImmutableArray<WorkspaceDocument> Documents,
        ImmutableArray<DocumentIdentityRename> Renames,
        ImmutableArray<string> RetiredKeys);
}
