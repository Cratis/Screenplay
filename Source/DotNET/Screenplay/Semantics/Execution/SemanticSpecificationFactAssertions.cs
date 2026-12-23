// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

internal static class SemanticSpecificationFactAssertions
{
    internal static bool ContextMatches(SemanticSpecificationEvent expected, SemanticFact actual) =>
        TagsMatch(expected, actual) && SourceMatches(expected, actual);

    internal static bool SourceMatches(SemanticSpecificationEvent expected, SemanticFact actual) =>
        expected.EventSource is null ||
        (actual.Context?.EventSource.Type == expected.EventSource.Type &&
         SemanticValueRules.AreEqual(actual.Destination, expected.EventSource.Value));

    internal static bool RouteMatches(SemanticSpecificationEvent expected, SemanticFact actual, SemanticEventRoute? route) =>
        (route is null || route == actual.Route) && (!expected.Unrouted || actual.Route is null);

    internal static bool ValuesMatch(
        ImmutableArray<SemanticProperty> declarations,
        ImmutableArray<SemanticPropertyValue> expected,
        ImmutableArray<SemanticPropertyValue> actual) =>
        expected.All(value => actual.Any(candidate => candidate.TargetProperty == value.TargetProperty)) &&
        actual.All(value =>
            expected.SingleOrDefault(candidate => candidate.TargetProperty == value.TargetProperty) is { } candidate
                ? SemanticValueRules.AreEqual(candidate.Value, value.Value)
                : declarations.Any(property => property.Id == value.TargetProperty && IsOmittedOptional(property, value.Value)));

    // An event value cannot be asserted as null, so leaving an optional property out also states that it has no value.
    internal static bool IsOmittedOptional(SemanticProperty property, SemanticValue? actual) =>
        property.Type.IsOptional && actual is SemanticNullValue;

    static bool TagsMatch(SemanticSpecificationEvent expected, SemanticFact actual)
    {
        if (expected.ExpectedTags is not { IsDefault: false } tags) return true;
        return tags.SequenceEqual(actual.Tags.IsDefault ? [] : actual.Tags, StringComparer.Ordinal);
    }
}
