// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    static void ValidateGraphCollectVersion(SemanticApplication application, SemanticVersion version)
    {
        ValidateFeatureVersion(
            UsesGraphCollects(application),
            version,
            SemanticVersion.V54,
            "An ESM v54 model must declare a graph query that collects nested rows.",
            "Graph queries that collect nested rows require ESM v54.");
        if (!UsesGraphCollects(application)) return;
        var types = application.Types.ToDictionary(type => type.Id);
        foreach (var query in application.GraphQueries.Where(query => !query.Collects.IsDefaultOrEmpty))
        {
            ValidateGraphCollects(query, types);
        }
    }

    static void ValidateGraphCollects(SemanticGraphQuery query, Dictionary<SemanticId, SemanticCompositeType> types)
    {
        if (query.Matches.Length != 1 || !IsCollectRootMatch(query.Matches[0]) || query.Matches[0].Start.Alias is not { } root)
        {
            throw new InvalidSemanticContract($"Graph query '{query.Name}' collects, so it must have exactly one match of its root node alone.");
        }

        foreach (var collect in query.Collects)
        {
            ValidateGraphCollect(query.Name, collect, root, types);
        }

        if (query.Collects.Select(collect => collect.Property).Distinct().Count() != query.Collects.Length ||
            query.Collects.Any(collect => query.Returns.Any(@return => @return.Property == collect.Property)))
        {
            throw new InvalidSemanticContract($"Graph query '{query.Name}' assigns a read-model property twice.");
        }
    }

    static bool IsCollectRootMatch(SemanticGraphMatch match) => !match.IsOptional && match.Hops.IsDefaultOrEmpty;

    static void ValidateGraphCollect(string query, SemanticGraphCollect collect, string root, Dictionary<SemanticId, SemanticCompositeType> types)
    {
        if (collect.From != root) throw new InvalidSemanticContract($"Graph query '{query}' collects from '{collect.From}', which is not its root '{root}'.");
        if (!types.TryGetValue(collect.Row, out var row)) throw new InvalidSemanticContract($"Graph query '{query}' collects rows of an unknown composite type.");
        if (collect.Members.Any(member => row.Properties.All(property => property.Id != member.Property)))
        {
            throw new InvalidSemanticContract($"Graph query '{query}' collects a row property that composite type '{row.Name}' does not declare.");
        }
    }

    static void ValidateGraphQueryVersion(SemanticApplication application, SemanticVersion version)
    {
        ValidateFeatureVersion(
            UsesGraphQueries(application),
            version,
            SemanticVersion.V40,
            "An ESM v40 model must declare a graph query.",
            "Graph queries require ESM v40.");
        if (!version.IsAtLeast(SemanticVersion.V40)) return;
        RejectGraphDuplicates(application.GraphQueries.Select(_ => _.Name), "graph query");
        var graphs = application.Graphs.ToDictionary(graph => graph.Name, StringComparer.Ordinal);
        var readModels = SlicesOf(application).SelectMany(slice => slice.ReadModels).ToDictionary(readModel => readModel.Id);
        foreach (var query in application.GraphQueries)
        {
            if (!graphs.ContainsKey(query.Graph)) throw new InvalidSemanticContract($"Graph query '{query.Name}' names unknown graph '{query.Graph}'.");
            if (!readModels.TryGetValue(query.ReadModel, out var readModel)) throw new InvalidSemanticContract($"Graph query '{query.Name}' returns unknown read model '{query.ReadModel}'.");
            ValidateGraphQuery(query, readModel);
        }
    }

    static void ValidateGraphQuery(SemanticGraphQuery query, SemanticReadModel readModel)
    {
        if (query.Matches.IsDefaultOrEmpty || query.Matches.All(match => match.IsOptional)) throw new InvalidSemanticContract($"Graph query '{query.Name}' has no required match.");
        foreach (var @return in query.Returns)
        {
            if (readModel.Properties.All(property => property.Id != @return.Property)) throw new InvalidSemanticContract($"Graph query '{query.Name}' returns a property read model '{readModel.Name}' does not have.");
        }

        foreach (var condition in query.Conditions)
        {
            ValidateGraphQueryCondition(query, condition);
        }
    }

    static void ValidateGraphQueryCondition(SemanticGraphQuery query, SemanticGraphCondition condition)
    {
        if ((condition.Argument is null) == (condition.Literal is null)) throw new InvalidSemanticContract($"Graph query '{query.Name}' condition on '{condition.Alias}.{condition.Property}' must compare with exactly one of an argument and a literal.");
        if (condition.Argument is not null && query.Arguments.All(argument => argument.Name != condition.Argument)) throw new InvalidSemanticContract($"Graph query '{query.Name}' uses undeclared argument '{condition.Argument}'.");
    }
}
