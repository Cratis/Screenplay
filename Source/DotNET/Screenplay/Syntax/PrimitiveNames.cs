// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Resolves which primitive names an application has available. <c>Time</c> became a primitive after applications
/// could already declare it, so an application's own <c>Time</c> keeps the name.
/// </summary>
static class PrimitiveNames
{
    internal const string Time = "Time";

    // The names no declaration can take over.
    internal static readonly ImmutableArray<string> Reserved = [.. ConceptSyntax.PrimitiveTypes.Where(name => name != Time)];

    // A concept, type, enum or ordinary contract import named 'Time'. An import claims no shape, so it stays
    // unresolved rather than becoming the primitive; a public event import names an event, not a type.
    internal static bool Claims(ApplicationSyntax application) =>
        application.Concepts.Any(concept => concept.Name == Time) ||
        (application.Types ?? []).Any(type => type.Name == Time) ||
        application.Imports.Any(import => import.Origin is null && import.Name == Time);

    internal static bool Claims(IEnumerable<SyntaxNode> nodes) => nodes.Any(node =>
        node switch
    {
        ConceptSyntax concept => string.Equals(concept.Name, Time, StringComparison.Ordinal),
        TypeSyntax type => string.Equals(type.Name, Time, StringComparison.Ordinal),
        ImportSyntax { Origin: null } import => string.Equals(import.Name, Time, StringComparison.Ordinal),
        _ => false
    });

    internal static IEnumerable<string> In(ApplicationSyntax application) =>
        Claims(application) ? Reserved : ConceptSyntax.PrimitiveTypes;
}
