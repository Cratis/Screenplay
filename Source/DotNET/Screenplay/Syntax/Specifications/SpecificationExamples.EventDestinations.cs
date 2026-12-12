// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Syntax.Specifications;

public static partial class SpecificationExamples
{
    private sealed partial class Expansion
    {
        readonly Dictionary<object, Dictionary<EventSyntax, TypeRefSyntax?>> _destinationTypes = new(ReferenceEqualityComparer.Instance);
        List<Dictionary<EventSyntax, List<EventSyntax>>>? _foldedEvents;
        EventSyntax[]? _declaredEvents;

        static TypeRefSyntax? UniqueDestinationType(IEnumerable<TypeRefSyntax> types) =>
            types.DistinctBy(type => (type.Name, type.IsOptional, type.IsCollection)).ToArray() is [var type] ? type : null;

        static bool HasStreamPartAssignment(SpecificationStreamSyntax route, PropertyMappingSyntax assignment) =>
            route.StreamIdParts.Any(part => ReferenceEquals(part.Source, assignment.Source));

        TypeRefSyntax? EventParameterTarget(SpecificationEventSyntax occurrence, PropertyMappingSyntax assignment, DeclarationScope scope)
        {
            var route = occurrence.Stream;
            if (route is not null && HasStreamPartAssignment(route, assignment))
            {
                return ResolveStream(route)?.StreamIdParts.SingleOrDefault(part => part.Name == assignment.Property)?.Type;
            }
            if (assignment.Property == "streamId" && route is not null) return ResolveStream(route)?.StreamId;
            if (assignment.Property == "for") return EventDestinationTarget(occurrence, scope);

            return PropertyType(_declarations!.Event(occurrence.EventType, scope)?.Properties, assignment.Property);
        }

        EventSourceResolution ResolveRoute(SpecificationStreamSyntax route) => new EventSourceCatalog(_application).Resolve(route.EventSource, route.Stream);

        EventStreamSyntax? ResolveStream(SpecificationStreamSyntax route)
        {
            var resolution = ResolveRoute(route);
            return resolution.Kind == EventSourceResolutionKind.Unique ? resolution.Streams[0] : null;
        }

        TypeRefSyntax? EventDestinationTarget(SpecificationEventSyntax occurrence, DeclarationScope scope)
        {
            if (occurrence.Stream is not { } route) return DeclaredEventDestination(occurrence.EventType, scope);
            var source = ResolveRoute(route);
            if (source.Kind != EventSourceResolutionKind.Unique) return null;

            return source.Sources[0].Identifier ?? DeclaredEventDestination(occurrence.EventType, scope);
        }

        TypeRefSyntax? DeclaredEventDestination(string eventName, DeclarationScope scope)
        {
            var declaration = _declarations!.Event(eventName, scope);
            if (declaration is null) return null;
            var local = _slices.Find(owner => owner.Scope.Segments.SequenceEqual(scope.Segments)).Slice;

            return DestinationType(declaration, local);
        }

        // Memoized per expansion by declaring slice and resolved event; unresolved and ambiguous (null) results are cached too.
        TypeRefSyntax? DestinationType(EventSyntax eventDeclaration, SliceSyntax? local)
        {
            var key = (object?)local ?? _slices;
            if (!_destinationTypes.TryGetValue(key, out var events)) _destinationTypes[key] = events = new(ReferenceEqualityComparer.Instance);
            if (events.TryGetValue(eventDeclaration, out var cached)) return cached;
            return events[eventDeclaration] = UniqueDestinationType(CommandDestinationTypesFor(eventDeclaration, local)) ?? UniqueDestinationType(CommandDestinationTypesFor(eventDeclaration)) ?? UniqueDestinationType(EventDestinationTypes(eventDeclaration, [])) ?? ProjectedEventSourceIdentity.TypeFor(_application, eventDeclaration.Name);
        }

        IEnumerable<TypeRefSyntax> CommandDestinationTypesFor(EventSyntax eventDeclaration, SliceSyntax? local = null) =>
            _slices.Where(owner => local is null || ReferenceEquals(owner.Slice, local))
                .SelectMany(owner => owner.Slice.Commands.SelectMany(command => CommandDestinationTypesFor(command, eventDeclaration, owner)));

        IEnumerable<TypeRefSyntax> CommandDestinationTypesFor(CommandSyntax command, EventSyntax eventDeclaration, (SliceSyntax Slice, DeclarationScope Scope) owner)
        {
            var productions = command.Produces.Where(produced => _declarations!.Productions.IsEventProduction(produced, owner.Slice)).ToArray();
            foreach (var produced in productions.Where(produced => ProducesEvent(produced, eventDeclaration, owner.Scope)))
            {
                if (CommandDestinationTypes.DestinationType(command, produced, productions, _declarations!) is { } type) yield return type;
            }
        }

