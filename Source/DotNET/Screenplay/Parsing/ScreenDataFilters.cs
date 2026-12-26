// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static class ScreenDataFilters
{
    internal static void Validate(IEnumerable<ScopedScreen> screens, ConsistencyDeclarations declarations, IEnumerable<ConceptSyntax> concepts, ParserContext context)
    {
        var types = concepts.ToLookup(concept => concept.Name, StringComparer.Ordinal);
        foreach (var (screen, scope, _) in screens)
        {
            var directives = ScreenplayValidator.AllDirectives(screen.Directives.Concat(screen.Contributions.SelectMany(contribution => contribution.Directives))).ToArray();
            foreach (var source in directives.OfType<ScreenDataSyntax>().Where(source => source.Filters.Any()))
            {
                var query = declarations.Resolve(source.Query, scope, slice => slice.Queries, query => query.Name);
                if (query is null) continue;
                var searchArguments = directives.OfType<ScreenTableSyntax>()
                    .Where(table => table.Search is { } search && declarations.Resolve(search.Query, scope, slice => slice.Queries, candidate => candidate.Name) == query)
                    .Select(table => table.Search!.Parameter).ToHashSet(StringComparer.Ordinal);
                var binding = new QueryArguments(screen.Name, query.Value.Node, searchArguments, declarations.IsPrimitive(PrimitiveNames.Time));
                foreach (var filter in source.Filters) ValidateArgument(binding, filter, types, context);
            }
        }
    }

    static void ValidateArgument(QueryArguments binding, ScreenDataFilterSyntax filter, ILookup<string, ConceptSyntax> types, ParserContext context)
    {
        var (screen, query, assigned, _) = binding;
        var argument = filter.Argument;
        var parameter = query.Filters.FirstOrDefault(parameter => parameter.Name == argument);
        if (CallerFilterRefusal(query, argument, parameter) is { } reason)
        {
            context.Error(DiagnosticCodes.ScreenDataFilterUnknown, $"Query '{query.Name}' has no caller-supplied filter '{argument}'{reason}", filter.Location);
            return;
        }

        var type = parameter!.Type;
        var concept = types[type.Name].FirstOrDefault();
        var claimedTime = concept is null && type.Name == PrimitiveNames.Time && !binding.TimeIsPrimitive;
        if (claimedTime || !Fits(filter.Value, type, concept))
        {
            context.Error(DiagnosticCodes.ScreenDataFilterValueMismatch, $"Filter '{argument}' of query '{query.Name}' needs a {type.Name} literal", filter.Location);
        }
        else if (!assigned.Add(argument))
        {
            context.Error(DiagnosticCodes.ScreenDataFilterRepeated, $"Filter '{argument}' of query '{query.Name}' is set more than once on screen '{screen}'", filter.Location);
        }
    }

    static string? CallerFilterRefusal(QuerySyntax query, string argument, QueryParameterSyntax? parameter)
    {
        if (query.By?.Name == argument || query.ByParts.Any(key => key.Name == argument)) return $"; '{argument}' is its by key";
        if (parameter is null) return string.Empty;
        return parameter.Source is null ? null : $"; '{argument}' is supplied by its from clause";
    }

    static bool Fits(ExpressionSyntax expression, TypeRefSyntax type, ConceptSyntax? concept)
    {
        if (type.IsCollection || expression is not LiteralExpressionSyntax { Value: { } value }) return false;
        if (concept is { IsEnum: true }) return value is string member && concept.Values.Contains(member, StringComparer.Ordinal);
        return FitsPrimitive(value, concept?.Type ?? type.Name);
    }

    static bool FitsPrimitive(object value, string primitive) => primitive switch
    {
        "Uuid" => FitsText(value, SemanticPrimitiveType.Uuid),
        "Date" => FitsText(value, SemanticPrimitiveType.Date),
        "DateTime" => FitsText(value, SemanticPrimitiveType.DateTime),
        "Time" => value is string time && SemanticTimeOfDay.TryCanonical(time, out _),
        "Int" or "Decimal" => ScreenFilterLiteral.Number(value) is { } number && (primitive != "Int" || decimal.Truncate(number) == number),
        _ => ConceptSyntax.PrimitiveTypes.Contains(primitive) && LiteralKinds.Fits(value, primitive)
    };

    static bool FitsText(object value, SemanticPrimitiveType primitive) => value is string text && SemanticValueRules.ValidateText(text, primitive);

    sealed record QueryArguments(string Screen, QuerySyntax Query, HashSet<string> Assigned, bool TimeIsPrimitive);
}
