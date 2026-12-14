// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        bool HasGraphStep(SpecificationSyntax specification) =>
            specification.GivenGraphs.Any() || specification.ThenGraphs.Any() ||
            specification.ThenQueries.Any(query => ScreenplayValidator.ScopedSlices(syntax).Any(entry => entry.Slice.GraphQueries.Any(declared => declared.Name == query.Query)));

        (ImmutableArray<SemanticGraph> Graphs, ImmutableArray<SemanticGraphProjection> Projections, ImmutableArray<SemanticGraphSpecification> Specifications, ImmutableArray<SemanticGraphQuery> Queries) BindGraphs(ImmutableArray<SemanticModule> modules)
        {
            var scoped = ScreenplayValidator.ScopedSlices(syntax).ToList();
            var slices = scoped.ConvertAll(entry => entry.Slice);
            if (!slices.Exists(slice => slice.Graphs.Any() || slice.GraphProjections.Any() || slice.GraphQueries.Any() || slice.Specifications.Any(HasGraphStep))) return ([], [], [], []);
            var graphs = slices.SelectMany(slice => slice.Graphs).Select(BindGraph).OfType<SemanticGraph>().ToImmutableArray();
            var byName = graphs.GroupBy(graph => graph.Name, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            var projections = AllSlices()
                .SelectMany(entry => entry.Slice.GraphProjections.Select(projection => BindGraphProjection(
                    projection,
                    documents.IdentityCatalog.ResolveSemanticAssignment(SemanticAddress.ForSlice(_applicationIdentity, entry.Module, entry.FeaturePath, entry.Slice.Name)).Id,
                    byName)))
                .OfType<SemanticGraphProjection>().ToImmutableArray();
            var commands = modules.SelectMany(module => module.Features).SelectMany(AllBoundSlices).SelectMany(slice => slice.Commands)
                .GroupBy(command => command.Name, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            var specifications = slices
                .SelectMany(slice => slice.Specifications.Where(HasGraphStep).Select(specification => BindGraphSpecification(slice, specification, byName, commands)))
                .OfType<SemanticGraphSpecification>().ToImmutableArray();
            var queries = scoped
                .SelectMany(entry => entry.Slice.GraphQueries.Select(query => BindGraphQuery(query, entry.Scope, SliceAddressOf(entry.Scope), byName)))
                .OfType<SemanticGraphQuery>().ToImmutableArray();
            return (graphs, projections, specifications, queries);
        }

        SemanticAddress SliceAddressOf(DeclarationScope scope) =>
            SemanticAddress.ForSlice(_applicationIdentity, scope.Segments[0], [.. scope.Segments.Skip(1).Take(scope.Segments.Count - 2)], scope.Segments[^1]);

        SemanticGraph? BindGraph(GraphSyntax graph)
        {
            if (graph.Description is not null || graph.Documentation is not null)
            {
                Information(DiagnosticCodes.ReportOnlySemanticSyntax, $"Graph '{graph.Name}' description and documentation are authoring metadata.", graph.Location);
            }

            if (graph.Sink is not null)
            {
                Information(DiagnosticCodes.ReportOnlySemanticSyntax, $"Graph '{graph.Name}' sink '{graph.Sink}' is realization metadata.", graph.DirectiveLocations.GetValueOrDefault("sink", graph.Location));
                _graphSinks.TryAdd(graph.Name, graph.Sink);
            }

            if (graph.File is not null)
            {
                Information(DiagnosticCodes.ReportOnlySemanticSyntax, $"Graph '{graph.Name}' file reference is realization provenance.", graph.File.Location);
            }

            var before = _diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            var nodes = graph.Nodes.Select(node => new SemanticGraphNode(node.Label, BindGraphProperties(node.Properties))).ToImmutableArray();
            var edges = graph.Edges.Select(edge => new SemanticGraphEdge(edge.Type, edge.Source, edge.Target, BindGraphProperties(edge.Properties)) { IdentifiedBy = edge.IdentifiedBy }).ToImmutableArray();
            return _diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error) > before ? null : new(graph.Name, nodes, edges);
        }

        ImmutableArray<SemanticGraphProperty> BindGraphProperties(IEnumerable<PropertySyntax> properties)
        {
            var bound = ImmutableArray.CreateBuilder<SemanticGraphProperty>();
            foreach (var property in properties)
            {
                if (!IsPrimitiveOrConcept(property.Type.Name))
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Graph property '{property.Name}' type '{property.Type.Name}' is not a primitive or a concept over one.", property.Type.Location);
                    continue;
                }

                bound.Add(new(property.Name, BindTypeReference(property.Type), property.IsKey));
            }

            return bound.ToImmutable();
        }

        bool IsPrimitiveOrConcept(string name) =>
            Array.Exists(["Uuid", "String", "Int", "Decimal", "Bool", "Date", "DateTime"], primitive => primitive == name) || _concepts.ContainsKey(name);
    }
}