        IEnumerable<TypeRefSyntax> EventDestinationTypes(EventSyntax eventDeclaration, HashSet<EventSyntax> visited)
        {
            if (!visited.Add(eventDeclaration)) yield break;
            var commandTypes = CommandDestinationTypesFor(eventDeclaration).ToArray();
            foreach (var type in commandTypes) yield return type;
            foreach (var ((slice, scope), foldedEvents) in _slices.Zip(FoldedEventsBySlice()))
            {
                foreach (var type in ReactionDestinationTypes((slice, scope), eventDeclaration, visited)) yield return type;
                if (CaptureAppendsEvent((slice, scope), eventDeclaration))
                {
                    yield return UniqueDestinationType(commandTypes) ?? new("String", false, false, eventDeclaration.Location);
                }
                foreach (var type in foldedEvents.GetValueOrDefault(eventDeclaration, []).SelectMany(folded => EventDestinationTypes(folded, visited))) yield return type;
            }
        }

        IEnumerable<TypeRefSyntax> ReactionDestinationTypes((SliceSyntax Slice, DeclarationScope Scope) owner, EventSyntax eventDeclaration, HashSet<EventSyntax> visited) =>
            owner.Slice.Reactions.SelectMany(reaction => reaction.Triggers)
                .SelectMany(trigger => ReactionDestinationTypes(trigger, owner.Scope, eventDeclaration, visited));

        IEnumerable<TypeRefSyntax> ReactionDestinationTypes(ReactionTriggerSyntax trigger, DeclarationScope scope, EventSyntax eventDeclaration, HashSet<EventSyntax> visited)
        {
            var sourceEvent = trigger.Source is NamedTriggerSourceSyntax named ? _declarations!.Event(named.Name, scope) : null;

            return (trigger.Produces ?? []).Where(produced => ProducesEvent(produced, eventDeclaration, scope))
                .SelectMany(produced => ReactionProductionTypes(produced, (trigger.Source, sourceEvent), visited));
        }

        IEnumerable<TypeRefSyntax> ReactionProductionTypes(ProducesSyntax produced, (TriggerSourceSyntax Trigger, EventSyntax? Event) source, HashSet<EventSyntax> visited) => produced.For switch
        {
            PathExpressionSyntax path => ReactionPathType(path, source) is { } type ? [type] : [],
            LiteralExpressionSyntax => [new("String", false, false, produced.Location)],
            null when source.Event is { } sourceEvent => EventDestinationTypes(sourceEvent, visited),
            _ => []
        };

        TypeRefSyntax? ReactionPathType(PathExpressionSyntax path, (TriggerSourceSyntax Trigger, EventSyntax? Event) source) =>
            _declarations!.Property(source.Event?.Properties, path.Path, out _)?.Type ??
            (source.Trigger is NamedTriggerSourceSyntax named
                ? (_application.Triggers ?? []).SingleOrDefault(declared => declared.Name == named.Name)?.Data.SingleOrDefault(property => property.Name == path.Path)?.Type
                : null);

        bool ProducesEvent(ProducesSyntax production, EventSyntax eventDeclaration, DeclarationScope scope) =>
            ReferenceEquals(_declarations!.Event(production.Event, scope), eventDeclaration);

        bool CaptureAppendsEvent((SliceSyntax Slice, DeclarationScope Scope) owner, EventSyntax eventDeclaration) =>
            owner.Slice.Captures.SelectMany(capture => capture.Appends.Concat(capture.Children.SelectMany(child => child.Appends)).Concat(capture.Nested.SelectMany(nested => nested.Appends)))
                .Any(append => ReferenceEquals(_declarations!.Event(append.Event, owner.Scope), eventDeclaration));

        // An outbound event projection publishes the facts it folds, so those facts' event-source types are the event's.
        // Indexed once per expansion, per declaring slice, rather than resolving every projection for every lookup.
        List<Dictionary<EventSyntax, List<EventSyntax>>> FoldedEventsBySlice() =>
            _foldedEvents ??= [.. _slices.Select(owner => FoldedEvents(owner.Slice, owner.Scope))];

        Dictionary<EventSyntax, List<EventSyntax>> FoldedEvents(SliceSyntax slice, DeclarationScope scope)
        {
            var published = new Dictionary<EventSyntax, List<EventSyntax>>(ReferenceEqualityComparer.Instance);
            foreach (var projection in slice.Projections)
            {
                if (PublishedEvent(projection, scope) is not { } target) continue;
                if (!published.TryGetValue(target, out var folded)) published[target] = folded = [];
                folded.AddRange(projection.Blocks.SelectMany(block => FoldedEvents(block, scope)));
            }

            return published;
        }

        EventSyntax? PublishedEvent(ProjectionSyntax projection, DeclarationScope scope) =>
            projection.ReadModel is { } target && _declarations!.Resolve(target, scope, owner => owner.ReadModels ?? [], item => item.Name) is null
                ? _declarations.Event(target, scope)
                : null;

        IEnumerable<EventSyntax> FoldedEvents(ProjectionBlockSyntax block, DeclarationScope scope) => block switch
        {
            FromSyntax from => from.Events.Select(spec => _declarations!.Event(spec.Event, scope)).OfType<EventSyntax>(),
            EverySyntax or AllSyntax => _declaredEvents ??= [.. _slices.SelectMany(owner => EventDeclarations.In(owner.Slice)
                .Select(declared => _declarations!.Event(declared.Name, owner.Scope))).OfType<EventSyntax>()],
            _ => []
        };
    }
}
