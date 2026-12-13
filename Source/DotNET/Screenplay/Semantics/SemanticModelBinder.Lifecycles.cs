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
        (ImmutableArray<SemanticStateMachine> StateMachines, ImmutableArray<SemanticWorkflow> Workflows) BindLifecycles(ImmutableArray<SemanticModule> modules)
        {
            if (!syntax.StateMachines.Any() && !syntax.Workflows.Any()) return ([], []);
            var commands = modules.SelectMany(module => module.Features).SelectMany(AllBoundSlices).SelectMany(slice => slice.Commands)
                .GroupBy(command => command.Name, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            var machines = syntax.StateMachines.Select(machine => BindStateMachine(machine, commands)).OfType<SemanticStateMachine>().ToImmutableArray();
            var workflows = syntax.Workflows.Select(workflow => BindWorkflow(workflow, commands)).OfType<SemanticWorkflow>().ToImmutableArray();
            return (machines, workflows);
        }

        SemanticId? EventId(string name, SourceLocation location)
        {
            if (_events.TryGetValue(ShortName(name), out var @event)) return @event.Contract.Id;
            Error(DiagnosticCodes.InvalidSemanticBinding, $"Event '{name}' is not declared.", location);
            return null;
        }

        SemanticId? CommandId(Dictionary<string, SemanticCommand> commands, string name, SourceLocation location)
        {
            if (commands.TryGetValue(ShortName(name), out var command)) return command.Id;
            Error(DiagnosticCodes.InvalidSemanticBinding, $"Command '{name}' is not declared.", location);
            return null;
        }

        BoundReadModel? SubjectOf(string name, SourceLocation location)
        {
            if (_readModels.TryGetValue(name, out var model)) return model;
            Error(DiagnosticCodes.InvalidSemanticBinding, $"Read model '{name}' is not declared.", location);
            return null;
        }
    }
}
