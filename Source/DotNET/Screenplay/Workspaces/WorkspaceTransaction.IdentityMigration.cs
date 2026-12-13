// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.Workspaces;

internal sealed partial class WorkspaceTransaction
{
    static bool IsUngeneratedEventProperty(SemanticAddress address) =>
        address is { Kind: SemanticKind.Property, OwnerKind: SemanticKind.EventContract } &&
        address.Parts[^3].Kind != SemanticAddressPartKind.Generation;

    static bool PropertyOwnerAdvances(SemanticAddress property, WorkspaceTransactionRequest request) =>
        request.EventRevisionAdvancements.Any(advancement =>
            property.Parts[..^2].SequenceEqual(advancement.Address.Parts) ||
            request.EventRenames.Any(rename => rename.PreviousAddress.Parts.SequenceEqual(property.Parts[..^2]) &&
                rename.CurrentAddress.Equals(advancement.Address)));

    static SemanticIdentityRename MovePropertyToInitialRevision(SemanticAddress property, WorkspaceTransactionRequest request)
    {
        var owner = SemanticAddress.FromCanonical(SemanticKind.EventContract, property.Parts[..^2]);
        var renamedOwner = request.EventRenames.FirstOrDefault(rename => rename.PreviousAddress.Equals(owner))?.CurrentAddress ?? owner;
        return new(property, SemanticAddress.ForEventProperty(renamedOwner, EventContractRevision.Initial, property.Name));
    }

    static bool MatchesDeclaration(SemanticCompilationIndex index, EventContractRevisionAdvancement advancement) =>
        index.Events.TryGetValue(advancement.Address, out var declaration) && declaration.Revision == advancement.Revision;

    (SemanticIdentityCatalog? Catalog, WorkspaceTransactionResult? Failure) MigrateIdentities(
        WorkspaceTransactionRequest request,
        DocumentChanges changes,
        SemanticCompilation provisional)
    {
        var index = SemanticCompilationIndex.Create(provisional.Model.Application, _workspace.IdentityCatalog.Application);
        var addresses = index.Declarations.Keys.Order(WorkspaceSemanticAddressComparer.Instance).ToImmutableArray();
        var events = index.Events.Keys.Order(WorkspaceSemanticAddressComparer.Instance).ToImmutableArray();
        var declaredAdvancements = DeclaredAdvancements(index, request);
        ValidateRequestedAdvancements(index, request);
        if (HasUnrequestedAdvancement(index, request))
        {
            var refused = Compile(changes.Documents, _workspace.IdentityCatalog);
            if (!refused.Success)
            {
                return (null, WorkspaceTransactionOperations.CompilationFailure(refused.Diagnostics, changes.Documents));
            }
        }

        var movedProperties = MovedEventProperties(addresses, request);
        ImmutableArray<string> keys = [.. changes.Documents.Select(document => document.StableKey)];
        var migrated = SemanticIdentityCatalog.PlanMigration(
            _workspace.IdentityCatalog,
            request.ExpectedCatalogRevision,
            keys,
            addresses,
            events,
            [.. changes.Renames.OrderBy(rename => rename.PreviousKey, StringComparer.Ordinal).ThenBy(rename => rename.CurrentKey, StringComparer.Ordinal)],
            [.. request.SemanticRenames, .. movedProperties],
            request.EventRenames,
            [.. changes.RetiredKeys.Order(StringComparer.Ordinal)],
            request.RetiredSemanticAddresses,
            request.RetiredEventAddresses).Catalog;
        var advancements = declaredAdvancements.AddRange(request.EventRevisionAdvancements);
        return (advancements.IsEmpty
            ? migrated
            : SemanticIdentityCatalog.PlanEventRevisionAdvancement(migrated, migrated.Revision, keys, addresses, events, advancements).Catalog, null);
    }

    ImmutableArray<EventContractRevisionAdvancement> DeclaredAdvancements(SemanticCompilationIndex index, WorkspaceTransactionRequest request) =>
        [.. index.Events
            .Where(entry => entry.Value.Revision.Value > 1 && !IsPersistedEvent(entry.Key) &&
                !request.EventRenames.Any(rename => rename.CurrentAddress.Equals(entry.Key)))
            .Select(entry => new EventContractRevisionAdvancement(entry.Key, entry.Value.Revision))];

    void ValidateRequestedAdvancements(SemanticCompilationIndex index, WorkspaceTransactionRequest request)
    {
        foreach (var advancement in request.EventRevisionAdvancements)
        {
            if (!IsValidAdvancement(advancement, index, request))
            {
                throw new InvalidSemanticContract("An event revision advancement must match a persisted event and its declared revision.");
            }
        }
    }

    bool IsValidAdvancement(EventContractRevisionAdvancement? advancement, SemanticCompilationIndex index, WorkspaceTransactionRequest request) =>
        advancement is not null && MatchesDeclaration(index, advancement) && IsPersistedEventOrRename(advancement.Address, request);

    bool IsPersistedEventOrRename(SemanticAddress address, WorkspaceTransactionRequest request) =>
        IsPersistedEvent(address) || request.EventRenames.Any(rename => rename.CurrentAddress.Equals(address) && IsPersistedEvent(rename.PreviousAddress));

    bool IsPersistedEvent(SemanticAddress address) =>
        _workspace.IdentityCatalog.EventContracts.Any(assignment => assignment.Address.Equals(address));

    bool HasUnrequestedAdvancement(SemanticCompilationIndex index, WorkspaceTransactionRequest request) =>
        index.Events.Any(entry => _workspace.IdentityCatalog.EventContracts.Any(assignment =>
            assignment.Address.Equals(entry.Key) && assignment.Revision != entry.Value.Revision) &&
            !request.EventRevisionAdvancements.Any(advancement => advancement.Address.Equals(entry.Key)));

    ImmutableArray<SemanticIdentityRename> MovedEventProperties(ImmutableArray<SemanticAddress> addresses, WorkspaceTransactionRequest request) =>
        [.. _workspace.IdentityCatalog.Semantics
            .Select(assignment => assignment.Address)
            .Where(property => IsUngeneratedEventProperty(property) && PropertyOwnerAdvances(property, request))
            .Select(property => MovePropertyToInitialRevision(property, request))
            .Where(rename => addresses.Contains(rename.CurrentAddress) &&
                !request.SemanticRenames.Any(explicitRename => explicitRename.PreviousAddress.Equals(rename.PreviousAddress)))];
}
