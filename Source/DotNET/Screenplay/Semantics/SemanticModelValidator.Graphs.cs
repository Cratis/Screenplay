// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    // ESM v38 constructs: property graphs, the projections that build them and the specifications that assert them.
    internal static bool UsesGraphs(SemanticApplication application) =>
        !application.Graphs.IsDefaultOrEmpty || !application.GraphProjections.IsDefaultOrEmpty || !application.GraphSpecifications.IsDefaultOrEmpty;

    // ESM v40 constructs: queries that read a graph.
    internal static bool UsesGraphQueries(SemanticApplication application) =>
        !application.GraphQueries.IsDefaultOrEmpty || application.GraphSpecifications.Any(specification => !specification.ThenQueries.IsDefaultOrEmpty || specification.Clock is not null);

    // ESM v41 constructs: graph projection handlers that run once per item of an event collection.
    internal static bool UsesGraphForEach(SemanticApplication application) =>
        application.GraphProjections.Any(projection => projection.Nodes.Concat(projection.Edges).Any(element => element.Handlers.Any(handler => handler.ForEach is not null)));

    // ESM v54 constructs: graph queries that collect nested rows along an edge from their root.
    internal static bool UsesGraphCollects(SemanticApplication application) =>
        application.GraphQueries.Any(query => !query.Collects.IsDefaultOrEmpty);

    internal static bool UsesGraphProjectionDeclaringSlices(SemanticApplication application) =>
        application.GraphProjections.Any(projection => projection.DeclaringSlice is not null);

    static void ValidateGraphProjectionDeclaringSlices(SemanticApplication application, SemanticVersion version)
    {
        ValidateFeatureVersion(
            UsesGraphProjectionDeclaringSlices(application),
            version,
            SemanticVersion.V60,
            "An ESM v60 model must declare a graph projection declaring slice.",
            "Graph projection declaring slices require ESM v60.");
        var slices = application.Modules.SelectMany(module => module.Features).SelectMany(AllSlices).Select(slice => slice.Id).ToHashSet();
        foreach (var projection in application.GraphProjections)
        {
            if (projection.DeclaringSlice is { } declaringSlice && !slices.Contains(declaringSlice))
            {
                throw new InvalidSemanticContract($"Graph projection '{projection.Name}' declaring slice '{declaringSlice}' does not identify a slice.");
            }
        }
    }

    static void ValidateGraphForEachVersion(SemanticApplication application, SemanticVersion version)
    {
        ValidateFeatureVersion(
            UsesGraphForEach(application),
            version,
            SemanticVersion.V41,
            "An ESM v41 model must declare a graph handler that iterates an event collection.",
            "Graph handlers that iterate an event collection require ESM v41.");
    }

    static void ValidateGraphVersions(SemanticApplication application, SemanticVersion version, ValidationContext context)
    {
        ValidateGraphVersion(application, version, context);
        ValidateGraphQueryVersion(application, version);
        ValidateGraphForEachVersion(application, version);
        ValidateGraphCollectVersion(application, version);
        ValidateGraphProjectionDeclaringSlices(application, version);
    }

    static void ValidateGraphVersion(SemanticApplication application, SemanticVersion version, ValidationContext context)
    {
        ValidateFeatureVersion(
            UsesGraphs(application),
            version,
            SemanticVersion.V38,
            "An ESM v38 model must declare a graph.",
            "Graphs, graph projections and graph specifications require ESM v38.");
        if (!version.IsAtLeast(SemanticVersion.V38)) return;
        ValidateGraphGraph(application, context);
    }

    static void ValidateGraphGraph(SemanticApplication application, ValidationContext context)
    {
        RejectGraphDuplicates(application.Graphs.Select(_ => _.Name), "graph");
        RejectGraphDuplicates(application.GraphProjections.Select(_ => _.Name), "graph projection");
        var graphs = application.Graphs.ToDictionary(graph => graph.Name, StringComparer.Ordinal);
        foreach (var graph in application.Graphs) ValidateGraph(graph);
        foreach (var projection in application.GraphProjections) context.ValidateGraphProjection(projection, graphs);
        foreach (var specification in application.GraphSpecifications)
        {
            ValidateGraphSpecification(specification, graphs);
        }
    }

    static void ValidateGraphSpecification(SemanticGraphSpecification specification, Dictionary<string, SemanticGraph> graphs)
    {
        foreach (var step in specification.GivenGraphs.Concat(specification.ThenGraphs))
        {
            if (!graphs.TryGetValue(step.Graph, out var graph)) throw new InvalidSemanticContract($"Graph specification '{specification.Name}' names unknown graph '{step.Graph}'.");
            foreach (var element in step.Elements) ValidateGraphStepElement(specification, graph, element);
        }
    }

    static void ValidateGraph(SemanticGraph graph)
    {
        if (graph.Nodes.IsDefaultOrEmpty) throw new InvalidSemanticContract($"Graph '{graph.Name}' must declare at least one node.");
        RejectGraphDuplicates(graph.Nodes.Select(_ => _.Label), $"node of graph '{graph.Name}'");
        RejectGraphDuplicates(graph.Edges.Select(_ => _.Type), $"edge of graph '{graph.Name}'");
        foreach (var node in graph.Nodes)
        {
            ValidateGraphNode(graph.Name, node);
        }

        foreach (var edge in graph.Edges)
        {
            ValidateGraphEdge(graph, edge);
        }
    }

    static void ValidateGraphNode(string graph, SemanticGraphNode node)
    {
        RejectGraphDuplicates(node.Properties.Select(_ => _.Name), $"property of node '{node.Label}'");
        if (node.Properties.Count(property => property.IsKey) != 1) throw new InvalidSemanticContract($"Node '{node.Label}' of graph '{graph}' must have exactly one key property.");
        foreach (var key in node.Properties.Where(property => property.IsKey))
        {
            if (key.Type.IsCollection || key.Type.IsOptional) throw new InvalidSemanticContract($"The key of node '{node.Label}' must be a required single value.");
        }

        RejectNonPrimitive(node.Properties, node.Label);
    }

    static void ValidateGraphEdge(SemanticGraph graph, SemanticGraphEdge edge)
    {
        RejectGraphDuplicates(edge.Properties.Select(_ => _.Name), $"property of edge '{edge.Type}'");
        if (edge.Properties.Any(property => property.IsKey)) throw new InvalidSemanticContract($"Edge '{edge.Type}' cannot have a key property.");
        if (graph.Nodes.All(node => node.Label != edge.Source) || graph.Nodes.All(node => node.Label != edge.Target)) throw new InvalidSemanticContract($"Edge '{edge.Type}' of graph '{graph.Name}' joins a label the graph does not declare.");
        if (edge.IdentifiedBy is not null && edge.Properties.All(property => property.Name != edge.IdentifiedBy)) throw new InvalidSemanticContract($"Edge '{edge.Type}' is identified by a property it does not declare.");
        RejectNonPrimitive(edge.Properties, edge.Type);
    }

    static void RejectNonPrimitive(ImmutableArray<SemanticGraphProperty> properties, string owner)
    {
        if (properties.Any(property => property.Type.Kind == SemanticTypeReferenceKind.CompositeType)) throw new InvalidSemanticContract($"A property of '{owner}' is a composite type; a graph property holds a primitive, a concept or an array of those.");
    }

    static void ValidateGraphStepElement(SemanticGraphSpecification specification, SemanticGraph graph, SemanticGraphElementStep element)
    {
        if (element.IsNode) ValidateGraphNodeStep(specification, graph, element);
        else ValidateGraphEdgeStep(specification, graph, element);

        if (element.Absent && !element.Values.IsDefaultOrEmpty) throw new InvalidSemanticContract("An absence step has no property values.");
    }

    static void ValidateGraphNodeStep(SemanticGraphSpecification specification, SemanticGraph graph, SemanticGraphElementStep element)
    {
        var node = graph.Nodes.FirstOrDefault(candidate => candidate.Label == element.Name) ?? throw new InvalidSemanticContract($"Graph specification '{specification.Name}' names undeclared node '{element.Name}'.");
        if (element.Target is not null || element.Identity is not null) throw new InvalidSemanticContract("A node step has no target or identity.");
        RejectUnknownStepValues(specification, element, node.Properties);
    }

    static void ValidateGraphEdgeStep(SemanticGraphSpecification specification, SemanticGraph graph, SemanticGraphElementStep element)
    {
        var edge = graph.Edges.FirstOrDefault(candidate => candidate.Type == element.Name) ?? throw new InvalidSemanticContract($"Graph specification '{specification.Name}' names undeclared edge '{element.Name}'.");
        if (element.Target is null) throw new InvalidSemanticContract("An edge step has a target.");
        if ((element.Identity is null) != (edge.IdentifiedBy is null)) throw new InvalidSemanticContract("An edge step supplies an identity exactly when the edge is identified by a property.");
        RejectUnknownStepValues(specification, element, edge.Properties);
    }

    static void RejectUnknownStepValues(SemanticGraphSpecification specification, SemanticGraphElementStep element, ImmutableArray<SemanticGraphProperty> properties)
    {
        foreach (var value in element.Values)
        {
            if (properties.All(property => property.Name != value.Property)) throw new InvalidSemanticContract($"Graph specification '{specification.Name}' states undeclared property '{value.Property}'.");
        }
    }

    static void RejectGraphDuplicates(IEnumerable<string> names, string what)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            if (!seen.Add(name)) throw new InvalidSemanticContract($"Duplicate {what} '{name}'.");
        }
    }
}
