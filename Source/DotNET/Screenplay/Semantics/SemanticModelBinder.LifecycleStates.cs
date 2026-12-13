// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        SemanticStateMachine? BindStateMachine(StateMachineSyntax machine, Dictionary<string, SemanticCommand> commands)
        {
            var before = _diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            if (SubjectOf(machine.Follows, machine.Location) is not { } followed) return null;
            var states = new List<SemanticState>();
            var transitions = new List<SemanticStateTransition>();
            foreach (var state in machine.States)
            {
                var entering = BindStateEntries(new(machine.Name, state, followed), commands);
                states.Add(new(state.Name, state.IsInitial, state.IsFinal, entering));
                transitions.AddRange(BindStateTransitions(state, followed));
            }

            var specifications = machine.Specifications.Select(specification => BindLifecycleSpecification(specification, followed, commands, (machine, null))).OfType<SemanticLifecycleSpecification>().ToImmutableArray();
            return _diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error) > before ? null : new(machine.Name, followed.Model.Id, [.. states], [.. transitions]) { Specifications = specifications };
        }

        ImmutableArray<SemanticStateEntry> BindStateEntries(StateEntryContext state, Dictionary<string, SemanticCommand> commands)
        {
            var entries = ImmutableArray.CreateBuilder<SemanticStateEntry>();
            foreach (var entry in state.State.Entering)
            {
                if (BindStateEntry(entry, state, commands, entries.Count) is { } bound)
                {
                    entries.Add(bound);
                }
            }

            return entries.ToImmutable();
        }

        SemanticStateEntry? BindStateEntry(StateEntrySyntax entry, StateEntryContext state, Dictionary<string, SemanticCommand> commands, int entryIndex) => entry.EntryKind switch
        {
            StateEntryKind.Send => CommandId(commands, entry.Target, entry.Location) is { } command ? new(SemanticStateEntryKind.SendCommand, command, null) : null,
            StateEntryKind.Invoke => BindStateInvocation(entry, state),
            StateEntryKind.Body => BindStateBody(entry, state, entryIndex),
            _ => new(SemanticStateEntryKind.StartWorkflow, default, entry.Target)
        };

        SemanticStateEntry? BindStateInvocation(StateEntrySyntax entry, StateEntryContext state) =>
            BindLifecycleAbility($"State '{state.State.Name}'", entry.Target, entry.Mappings, entry.Location, state.Subject.Properties, null) is { } call
                ? new(SemanticStateEntryKind.InvokeAbility, default, null) { System = call.System, Ability = call.Ability, Inputs = call.Inputs }
                : null;

        SemanticStateEntry BindStateBody(StateEntrySyntax entry, StateEntryContext state, int entryIndex)
        {
            var requirement = RequireLifecycleBody(
                SemanticImplementationRole.StateEntryBody,
                state.Subject.Address,
                $"{state.Machine}/{state.State.Name}/{entryIndex}",
                entry.File,
                entry.Code);
            return new(SemanticStateEntryKind.RunBody, default, null) { RequirementId = requirement };
        }

        IEnumerable<SemanticStateTransition> BindStateTransitions(StateSyntax state, BoundReadModel followed)
        {
            foreach (var transition in state.Transitions)
            {
                if (BindStateTransition(state.Name, transition, followed) is { } bound)
                {
                    yield return bound;
                }
            }
        }

        SemanticStateTransition? BindStateTransition(string state, StateTransitionSyntax transition, BoundReadModel followed)
        {
            if (EventId(transition.Event, transition.Location) is not { } @event) return null;
            if (transition.When is null) return new(state, @event, null, transition.Target);
            return BindCondition(transition.When, followed.Properties) is { } guard ? new(state, @event, guard, transition.Target) : null;
        }

        sealed record StateEntryContext(string Machine, StateSyntax State, BoundReadModel Subject);
    }
}
