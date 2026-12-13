// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Workspaces;

static class WorkspaceSyntaxAddresses
{
    internal static SemanticAddress? Address(SyntaxNode node, string? member, ImmutableArray<WorkspaceSyntaxEntry> ancestors, ApplicationIdentity application, IReadOnlyDictionary<string, int>? standaloneEventCounts)
    {
        var parent = ancestors.LastOrDefault();
        if (parent is null && node is ApplicationSyntax)
        {
            return SemanticAddress.ForApplication(application);
        }

        if (parent?.Node is ApplicationSyntax)
        {
            return ApplicationMemberAddress(application, node, member);
        }

        var owner = parent?.Address;
        return (node, member) switch
        {
            (EventStreamSyntax stream, "streams") when owner?.Kind == SemanticKind.EventSource => SemanticAddress.ForEventStream(owner, stream.Name),
            (FeatureSyntax feature, "features") when owner?.Kind is SemanticKind.Module or SemanticKind.Feature => FeatureAddress(application, ancestors, feature),
            (SliceSyntax slice, "slices") when owner?.Kind == SemanticKind.Feature => SliceAddress(application, ancestors, slice),
            (SpecificationCaseSyntax row, _) when parent?.Node is SpecificationSyntax table => CaseAddress(ancestors, table, row),
            (EventSyntax inlineEvent, "inlineEvent") when parent?.Node is ProducesSyntax => InlineEventAddress(ancestors, inlineEvent),
            _ => OwnedAddress(node, member, ancestors, standaloneEventCounts)
        };
    }

    internal static ImmutableArray<SemanticAddress> Declarations(ApplicationSyntax syntax, SemanticIdentityCatalog catalog)
    {
        var entries = WorkspaceSyntaxIndex.ForSyntax(syntax, catalog);

        // Historical event shapes share a contract address, but their generation-qualified
        // properties each claim their own address.
        var currentEvents = entries.Where(entry => entry.Node is EventSyntax && entry.Address is not null)
            .GroupBy(entry => entry.Address!)
            .Select(group => group.OrderByDescending(entry => ((EventSyntax)entry.Node).Generation).First().Handle)
            .ToHashSet();
        var groups = entries.Where(entry => entry.Address is not null &&
                (entry.Node is not SpecificationSyntax specification || !specification.Cases.Any()) &&
                (entry.Node is not EventSyntax || currentEvents.Contains(entry.Handle)))
            .GroupBy(entry => entry.Address!);
        foreach (var group in groups.Where(group => group.Count() > 1 && group.Key.Kind is not (SemanticKind.Application or SemanticKind.Module or SemanticKind.Feature)))
        {
            throw new InvalidSemanticContract($"Multiple source occurrences claim semantic {group.Key.Kind} '{group.Key.Name}'.");
        }

        return [.. groups.Select(group => group.Key).Order(WorkspaceSemanticAddressComparer.Instance)];
    }

    static SemanticAddress? ApplicationMemberAddress(ApplicationIdentity application, SyntaxNode node, string? member) => (node, member) switch
    {
        (ModuleSyntax module, "modules") => SemanticAddress.ForModule(application, module.Name),
        (ConceptSyntax concept, "concepts") => SemanticAddress.ForConcept(application, concept.Name),
        (TypeSyntax type, "types") => SemanticAddress.ForCompositeType(application, type.Name),
        (EventSourceSyntax source, "eventSources") => SemanticAddress.ForEventSource(application, source.Name),
        _ => null
    };

    static SemanticAddress? FeatureAddress(ApplicationIdentity application, ImmutableArray<WorkspaceSyntaxEntry> ancestors, FeatureSyntax feature) =>
        ModuleName(ancestors) is { } module ? SemanticAddress.ForFeature(application, module, [.. FeatureNames(ancestors), feature.Name]) : null;

    static SemanticAddress? SliceAddress(ApplicationIdentity application, ImmutableArray<WorkspaceSyntaxEntry> ancestors, SliceSyntax slice) =>
        ModuleName(ancestors) is { } module ? SemanticAddress.ForSlice(application, module, FeatureNames(ancestors), slice.Name) : null;

