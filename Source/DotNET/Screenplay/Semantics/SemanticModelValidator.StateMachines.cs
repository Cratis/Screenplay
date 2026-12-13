// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    private sealed partial class ValidationContext
    {
        void ValidateStateMachine(SemanticApplication application, SemanticStateMachine machine)
        {
            var where = $"state machine '{machine.Name}'";
            if (!_readModels.TryGetValue(machine.ReadModel, out var readModel)) throw new InvalidSemanticContract($"The {where} follows an unknown read model.");
            RejectDuplicateNames(machine.States.Select(_ => _.Name), $"state of {where}");
            if (machine.States.Count(state => state.IsInitial) != 1) throw new InvalidSemanticContract($"The {where} must have exactly one initial state.");
            var states = machine.States.ToDictionary(state => state.Name, StringComparer.Ordinal);
            var properties = Properties(readModel.Properties);
            foreach (var state in machine.States)
            {
                if (state.IsFinal && machine.Transitions.Any(transition => transition.From == state.Name)) throw new InvalidSemanticContract($"The final state '{state.Name}' of {where} has transitions out.");
                ValidateStateEntries(application, state, where, properties);
            }

            foreach (var specification in machine.Specifications) ValidateLifecycleSpecification(specification, where, null, states.Keys);
            foreach (var transition in machine.Transitions) ValidateStateTransition(transition, where, states, properties);
        }

        void ValidateStateEntries(SemanticApplication application, SemanticState state, string where, Dictionary<SemanticId, SemanticProperty> properties)
        {
            foreach (var entry in state.Entering)
            {
                ValidateStateEntry(application, entry, new(state.Name, where), properties);
            }
        }

        void ValidateStateEntry(SemanticApplication application, SemanticStateEntry entry, StateEntryLocation location, Dictionary<SemanticId, SemanticProperty> properties)
        {
            switch (entry.Kind)
            {
                case SemanticStateEntryKind.InvokeAbility:
                    ValidateLifecycleAbilityCall($"state '{location.State}' of {location.Machine}", entry.System, entry.Ability, entry.Inputs, properties, null);
                    break;
                case SemanticStateEntryKind.RunBody when !_semanticVersion.IsAtLeast(SemanticVersion.V51):
                    throw new InvalidSemanticContract($"An entering body requires ESM v51 or later ({location.Machine}).");
                case SemanticStateEntryKind.SendCommand when !_commands.ContainsKey(entry.Command):
                    throw new InvalidSemanticContract($"State '{location.State}' of {location.Machine} sends an unknown command.");
                case SemanticStateEntryKind.StartWorkflow when !application.Workflows.Any(workflow => workflow.Name == entry.Workflow):
                    throw new InvalidSemanticContract($"State '{location.State}' of {location.Machine} starts an unknown workflow.");
            }
        }

        void ValidateStateTransition(SemanticStateTransition transition, string where, Dictionary<string, SemanticState> states, Dictionary<SemanticId, SemanticProperty> properties)
        {
            if (!states.ContainsKey(transition.From) || !states.ContainsKey(transition.To)) throw new InvalidSemanticContract($"A transition of {where} names an unknown state.");
            if (!_events.ContainsKey(transition.Event)) throw new InvalidSemanticContract($"A transition of {where} is on an unknown event.");
            if (transition.Guard is not null) ValidateCondition(transition.Guard, properties);
        }

        private readonly record struct StateEntryLocation(string State, string Machine);
    }
}
