// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

internal static class SemanticDecisionReadAdmission
{
    internal static SemanticDecisionReadRefusal? Key(SemanticProperty key, IReadOnlyDictionary<SemanticId, SemanticConcept> concepts)
    {
        if (key.IsGenerated) return SemanticDecisionReadRefusal.GeneratedKey;
        if (key.Type.IsOptional) return SemanticDecisionReadRefusal.OptionalKey;
        if (key.Type.IsCollection) return SemanticDecisionReadRefusal.CollectionKey;
        var concept = key.Type.Kind == SemanticTypeReferenceKind.Concept ? concepts.GetValueOrDefault(key.Type.Target) : null;
        var primitive = key.Type.Kind == SemanticTypeReferenceKind.Primitive ? key.Type.Primitive : concept?.Primitive;
        var enumeration = concept is { Values.IsEmpty: false };
        return !enumeration && primitive is SemanticPrimitiveType.Text or SemanticPrimitiveType.Uuid ? null : SemanticDecisionReadRefusal.KeyType;
    }

    internal static bool Routed(bool commandRoute, bool namedSequence, IEnumerable<SemanticProjection> projections, IEnumerable<(SemanticId EventContract, bool Routed)> producers)
    {
        var handled = HandledEvents(projections);
        return commandRoute || namedSequence || producers.Any(producer => producer.Routed && handled.Contains(producer.EventContract));
    }

    internal static bool Routed(
        bool commandRoute,
        bool namedSequence,
        IEnumerable<SemanticProjection> projections,
        IEnumerable<(SemanticId EventContract, SemanticObserverFilter? Route)> producers,
        SemanticObserverFilter? readRoute)
    {
        return readRoute is not null ? namedSequence : Routed(commandRoute, namedSequence, projections, producers.Select(producer => (producer.EventContract, producer.Route is not null)));
    }

    internal static bool HasOtherProducers(IEnumerable<SemanticProjection> projections, IEnumerable<(SemanticId EventContract, SemanticObserverFilter? Route)> producers, SemanticObserverFilter readRoute)
    {
        var handled = HandledEvents(projections);
        return producers.Any(producer => producer.Route != readRoute && handled.Contains(producer.EventContract));
    }

    internal static HashSet<SemanticId> HandledEvents(IEnumerable<SemanticProjection> projections) =>
        projections.SelectMany(projection => projection.Scope is { } scope
            ? scope.From.Select(from => from.EventContract).Concat(scope.Removals.Select(removal => removal.EventContract))
            : projection.Transitions.Select(transition => transition.EventContract)).ToHashSet();

    internal static SemanticDecisionReadRefusal? Reducer(int count, bool hasProjection, bool hasReadScope, bool hasStreamFilter, bool hasFilter, bool hasEvents)
    {
        if (count != 1 || hasProjection) return SemanticDecisionReadRefusal.Reducer;
        if (hasReadScope || hasStreamFilter) return SemanticDecisionReadRefusal.StreamReducer;
        if (hasFilter) return SemanticDecisionReadRefusal.ReducerFilters;
        return hasEvents ? null : SemanticDecisionReadRefusal.EmptyHandledSet;
    }

    internal static SemanticDecisionReadRefusal? StreamScope(SemanticObserverFilter? view, SemanticObserverFilter? read, bool allStreams, bool missingId)
    {
        if (allStreams) return SemanticDecisionReadRefusal.AllStreams;
        if (read is null) return view is null ? null : SemanticDecisionReadRefusal.StreamScopeRequired;
        if (view is not null && view != read) return SemanticDecisionReadRefusal.StreamScopeMismatch;
        return missingId ? SemanticDecisionReadRefusal.StreamIdRequired : null;
    }

    // Capture appends have no output-route member in the admitted ESM; their source filter is not an output route.
    internal static bool HasPossibleEventRoute(SemanticCommand command) => command.Handler is { ResultVersion: 2 } handler && handler.PossibleEvents.Any(entry => entry.Route is not null);