    static string? ModuleName(ImmutableArray<WorkspaceSyntaxEntry> ancestors) =>
        ancestors.Select(entry => entry.Node).OfType<ModuleSyntax>().FirstOrDefault()?.Name;

    static ImmutableArray<string> FeatureNames(ImmutableArray<WorkspaceSyntaxEntry> ancestors) =>
        ancestors.Select(entry => entry.Node).OfType<FeatureSyntax>().Select(feature => feature.Name).ToImmutableArray();

    static SemanticAddress? CaseAddress(ImmutableArray<WorkspaceSyntaxEntry> ancestors, SpecificationSyntax table, SpecificationCaseSyntax row) =>
        EnclosingSlice(ancestors) is { } slice ? SemanticAddress.ForSpecification(slice, $"{table.Name}_{row.Name}") : null;

    // Inline declaration placement is authoring structure, not event contract ownership.
    static SemanticAddress? InlineEventAddress(ImmutableArray<WorkspaceSyntaxEntry> ancestors, EventSyntax inlineEvent) =>
        EnclosingSlice(ancestors) is { } slice ? SemanticAddress.ForEventContract(slice, inlineEvent.Name) : null;

    static SemanticAddress? EnclosingSlice(ImmutableArray<WorkspaceSyntaxEntry> ancestors) =>
        ancestors.LastOrDefault(entry => entry.Node is SliceSyntax)?.Address;

    static SemanticAddress? OwnedAddress(SyntaxNode node, string? member, ImmutableArray<WorkspaceSyntaxEntry> ancestors, IReadOnlyDictionary<string, int>? standaloneEventCounts)
    {
        if (ancestors.LastOrDefault()?.Address is not { } owner)
        {
            return null;
        }

        return owner.Kind switch
        {
            SemanticKind.Slice => SliceMemberAddress(owner, node, member),
            SemanticKind.CompositeType or SemanticKind.Command or SemanticKind.EventContract or SemanticKind.ReadModel
                when node is PropertySyntax property && member == "properties" => PropertyAddress(owner, property, ancestors, standaloneEventCounts),
            SemanticKind.Query when node is QueryParameterSyntax argument && (member == "by" || member == "filters") => SemanticAddress.ForQueryArgument(owner, argument.Name),
            _ => null
        };
    }

    static SemanticAddress? SliceMemberAddress(SemanticAddress slice, SyntaxNode node, string? member) => (node, member) switch
    {
        (CommandSyntax command, "commands") => SemanticAddress.ForCommand(slice, command.Name),
        (EventSyntax @event, "events") => SemanticAddress.ForEventContract(slice, @event.Name),
        (ReadModelSyntax readModel, "readModels") => SemanticAddress.ForReadModel(slice, readModel.Name),
        (ProjectionSyntax projection, "projections") => SemanticAddress.ForProjection(slice, projection.Name),
        (ReactionSyntax reaction, "reactions") => SemanticAddress.ForReaction(slice, reaction.Name),
        (QuerySyntax query, "queries") => SemanticAddress.ForQuery(slice, query.Name),
        (SpecificationSyntax specification, "specifications") when !specification.Cases.Any() => SemanticAddress.ForSpecification(slice, specification.Name),
        _ => null
    };

    static SemanticAddress PropertyAddress(SemanticAddress owner, PropertySyntax property, ImmutableArray<WorkspaceSyntaxEntry> ancestors, IReadOnlyDictionary<string, int>? standaloneEventCounts)
    {
        if (owner.Kind == SemanticKind.EventContract && StandaloneEvent(ancestors) is { } @event && standaloneEventCounts?.GetValueOrDefault(@event.Name) > 1)
        {
            return SemanticAddress.ForEventProperty(owner, new(@event.Generation), property.Name);
        }

        return SemanticAddress.ForProperty(owner, property.Name);
    }

    static EventSyntax? StandaloneEvent(ImmutableArray<WorkspaceSyntaxEntry> ancestors) =>
        ancestors.Length >= 2 && ancestors[^2].Node is SliceSyntax ? ancestors[^1].Node as EventSyntax : null;
}
