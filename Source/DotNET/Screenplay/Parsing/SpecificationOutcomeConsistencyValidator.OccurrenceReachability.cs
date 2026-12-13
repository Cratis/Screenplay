// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Parsing;

internal static partial class SpecificationOutcomeConsistencyValidator
{
    // Over-approximate occurrence reachability, not termination or guard truth. A reachable opaque or
    // unresolved effect defeats proof; an unrelated host signal or event reaction does not. Visited
    // declarations bound cycles without guessing whether runtime guards make them settle.
    sealed class OccurrenceReachability(SliceSyntax commandSlice, EventSyntax expected, ConsistencyDeclarations declarations)
    {
        readonly Queue<EventSyntax> _pending = new();
        readonly HashSet<EventSyntax> _seen = [];
        readonly HashSet<CommandSyntax> _invoked = [];

        internal bool MayFollowCommand(CommandValues values, DeclarationScope commandScope)
        {
            if (EnqueueCommandRoots(values, commandScope)) return true;
            while (_pending.TryDequeue(out var occurrence))
            {
                if (!_seen.Add(occurrence)) continue;
                if (MayFollowOccurrence(occurrence)) return true;
            }

            return false;
        }

        bool EnqueueCommandRoots(CommandValues values, DeclarationScope commandScope)
        {
            foreach (var producer in values.Command.Produces.Where(producer => declarations.Productions.IsEventProduction(producer, commandSlice) &&
                values.Condition(producer.When) != false))
            {
                if (declarations.Event(producer.Event, commandScope) is not { } root) return true;
                _pending.Enqueue(root);
            }

            return false;
        }

        bool MayFollowOccurrence(EventSyntax occurrence)
        {
            // A specification runs its own slice in isolation: only what that slice declares can follow the command.
            foreach (var (slice, scope) in declarations.Slices.Where(entry => ReferenceEquals(entry.Slice, commandSlice)))
            {
                if (MayPublish(slice, scope, occurrence)) return true;
                if (MayReact(slice, scope, occurrence)) return true;
            }

            return false;
        }

        bool MayPublish(SliceSyntax slice, DeclarationScope scope, EventSyntax occurrence)
        {
            // An outbound Translate slice publishes the event its projection folds (decision 0098); within the slice it follows the command.
            foreach (var projection in slice.Projections.Where(projection => projection.ReadModel is not null))
            {
                if (!Folds(projection, scope, occurrence)) continue;
                if (declarations.Event(projection.ReadModel!, scope) is not { } published) continue;
                if (published == expected) return true;
                _pending.Enqueue(published);
            }

            return false;
        }

        bool Folds(ProjectionSyntax projection, DeclarationScope scope, EventSyntax occurrence) =>
            projection.Blocks.OfType<FromSyntax>().Any(from => from.Events.Any(spec => declarations.Event(spec.Event, scope) == occurrence));

        bool MayReact(SliceSyntax slice, DeclarationScope scope, EventSyntax occurrence) =>
            slice.Reactions.SelectMany(reaction => reaction.Triggers)
                .Any(trigger => MatchesOccurrence(trigger, scope, occurrence) && MayFollowTrigger(trigger, scope));

        bool MatchesOccurrence(ReactionTriggerSyntax trigger, DeclarationScope scope, EventSyntax occurrence) =>
            trigger.Source is NamedTriggerSourceSyntax named && declarations.Event(named.Name, scope) == occurrence;

        bool MayFollowTrigger(ReactionTriggerSyntax trigger, DeclarationScope scope)
        {
            if (trigger.File is not null || trigger.Code is not null) return true;
            if (ReactionProductions.In(trigger).Any(producer => MayProduce(producer.Event, scope))) return true;
            return (trigger.Invokes ?? []).Any(invocation => MayInvoke(invocation.Command, scope));
        }

        bool MayInvoke(string command, DeclarationScope scope)
        {
            var resolved = declarations.Resolve(command, scope, entry => entry.Commands, node => node.Name);
            if (resolved is not { } target || target.Node.Handler is not null) return true;
            if (!_invoked.Add(target.Node)) return false;
            var owner = declarations.Slices.First(entry => ReferenceEquals(entry.Scope, target.Scope)).Slice;

            // A command another slice owns is that slice's behavior; its facts do not follow in this slice's specification.
            if (!ReferenceEquals(owner, commandSlice)) return false;
            return target.Node.Produces.Any(producer => MayProduceFromCommand(producer, owner, target.Scope));
        }

        bool MayProduceFromCommand(ProducesSyntax producer, SliceSyntax owner, DeclarationScope scope)
        {
            var kind = declarations.Productions.Resolve(producer.Event, owner).Kind;
            if (kind == AuthoringProductionKind.Ambiguous) return true;
            return declarations.Productions.IsEventProduction(producer, owner) && MayProduce(producer.Event, scope);
        }

        bool MayProduce(string name, DeclarationScope scope)
        {
            if (declarations.Event(name, scope) is not { } produced || produced == expected) return true;
            _pending.Enqueue(produced);
            return false;
        }
    }
}
