// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    private sealed partial class ValidationContext
    {
        public void ValidateGraphProjection(SemanticGraphProjection projection, Dictionary<string, SemanticGraph> graphs)
        {
            if (!graphs.TryGetValue(projection.Graph, out var graph)) throw new InvalidSemanticContract($"Graph projection '{projection.Name}' builds unknown graph '{projection.Graph}'.");
            RejectGraphDuplicates(projection.Nodes.Select(_ => _.Name), $"node block of graph projection '{projection.Name}'");
            RejectGraphDuplicates(projection.Edges.Select(_ => _.Name), $"edge block of graph projection '{projection.Name}'");
            foreach (var node in projection.Nodes)
            {
                ValidateGraphNodeProjection(projection.Name, graph, node);
            }

            foreach (var edge in projection.Edges)
            {
                ValidateGraphEdgeProjection(projection.Name, graph, edge);
            }
        }

        static SemanticTypeReference GraphNodeKeyType(SemanticGraphNode node) => node.Properties.First(property => property.IsKey).Type;

        static bool HasOnlyGraphNodeKey(SemanticGraphHandler handler) => handler.Key is not null && handler.Source is null && handler.Target is null && handler.Identity is null;

        static bool HasGraphEdgeEndpoints(SemanticGraphHandler handler) => handler.Key is null && handler.Source is not null && handler.Target is not null;

        static void ValidateGraphEdgeHandler(string edge, SemanticGraphEdge declared, SemanticGraphHandler handler)
        {
            if (!HasGraphEdgeEndpoints(handler)) throw new InvalidSemanticContract($"A handler of edge '{edge}' is identified by a source and a target.");
            if ((handler.Identity is null) != (declared.IdentifiedBy is null)) throw new InvalidSemanticContract($"A handler of edge '{edge}' must supply an identity exactly when the edge is identified by a property.");
            if (handler.Detach) throw new InvalidSemanticContract($"A removal of edge '{edge}' cannot detach.");
            if (handler.Removes && !handler.Mappings.IsDefaultOrEmpty) throw new InvalidSemanticContract($"A removal of edge '{edge}' has no mappings.");
        }

        static SemanticTypeReference ValidateGraphMapping(SemanticGraphMapping mapping, ImmutableArray<SemanticGraphProperty> properties, string owner)
        {
            if (mapping.Source is SemanticProjectionTemplate || mapping.Factor is SemanticProjectionTemplate)
                throw new InvalidSemanticContract("A graph mapping cannot use a template.");
            var target = properties.FirstOrDefault(property => property.Name == mapping.Property)
                ?? throw new InvalidSemanticContract($"A mapping of '{owner}' sets undeclared property '{mapping.Property}'.");
            var addsOrSubtracts = mapping.Operation is SemanticProjectionOperation.Add or SemanticProjectionOperation.Subtract;
            var needsSource = mapping.Operation == SemanticProjectionOperation.Set || addsOrSubtracts;
            if (needsSource != (mapping.Source is not null)) throw new InvalidSemanticContract($"The mapping of '{mapping.Property}' of '{owner}' has the wrong source for its operation.");
            if (mapping.Factor is not null && !addsOrSubtracts) throw new InvalidSemanticContract($"Only an add or subtract mapping of '{owner}' takes a factor.");
            return target.Type;
        }

        void ValidateGraphNodeProjection(string projection, SemanticGraph graph, SemanticGraphElementHandlers node)
        {
            var declared = graph.Nodes.FirstOrDefault(candidate => candidate.Label == node.Name) ?? throw new InvalidSemanticContract($"Graph projection '{projection}' builds undeclared node '{node.Name}'.");
            var keyType = GraphNodeKeyType(declared);
            foreach (var handler in node.Handlers)
            {
                var sources = GraphHandlerSources(projection, handler);
                if (!HasOnlyGraphNodeKey(handler)) throw new InvalidSemanticContract($"A handler of node '{node.Name}' is identified by exactly a key.");
                if (handler.Removes && !handler.Mappings.IsDefaultOrEmpty) throw new InvalidSemanticContract($"A removal of node '{node.Name}' has no mappings.");
                ValidateGraphKey(handler.Key!, keyType, sources, "graph key");
                ValidateGraphMappings(handler, declared.Properties, node.Name, sources);
            }
        }

        void ValidateGraphEdgeProjection(string projection, SemanticGraph graph, SemanticGraphElementHandlers edge)
        {
            var declared = graph.Edges.FirstOrDefault(candidate => candidate.Type == edge.Name) ?? throw new InvalidSemanticContract($"Graph projection '{projection}' builds undeclared edge '{edge.Name}'.");
            var sourceType = GraphNodeKeyType(graph.Nodes.First(node => node.Label == declared.Source));
            var targetType = GraphNodeKeyType(graph.Nodes.First(node => node.Label == declared.Target));
            var identityType = declared.IdentifiedBy is { } identity ? declared.Properties.First(property => property.Name == identity).Type : null;
            foreach (var handler in edge.Handlers)
            {
                var sources = GraphHandlerSources(projection, handler);
                ValidateGraphEdgeHandler(edge.Name, declared, handler);
                ValidateGraphKey(handler.Source!, sourceType, sources, "graph edge source");
                ValidateGraphKey(handler.Target!, targetType, sources, "graph edge target");
                if (identityType is not null) ValidateGraphKey(handler.Identity!, identityType, sources, "graph edge identity");
                ValidateGraphMappings(handler, declared.Properties, edge.Name, sources);
            }
        }

        Dictionary<SemanticId, SemanticProperty> GraphHandlerSources(string projection, SemanticGraphHandler handler)
        {
            if (!_events.TryGetValue(handler.Event, out var @event)) throw new InvalidSemanticContract($"Graph projection '{projection}' observes an unknown event.");
            var sources = Properties(@event.Properties);
            if (handler.ForEach is { } collection)
            {
                if (!sources.TryGetValue(collection, out var property) || property.Type is not { IsCollection: true, Kind: SemanticTypeReferenceKind.CompositeType })
                {
                    throw new InvalidSemanticContract("A graph handler can only iterate a collection of composite event values.");
                }

                // The handler runs on one item, so paths through the iterated property see a required composite value.
                sources[collection] = property with { Type = property.Type with { IsCollection = false, IsOptional = false } };
            }

            return sources;
        }

        void ValidateGraphKey(SemanticProjectionValue value, SemanticTypeReference target, Dictionary<SemanticId, SemanticProperty> sources, string description)
        {
            if (value is SemanticProjectionTemplate) throw new InvalidSemanticContract("A graph handler cannot use a template for an identity.");
            ValidateBoundary(() => ValidateKeyValue(value, target, sources, description), value);
        }

        void ValidateGraphMappings(SemanticGraphHandler handler, ImmutableArray<SemanticGraphProperty> properties, string owner, Dictionary<SemanticId, SemanticProperty> sources)
        {
            if (handler.Detach && !handler.Removes) throw new InvalidSemanticContract($"Only a removal of '{owner}' can detach.");
            foreach (var mapping in handler.Mappings)
            {
                var target = ValidateGraphMapping(mapping, properties, owner);
                ValidateBoundary(() => ValidateProjectionMappingTypes(mapping.Operation, mapping.Source, mapping.Factor, target, sources), mapping);
            }
        }
    }
}
