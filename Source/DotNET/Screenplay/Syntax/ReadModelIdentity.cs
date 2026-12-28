// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

internal static class ReadModelIdentity
{
    internal static string[] IdentifierNames(SliceSyntax owner, ReadModelSyntax readModel)
    {
        var explicitKeys = readModel.Properties.Where(property => property.IsKey).Select(property => property.Name).ToArray();
        if (explicitKeys.Length > 0) return explicitKeys;

        var queries = QueriesOf(owner, readModel);
        var identifiers = queries.Where(query => query.By is not null && !query.ReturnType.IsCollection)
            .Select(query => query.By!.Name).Distinct(StringComparer.Ordinal).ToArray();
        if (identifiers.Length > 0) return identifiers;
        return queries.Any(IsAdmittedListQuery) ? ConventionalIdentifiers(readModel, queries) : [];
    }

    /// <summary>
    /// Finds an identifier inferred only because lists are looked up by the other '*Id' properties, when the read model's name does not support the choice.
    /// </summary>
    /// <param name="owner">The slice declaring the read model.</param>
    /// <param name="readModel">The read model to inspect.</param>
    /// <returns>The chosen property and the names left out, or null when the identifier is not in doubt.</returns>
    internal static (PropertySyntax Chosen, string[] LeftOut)? DoubtfulIdentifier(SliceSyntax owner, ReadModelSyntax readModel)
    {
        if (IdentifierNames(owner, readModel) is not [var chosen] || readModel.Properties.Any(property => property.IsKey)) return null;
        var queries = QueriesOf(owner, readModel);
        if (queries.Any(query => query.By is not null && !query.ReturnType.IsCollection)) return null;
        var leftOut = ConventionalNames(readModel).Where(name => name != chosen).ToArray();
        if (leftOut.Length == 0 || (IsNamedAfter(readModel, chosen) && !leftOut.Any(name => IsNamedAfter(readModel, name)))) return null;
        return (readModel.Properties.First(property => property.Name == chosen), leftOut);
    }

    static bool IsNamedAfter(ReadModelSyntax readModel, string identifier) =>
        readModel.Name.Contains(identifier[..^2], StringComparison.OrdinalIgnoreCase);

    static QuerySyntax[] QueriesOf(SliceSyntax owner, ReadModelSyntax readModel) =>
        owner.Queries.Where(query => query.ReturnType.Name.Split('.')[^1] == readModel.Name).ToArray();

    static string[] ConventionalNames(ReadModelSyntax readModel) => readModel.Properties.Select(property => property.Name)
        .Where(name => name.EndsWith("Id", StringComparison.Ordinal)).Distinct(StringComparer.Ordinal).ToArray();

    static bool IsAdmittedListQuery(QuerySyntax query) => query.ReturnType.IsCollection && query.By?.Source is null &&
        query.Filters.All(filter => filter.Source is null) && query.Scope is null;

    static string[] ConventionalIdentifiers(ReadModelSyntax readModel, IEnumerable<QuerySyntax> queries)
    {
        var collectionKeys = queries.Where(query => query.By is not null && query.ReturnType.IsCollection)
            .Select(query => query.By!.Name).Distinct(StringComparer.Ordinal);
        var conventional = ConventionalNames(readModel);
        var outsideCollectionKeys = conventional.Except(collectionKeys, StringComparer.Ordinal).ToArray();
        return outsideCollectionKeys.Length == 1 ? outsideCollectionKeys : conventional;
    }
}
