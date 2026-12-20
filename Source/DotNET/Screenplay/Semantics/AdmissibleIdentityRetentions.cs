// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Semantics;

// Only assignments witnessed in the original syntax and absent after pruning may be retained
// without a bound declaration. A missing child of a pruned slice is not evidence of pruning.
sealed record AdmissibleIdentityRetentions(ImmutableArray<SemanticAddress> Semantics, ImmutableArray<SemanticAddress> Events)
{
    internal static readonly AdmissibleIdentityRetentions None = new([], []);

    internal static Func<ApplicationSyntax, AdmissibleIdentityRetentions> For(ApplicationSyntax original, SemanticIdentityCatalog catalog)
    {
        if (catalog.Semantics.IsEmpty && catalog.EventContracts.IsEmpty) return _ => None;
        var authored = Addresses(original, catalog).ToHashSet();
        return subset =>
        {
            var removed = authored.Except(Addresses(subset, catalog)).ToHashSet();
            return new(
                [.. catalog.Semantics.Select(assignment => assignment.Address).Where(removed.Contains)],
                [.. catalog.EventContracts.Select(assignment => assignment.Address).Where(removed.Contains)]);
        };
    }

    static IEnumerable<SemanticAddress> Addresses(ApplicationSyntax syntax, SemanticIdentityCatalog catalog) =>
        WorkspaceSyntaxIndex.ForSyntax(syntax, catalog).SelectMany(IndexedAddresses)
            .Concat((syntax.Triggers ?? []).SelectMany(trigger => TriggerAddresses(trigger, catalog.Application)));

    // The workspace index lacks executable-only shapes such as variants and composite key arguments.
    static IEnumerable<SemanticAddress> IndexedAddresses(WorkspaceSyntaxEntry entry)
    {
        if (entry.Address is not { } address || IsHandledWithSlice(entry, address)) return [];
        return entry.Node switch
        {
            SliceSyntax slice => SliceAddresses(slice, address).Prepend(address),
            QuerySyntax query => query.ByParts.Select(part => SemanticAddress.ForQueryArgument(address, part.Name)).Prepend(address),
            _ => [address]
        };
    }

    static bool IsHandledWithSlice(WorkspaceSyntaxEntry entry, SemanticAddress address) =>
        entry.Node is ProjectionSyntax || address.Kind == SemanticKind.EventContract || address.OwnerKind == SemanticKind.EventContract;

    static IEnumerable<SemanticAddress> TriggerAddresses(TriggerSyntax trigger, ApplicationIdentity application)
    {
        var address = SemanticAddress.ForTrigger(application, trigger.Name);
        return trigger.Data.Select(value => SemanticAddress.ForProperty(address, value.Name)).Prepend(address);
    }

    static IEnumerable<SemanticAddress> SliceAddresses(SliceSyntax slice, SemanticAddress address) =>
        slice.Captures.Select(capture => SemanticAddress.ForCapture(address, capture.Name))
            .Concat(slice.GraphQueries.Select(query => SemanticAddress.ForQuery(address, query.Name)))
            .Concat(slice.Screens.Select(screen => SemanticAddress.ForScreen(address, screen.Name)))
            .Concat(slice.Projections.SelectMany(projection => ProjectionAddresses(address, projection)))
            .Concat(EventDeclarations.In(slice).GroupBy(value => value.Name, StringComparer.Ordinal).SelectMany(events => EventAddresses(address, events)));

    static IEnumerable<SemanticAddress> ProjectionAddresses(SemanticAddress slice, ProjectionSyntax projection)
    {
        var variants = projection.Blocks.OfType<ProjectionVariantSyntax>().ToArray();
        return variants.Length == 0
            ? [SemanticAddress.ForProjection(slice, projection.Name)]
            : variants.Select(variant => SemanticAddress.ForProjection(slice, SemanticAddress.ProjectionVariantName(projection.Name, variant.Name)));
    }

    static IEnumerable<SemanticAddress> EventAddresses(SemanticAddress slice, IGrouping<string, EventSyntax> events)
    {
        var contract = SemanticAddress.ForEventContract(slice, events.Key);
        var hasHistory = events.Skip(1).Any();
        return events.SelectMany(declaration => declaration.Properties.Select(property => hasHistory
            ? SemanticAddress.ForEventProperty(contract, new(declaration.Generation), property.Name)
            : SemanticAddress.ForProperty(contract, property.Name))).Prepend(contract);
    }
}
