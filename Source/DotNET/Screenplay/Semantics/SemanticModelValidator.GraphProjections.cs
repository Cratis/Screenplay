// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    static void ValidateGraphProjection(SemanticGraphProjection projection, Dictionary<string, SemanticGraph> graphs, HashSet<SemanticId> events)
    {
        if (!graphs.TryGetValue(projection.Graph, out var graph)) throw new InvalidSemanticContract($"Graph projection '{projection.Name}' builds unknown graph '{projection.Graph}'.");
        RejectGraphDuplicates(projection.Nodes.Select(_ => _.Name), $"node block of graph projection '{projection.Name}'");
        RejectGraphDuplicates(projection.Edges.Select(_ => _.Name), $"edge block of graph projection '{projection.Name}'");
        foreach (var node in projection.Nodes)
        {
            ValidateGraphNodeProjection(projection.Name, graph, node, events);
        }

        foreach (var edge in projection.Edges)
        {
            ValidateGraphEdgeProjection(projection.Name, graph, edge, events);
        }
    }

    static void ValidateGraphNodeProjection(string projection, SemanticGraph graph, SemanticGraphElementHandlers node, HashSet<SemanticId> events)
    {
        var declared = graph.Nodes.FirstOrDefault(candidate => candidate.Label == node.Name) ?? throw new InvalidSemanticContract($"Graph projection '{projection}' builds undeclared node '{node.Name}'.");
        foreach (var handler in node.Handlers)
        {
            ValidateGraphHandlerEvent(projection, handler, events);
            if (!HasOnlyGraphNodeKey(handler)) throw new InvalidSemanticContract($"A handler of node '{node.Name}' is identified by exactly a key.");
            if (handler.Removes && !handler.Mappings.IsDefaultOrEmpty) throw new InvalidSemanticContract($"A removal of node '{node.Name}' has no mappings.");
            ValidateGraphMappings(handler, declared.Properties, node.Name);
        }
    }

    static void ValidateGraphEdgeProjection(string projection, SemanticGraph graph, SemanticGraphElementHandlers edge, HashSet<SemanticId> events)
    {
        var declared = graph.Edges.FirstOrDefault(candidate => candidate.Type == edge.Name) ?? throw new InvalidSemanticContract($"Graph projection '{projection}' builds undeclared edge '{edge.Name}'.");
        foreach (var handler in edge.Handlers)
        {
            ValidateGraphHandlerEvent(projection, handler, events);
            ValidateGraphEdgeHandler(edge.Name, declared, handler);
            ValidateGraphMappings(handler, declared.Properties, edge.Name);
        }
    }

    static void ValidateGraphHandlerEvent(string projection, SemanticGraphHandler handler, HashSet<SemanticId> events)
    {
        if (!events.Contains(handler.Event)) throw new InvalidSemanticContract($"Graph projection '{projection}' observes an unknown event.");
    }

    static bool HasOnlyGraphNodeKey(SemanticGraphHandler handler) => handler.Key is not null && handler.Source is null && handler.Target is null && handler.Identity is null;

    static bool HasGraphEdgeEndpoints(SemanticGraphHandler handler) => handler.Key is null && handler.Source is not null && handler.Target is not null;

    static void ValidateGraphEdgeHandler(string edge, SemanticGraphEdge declared, SemanticGraphHandler handler)
    {
        if (!HasGraphEdgeEndpoints(handler)) throw new InvalidSemanticContract($"A handler of edge '{edge}' is identified by a source and a target.");
        if ((handler.Identity is null) != (declared.IdentifiedBy is null)) throw new InvalidSemanticContract($"A handler of edge '{edge}' must supply an identity exactly when the edge is identified by a property.");
        if (handler.Detach) throw new InvalidSemanticContract($"A removal of edge '{edge}' cannot detach.");
        if (handler.Removes && !handler.Mappings.IsDefaultOrEmpty) throw new InvalidSemanticContract($"A removal of edge '{edge}' has no mappings.");
    }

    static void ValidateGraphMappings(SemanticGraphHandler handler, ImmutableArray<SemanticGraphProperty> properties, string owner)
    {
        if (UsesGraphIdentityTemplate(handler)) throw new InvalidSemanticContract("A graph handler cannot use a template for an identity.");
        if (handler.Detach && !handler.Removes) throw new InvalidSemanticContract($"Only a removal of '{owner}' can detach.");
        foreach (var mapping in handler.Mappings)
        {
            ValidateGraphMapping(mapping, properties, owner);
        }
    }

    static bool UsesGraphIdentityTemplate(SemanticGraphHandler handler) =>
        handler.Key is SemanticProjectionTemplate || handler.Source is SemanticProjectionTemplate ||
        handler.Target is SemanticProjectionTemplate || handler.Identity is SemanticProjectionTemplate;

    static void ValidateGraphMapping(SemanticGraphMapping mapping, ImmutableArray<SemanticGraphProperty> properties, string owner)
    {
        if (mapping.Source is SemanticProjectionTemplate || mapping.Factor is SemanticProjectionTemplate)
            throw new InvalidSemanticContract("A graph mapping cannot use a template.");
        if (properties.All(property => property.Name != mapping.Property)) throw new InvalidSemanticContract($"A mapping of '{owner}' sets undeclared property '{mapping.Property}'.");
        var addsOrSubtracts = mapping.Operation is SemanticProjectionOperation.Add or SemanticProjectionOperation.Subtract;
        var needsSource = mapping.Operation == SemanticProjectionOperation.Set || addsOrSubtracts;
        if (needsSource != (mapping.Source is not null)) throw new InvalidSemanticContract($"The mapping of '{mapping.Property}' of '{owner}' has the wrong source for its operation.");
        if (mapping.Factor is not null && !addsOrSubtracts) throw new InvalidSemanticContract($"Only an add or subtract mapping of '{owner}' takes a factor.");
    }
}