    internal static IEnumerable<(SemanticId EventContract, bool Routed)> Producers(IEnumerable<SemanticSlice> slices) =>
        ProducerRoutes(slices).Select(producer => (producer.EventContract, producer.Route is not null));

    internal static IEnumerable<(SemanticId EventContract, SemanticObserverFilter? Route)> ProducerRoutes(IEnumerable<SemanticSlice> slices) =>
        slices.SelectMany(slice => ProducerItems(slice.Commands).SelectMany(command => ProducerItems(command.Produces).Concat(command.Handler is { ResultVersion: 2 } handler ? ProducerItems(handler.PossibleEvents) : []).Select(produced =>
                (produced.EventContract, Scope(produced.Route ?? command.Route))))
            .Concat(ProducerItems(slice.Reactions).SelectMany(reaction => ProducerItems(reaction.Triggers)).SelectMany(trigger =>
                ProducerItems(trigger.Produces).Concat(ProducerItems(trigger.Invokes).SelectMany(invocation => ProducerItems(invocation.OnRefused)).SelectMany(branch => ProducerItems(branch.Produces))))
                .Select(produced => (produced.EventContract, Scope(produced.Route))))
            .Concat(ProducerItems(slice.Captures).SelectMany(capture => ProducerItems(capture.Appends)
                    .Concat(ProducerItems(capture.Children).SelectMany(child => ProducerItems(child.Appends)))
                    .Concat(ProducerItems(capture.Nested).SelectMany(nested => ProducerItems(nested.Appends))))
                .Select(append => (append.EventContract, (SemanticObserverFilter?)null))));

    internal static SemanticObserverFilter? Scope(SemanticCommandRoute? route) => route is null ? null : new(route.Source, route.Stream);

    internal static SemanticDecisionReadRefusal? View(IEnumerable<SemanticProjection> projections, bool routed)
    {
        var builders = projections.ToArray();
        var handled = new HashSet<SemanticId>();
        var removes = false;
        foreach (var projection in builders)
        {
            if (projection.Scope is not { } scope)
            {
                if (!projection.Transitions.IsEmpty) return SemanticDecisionReadRefusal.PayloadKey;
                continue;
            }
            if (!scope.Joins.IsEmpty || !scope.JoinRemovals.IsEmpty) return SemanticDecisionReadRefusal.Join;
            if (!scope.Children.IsEmpty || !scope.Nested.IsEmpty || scope.From.Any(from => from.ParentKey is not null) || scope.Removals.Any(removal => removal.ParentKey is not null)) return SemanticDecisionReadRefusal.Children;
            if (scope.Every is not null) return SemanticDecisionReadRefusal.OpenSubscription;
            foreach (var key in scope.From.Select(from => from.Key).Concat(scope.Removals.Select(removal => removal.Key)))
            {
                if (key is SemanticProjectionCompositeKey or SemanticProjectionPartsKey) return SemanticDecisionReadRefusal.ByParts;
                if (key is not SemanticProjectionValueKey { Value: SemanticProjectionEventSourceIdentity }) return SemanticDecisionReadRefusal.PayloadKey;
            }
            handled.UnionWith(scope.From.Select(from => from.EventContract));
            handled.UnionWith(scope.Removals.Select(removal => removal.EventContract));
            removes |= !scope.Removals.IsEmpty;
        }
        if (routed) return SemanticDecisionReadRefusal.NamedSourceOrStream;
        if (handled.Count == 0) return SemanticDecisionReadRefusal.EmptyHandledSet;
        return removes ? null : SemanticDecisionReadRefusal.NoRemoval;
    }

    static ImmutableArray<T> ProducerItems<T>(ImmutableArray<T> items)
        where T : class =>
        !items.IsDefault && items.All(item => item is not null)
            ? items
            : throw new InvalidSemanticContract("Decision read producer collections must be initialized and contain no null entries.");
}
