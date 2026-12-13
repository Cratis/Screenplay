// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Finds contradictions between stated specification values and declarative producer mappings.
/// </summary>
internal static partial class SpecificationOutcomeConsistencyValidator
{
    /// <summary>
    /// Checks outcomes without executing handlers or interpreting opaque expressions.
    /// </summary>
    /// <param name="declarations">The application declarations.</param>
    /// <param name="context">The diagnostic sink.</param>
    public static void Validate(ConsistencyDeclarations declarations, ParserContext context) => new Validation(declarations, context).Validate();

    sealed class Validation(ConsistencyDeclarations declarations, ParserContext context)
    {
        internal void Validate()
        {
            foreach (var (slice, scope) in declarations.Slices)
            {
                foreach (var specification in slice.Specifications) ValidateInvocations(specification, slice, scope);
                foreach (var specification in slice.Specifications.Where(specification => specification.When is not null))
                {
                    ValidateCommandOutcomes(specification, scope);
                }
            }
        }

        static bool IsDeclarativeProducer(CommandSyntax command) => command.Handler is null && command.Produces.Any();

        void ValidateCommandOutcomes(SpecificationSyntax specification, DeclarationScope scope)
        {
            var when = specification.When!;
            var command = declarations.Resolve(when.CommandType, scope, item => item.Commands, node => node.Name);
            if (command is not { } resolved || !IsDeclarativeProducer(resolved.Node)) return;
            var values = new CommandValues(when, resolved.Node, declarations);
            foreach (var expected in specification.ThenEvents)
            {
                var commandSlice = declarations.Slices.First(entry => ReferenceEquals(entry.Scope, resolved.Scope)).Slice;
                ValidateEvent(expected, scope, values, (commandSlice, resolved.Scope));
            }
        }

        // A specification runs its own slice only, so only a reaction that slice declares can make the stated invocation.
        void ValidateInvocations(SpecificationSyntax specification, SliceSyntax slice, DeclarationScope scope)
        {
            foreach (var expected in specification.ThenInvocations)
            {
                if (declarations.Resolve(expected.Command, scope, entry => entry.Commands, node => node.Name) is not { } command) continue;
                if (MayInvoke(slice, scope, command.Node)) continue;

                context.Error(
                    DiagnosticCodes.UnreachableSpecificationInvocation,
                    $"Specification '{specification.Name}' states 'then invokes {expected.Command}', but no reaction of its slice '{slice.Name}' invokes '{command.Node.Name}'",
                    expected.Location);
            }
        }

        bool MayInvoke(SliceSyntax slice, DeclarationScope scope, CommandSyntax command)
        {
            var triggers = slice.Reactions.SelectMany(reaction => reaction.Triggers).ToArray();
            if (triggers.Any(trigger => trigger.File is not null || trigger.Code is not null)) return true;
            return triggers.SelectMany(trigger => trigger.Invokes ?? [])
                .Any(invocation => ReferenceEquals(declarations.Resolve(invocation.Command, scope, entry => entry.Commands, node => node.Name)?.Node, command));
        }

        void ValidateEvent(SpecificationEventSyntax expected, DeclarationScope scope, CommandValues values, (SliceSyntax Slice, DeclarationScope Scope) owner)
        {
            var eventType = declarations.Event(expected.EventType, scope);
            if (eventType is null) return;

            var command = values.Command;

            // An ambiguous target may still be the expected event; never pretend its kind is decided.
            if (command.Produces.Any(producer => declarations.Productions.Resolve(producer.Event, owner.Slice).Kind == AuthoringProductionKind.Ambiguous)) return;
            var producers = command.Produces.Where(producer => declarations.Productions.IsEventProduction(producer, owner.Slice)).ToList();
            var candidates = producers.Where(producer => declarations.Event(producer.Event, owner.Scope) == eventType).ToList();
            if (producers.Exists(producer => declarations.Event(producer.Event, owner.Scope) is null)) return;

            // A reachable reaction may append another occurrence of the command's own event type too. Defer
            // values to execution only when the event can follow through the closed-world occurrence graph.
            if (new OccurrenceReachability(owner.Slice, eventType, declarations).MayFollowCommand(values, owner.Scope)) return;
            if (candidates.TrueForAll(producer => values.Contradicts(producer, expected, eventType)))
            {
                context.Error(
                    DiagnosticCodes.UnreachableSpecificationOutcome,
                    $"Specification outcome '{expected.EventType}' cannot be produced by '{command.Name}' from the stated 'when' values under its declared mappings",
                    expected.Location);
            }
        }
    }
}
