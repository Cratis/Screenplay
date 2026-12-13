// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution;

internal sealed partial class SemanticCommandExecution
{
    readonly Dictionary<string, SemanticEventRoute> _decisionReadRoutes = new(StringComparer.Ordinal);

    SemanticExecutionResult? ReadRequired()
    {
        foreach (var read in command.Reads)
        {
            if (plan.IsUnadmittedReadModel(read.ReadModel))
            {
                return new SemanticUnsupported(world, SemanticExecutionCapability.Projection, $"Read model '{plan.ReadModels[read.ReadModel].Name}' is not admitted by scoped execution-plan compilation.");
            }

            var key = _commandValues[read.Key];
            if (RefusedReadKeys.IsRefused(key)) return MissingRead(read);

            IReadOnlyList<SemanticReadModelInstance> instances = world.ReadModels;
            if (read.Stream is { } declaration)
            {
                if (ResolveRoute(declaration, out var route) is { } routeRefusal) return routeRefusal;
                _decisionReadRoutes.Add(read.Name, route!);
                var fold = SemanticStreamDecisionProjection.Fold(plan, world.Facts, read.ReadModel, route!, cancellationToken);
                if (fold.Failure is { } failure) return new SemanticUnsupported(world, SemanticExecutionCapability.Projection, failure.Details);
                instances = fold.Rows;
            }
            var instance = instances.FirstOrDefault(instance => instance.ReadModel == read.ReadModel && SemanticValueRules.AreEqual(instance.Key, key));
            if (instance is null) return MissingRead(read);

            _reads.Add(read.Name, instance.Values.ToDictionary(value => value.TargetProperty, value => value.Value));
        }

        return null;
    }

    SemanticRejected MissingRead(SemanticDecisionRead read)
    {
        var message = read.Message ?? $"{plan.ReadModels[read.ReadModel].Name} does not exist.";
        return SemanticEvaluator.RejectWithMessage(world, SemanticRejectionCategory.Validation, null, message) with
        {
            ValidationFailures = [new(message, SemanticValidationSeverity.Error)]
        };
    }
}
