// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.Mcp;

internal static partial class McpSpecificationExecution
{
    static McpSpecificationResult Evaluate(McpSpecificationRun context, (SemanticId Id, string Address) assignment)
    {
        if (context.Admitted.Plan is not { } plan)
        {
            return new(assignment.Address, assignment.Id.ToString(), "unsupported", null)
            {
                Capability = "Specification",
                Reason = string.Join("; ", context.Admitted.Issues.Select(issue => issue.Details))
            };
        }

        var values = new SemanticSpecificationValues(plan.Model.Application);
        var run = SemanticSpecificationRunner.EnrichFailures(
            context.Compilation,
            context.Runner.RunCore(plan, assignment.Id, new(plan)),
            includeFixtureValues: context.Verbose && !values.HasProtectedConcepts);
        var unsupported = run.Execution as SemanticUnsupported;
        var outcome = unsupported is not null ? "unsupported" : Outcome(run.Passed, false);
        var failures = context.Verbose && !run.Passed && run.Execution is SemanticAccepted accepted
            ? run.Failures.Concat(Comparison(plan, plan.Specifications[run.Specification], accepted, values))
            : run.Failures;
        return new(assignment.Address, assignment.Id.ToString(), outcome, run.Execution.Kind.ToString())
        {
            Failures = [.. NumberRepeatedLines(failures)],
            Capability = unsupported?.Capability.ToString(),
            Reason = unsupported?.Details,
            Members = run.Execution.Members.IsEmpty ? null : [.. run.Execution.Members]
        };
    }

    static IEnumerable<string> NumberRepeatedLines(IEnumerable<string> failures)
    {
        var lines = failures.ToArray();
        var totals = lines.CountBy(line => line, StringComparer.Ordinal).ToDictionary();
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            var total = totals[line];
            if (total == 1)
            {
                yield return line;
                continue;
            }

            // Matching display text can refer to different rows once their keys are withheld.
            var number = seen.GetValueOrDefault(line) + 1;
            seen[line] = number;
            yield return $"{line} ({number} of {total})";
        }
    }

    static IEnumerable<string> Comparison(SemanticExecutionPlan plan, SemanticSpecification expected, SemanticAccepted accepted, SemanticSpecificationValues values)
    {
        var response = expected.When is { } when ? plan.Commands[when.Command].Response : null;
        yield return $"Expected facts: {Items(expected.ThenEvents.Select(fact => Fact(fact.EventContract, fact.Values)))}";
        yield return $"Actual facts: {Items(accepted.Facts.Select(fact => Fact(fact.EventContract, fact.Values)))}";
        if (expected.ThenEvents.Any(fact => fact.ExpectedTags is { IsDefault: false }) || accepted.Facts.Any(fact => !fact.Tags.IsDefaultOrEmpty))
        {
            yield return $"Expected fact tags (null = unchecked): {JsonSerializer.Serialize(expected.ThenEvents.Select(fact => fact.ExpectedTags is { IsDefault: false } tags ? tags : (ImmutableArray<string>?)null))}";
            yield return $"Actual fact tags: {JsonSerializer.Serialize(accepted.Facts.Select(fact => fact.Tags.IsDefault ? [] : fact.Tags))}";
        }

        yield return $"Expected read models: {Items(expected.ThenReadModels.Select(state => State(state.ReadModel, state.Key, state.Values)).Concat(expected.ThenAbsentReadModels.Select(state => $"{plan.ReadModels[state.ReadModel].Name} key {values.UntypedKey(state.Key)} (absent)")))}";
        yield return $"Actual read models: {Items(accepted.World.ReadModels.Select(state => State(state.ReadModel, state.Key, state.Values)))}";
        yield return $"Expected response: {DescribeResponse(expected.ThenReturns, response, values)}";
        yield return $"Actual response: {DescribeResponse(accepted.Response, response, values)}";
        yield return $"Expected query results: {Items(expected.ThenQueries.Select(query => Query(query.Query, query.Key, query.Results.Select(state => State(state.ReadModel, state.Key, state.Values)))))}";
        yield return $"Actual query results: {Items(accepted.Queries.Select(query => Query(query.Query, query.Key, query.Results.Select(state => State(state.ReadModel, state.Key, state.Values)))))}";

        string Fact(SemanticId contract, ImmutableArray<SemanticPropertyValue> properties)
        {
            var declaration = plan.Events[contract];
            return $"{declaration.Name} ({values.Properties(declaration.Properties, properties)})";
        }

        string State(SemanticId model, SemanticValue key, ImmutableArray<SemanticPropertyValue> properties)
        {
            var declaration = plan.ReadModels[model];
            return $"{declaration.Name} key {values.UntypedKey(key)} ({values.Properties(declaration.Properties, properties)})";
        }

        string Query(SemanticId id, SemanticValue key, IEnumerable<string> rows)
        {
            var query = plan.Queries[id];
            var argument = query.Argument is { } parameter ? $" key {values.Value(key, parameter.Type)}" : string.Empty;
            return $"{query.Name}{argument} [{Items(rows)}]";
        }
    }

    static string DescribeResponse(object? response, SemanticCommandResponse? contract, SemanticSpecificationValues values)
    {
        var scalarType = (contract as SemanticScalarCommandResponse)?.Type;
        return response switch
        {
            SemanticScalarSpecificationResponse scalar => values.Value(scalar.Value, scalarType),
            SemanticScalarExecutionResponse scalar => values.Value(scalar.Value, scalarType),
            SemanticRecordSpecificationResponse record => Items(record.Fields.Select(field => DescribeField(field.Name, field.Value, contract, values))),
            SemanticRecordExecutionResponse record => Items(record.Fields.Select(field => DescribeField(field.Name, field.Value, contract, values))),
            _ => "none"
        };
    }

    static string DescribeField(string name, SemanticValue value, SemanticCommandResponse? contract, SemanticSpecificationValues values) =>
        $"{name} = {values.Value(value, (contract as SemanticRecordCommandResponse)?.Fields.FirstOrDefault(field => field.Name == name)?.Type)}";

    static string Items(IEnumerable<string> items) => string.Join("; ", items.DefaultIfEmpty("none"));
}
