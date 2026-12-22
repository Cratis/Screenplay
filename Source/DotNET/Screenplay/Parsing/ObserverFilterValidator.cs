// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static class ObserverFilterValidator
{
    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        var catalog = new EventSourceCatalog(application);
        var producers = new Lazy<ProducerIndex>(() => new ProducerIndex(declarations));
        foreach (var (slice, scope) in declarations.Slices)
        {
            foreach (var reaction in slice.Reactions.Where(reaction => reaction.From is not null))
            {
                var filter = reaction.From!;
                if (!Resolve(filter, catalog, context)) continue;
                foreach (var trigger in reaction.Triggers)
                {
                    if (trigger.Source is not NamedTriggerSourceSyntax named || declarations.Event(named.Name, scope) is not { } @event)
                    {
                        context.Error(DiagnosticCodes.InvalidObserverFilter, "A filtered reaction requires only 'when <Event>' triggers on declared events.", trigger.Location);
                        continue;
                    }
                    WarnIfExcluded(filter, @event, producers.Value, context);
                }
            }
            foreach (var reducer in (slice.Reducers ?? []).Where(reducer => reducer.From is not null))
            {
                var filter = reducer.From!;
                if (!Resolve(filter, catalog, context)) continue;
                foreach (var rule in reducer.Rules)
                {
                    if (declarations.Event(rule.Event, scope) is { } @event) WarnIfExcluded(filter, @event, producers.Value, context);
                }
            }
        }
    }

    static bool Resolve(ObserverFilterSyntax filter, EventSourceCatalog catalog, ParserContext context)
    {
        var resolution = filter.Stream is null ? catalog.Resolve(filter.EventSource) : catalog.Resolve(filter.EventSource, filter.Stream);
        if (resolution.Kind == EventSourceResolutionKind.Unique) return true;
        context.Error(DiagnosticCodes.InvalidObserverFilter, "An observer filter must name one physical event source and, when supplied, one stream belonging to it.", filter.Location);

        return false;
    }

    static void WarnIfExcluded(ObserverFilterSyntax filter, EventSyntax @event, ProducerIndex producers, ParserContext context)
    {
        if (@event.Origin is not null || producers.HasHandler) return;
        if (producers.RoutesByEvent.TryGetValue(@event, out var routes) && routes.TrueForAll(route => route is null || route.EventSource != filter.EventSource || (filter.Stream is not null && route.Stream != filter.Stream)))
        {
            context.Warning(DiagnosticCodes.ObserverFilterExcludesEveryProducer, $"The observer filter excludes every statically known producer of '{@event.Name}'.", filter.Location);
        }
    }

    // Every statically known producer route of every event, collected in one pass over the slices.
    sealed class ProducerIndex
    {
        internal ProducerIndex(ConsistencyDeclarations declarations)
        {
            var hasHandler = false;
            foreach (var (slice, scope) in declarations.Slices)
            {
                foreach (var command in slice.Commands)
                {
                    if (command.Handler is not null) hasHandler = true;
                    foreach (var produced in command.Produces) Add(declarations.Event(produced.Event, scope), produced.Stream ?? command.Stream);
                }
                foreach (var produced in slice.Reactions.SelectMany(reaction => reaction.Triggers).SelectMany(ReactionProductions.In)) Add(declarations.Event(produced.Event, scope), null);
                foreach (var append in slice.Captures.SelectMany(capture => capture.Appends.Concat(capture.Children.SelectMany(child => child.Appends)).Concat(capture.Nested.SelectMany(nested => nested.Appends))))
                {
                    Add(declarations.Event(append.Event, scope), null);
                }
                foreach (var target in slice.Projections.Select(projection => projection.ReadModel ?? projection.Name).Concat((slice.Reducers ?? []).Select(reducer => reducer.ReadModel)))
                {
                    if (declarations.Event(target, scope) is { Visibility: EventVisibility.Public } @event) Add(@event, null);
                }
            }

            HasHandler = hasHandler;
        }

        internal bool HasHandler { get; }

        internal Dictionary<EventSyntax, List<CommandStreamSyntax?>> RoutesByEvent { get; } = new(ReferenceEqualityComparer.Instance);

        void Add(EventSyntax? @event, CommandStreamSyntax? route)
        {
            if (@event is null) return;
            if (!RoutesByEvent.TryGetValue(@event, out var routes)) RoutesByEvent[@event] = routes = [];
            routes.Add(route);
        }
    }
}
