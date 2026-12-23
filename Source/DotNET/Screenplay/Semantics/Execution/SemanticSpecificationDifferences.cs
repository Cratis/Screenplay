// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Execution;

internal sealed class SemanticSpecificationDifferences(SemanticExecutionPlan plan)
{
    readonly SemanticSpecificationValues _values = new(plan.Model.Application);

    internal string? Fact(SemanticSpecificationEvent expected, SemanticFact? actual, int index)
    {
        var declaration = plan.Events[expected.EventContract];
        var label = $"Fact {index + 1} ({declaration.Name})";
        if (actual is null) return $"{label}: no matching occurrence.";
        if (actual.EventContract != expected.EventContract) return $"{label}: expected {declaration.Name}, actual {plan.Events[actual.EventContract].Name}.";

        var changes = ChangedProperties(declaration.Properties, expected.Values, actual.Values, exactly: true, omittedIsNull: true).ToList();
        if (DescribeTagDifference(expected, actual) is { } tags)
        {
            changes.Add(tags);
        }

        if (!SemanticSpecificationFactAssertions.SourceMatches(expected, actual))
        {
            changes.Add("event source does not match");
        }

        if (!SemanticSpecificationFactAssertions.RouteMatches(expected, actual, plan.FormatFixtureRoute(expected.Route)))
        {
            changes.Add("route does not match");
        }

        return changes.Count == 0 ? null : Describe(label, changes);
    }

    internal string Query(SemanticSpecificationQueryResult expected, SemanticQueryResult actual, int index)
    {
        List<string> mismatches = [];
        if (expected.Query != actual.Query) mismatches.Add("query name");
        if (!SemanticValueRules.AreEqual(expected.Key, actual.Key)) mismatches.Add("key");
        if (!SemanticQueryFilterRules.SameValues(expected.Filters, actual.Filters)) mismatches.Add("filters");
        return $"Query '{plan.Queries[expected.Query].Name}' (result {index + 1}) differs in {string.Join(", ", mismatches)} (actual query '{plan.Queries[actual.Query].Name}').";
    }

    internal string State(SemanticSpecificationReadModel expected, SemanticReadModelInstance? actual, string description, bool exactly)
    {
        var declaration = plan.ReadModels[expected.ReadModel];
        var label = $"{description} '{declaration.Name}' (key {_values.UntypedKey(expected.Key)})";
        return actual is null
            ? $"{label}: expected a matching row, actual <missing>."
            : Describe(label, ChangedProperties(declaration.Properties, expected.Values, actual.Values, exactly));
    }

    internal string AbsentState(SemanticSpecificationAbsentReadModel expected) =>
        $"Read model '{plan.ReadModels[expected.ReadModel].Name}' (key {_values.UntypedKey(expected.Key)}): expected absence, actual row present.";

    internal string ScalarResponse(SemanticScalarSpecificationResponse expected, SemanticExecutionResponse? actual, SemanticScalarCommandResponse? contract) =>
        $"Response: {_values.Change(expected.Value, (actual as SemanticScalarExecutionResponse)?.Value, contract?.Type)}.";

    internal string ResponseField(SemanticCommandResponseField field, SemanticValue expected, SemanticValue? actual) =>
        $"Response field '{field.Name}': {_values.Change(expected, actual, field.Type)}.";

    static string Describe(string label, IEnumerable<string> differences) => $"{label}: {string.Join("; ", differences)}.";

    static string? DescribeTagDifference(SemanticSpecificationEvent expected, SemanticFact actual)
    {
        if (expected.ExpectedTags is not { IsDefault: false } tags) return null;
        var actualTags = actual.Tags.IsDefault ? [] : actual.Tags;
        return tags.SequenceEqual(actualTags, StringComparer.Ordinal)
            ? null
            : $"tags: expected {JsonSerializer.Serialize(tags)}, actual {JsonSerializer.Serialize(actualTags)}";
    }

    static bool PropertyDiffers(SemanticValue? expected, SemanticValue? actual, bool exactly) => expected switch
    {
        null => exactly && actual is not null,
        _ => actual is null || !SemanticValueRules.AreEqual(expected, actual)
    };

    IEnumerable<string> ChangedProperties(
        ImmutableArray<SemanticProperty> declarations,
        ImmutableArray<SemanticPropertyValue> expected,
        ImmutableArray<SemanticPropertyValue> actual,
        bool exactly,
        bool omittedIsNull = false)
    {
        foreach (var property in declarations)
        {
            var expectedValue = expected.FirstOrDefault(value => value.TargetProperty == property.Id)?.Value;
            var actualValue = actual.FirstOrDefault(value => value.TargetProperty == property.Id)?.Value;
            if (omittedIsNull && expectedValue is null && SemanticSpecificationFactAssertions.IsOmittedOptional(property, actualValue)) continue;
            if (PropertyDiffers(expectedValue, actualValue, exactly))
            {
                yield return $"{property.Name}: {_values.Change(expectedValue, actualValue, property.Type)}";
            }
        }
    }
}
