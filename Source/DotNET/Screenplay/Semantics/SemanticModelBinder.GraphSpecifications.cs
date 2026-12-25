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
        bool _bindingGraphSpecification;

        static bool HasNonGraphSteps(SpecificationSyntax specification) =>
            specification is { When: not null } or { WhenQuery: not null } or { WhenClock: not null } or { WhenTrigger: not null } or { WhenCapture: not null } ||
            specification.ThenEvents.Any() || (specification.ThenReadModels ?? []).Any() || specification.ThenErrors.Any();

        SemanticGraphSpecification? BindGraphSpecification(SliceSyntax slice, SpecificationSyntax specification, Dictionary<string, SemanticGraph> graphs, Dictionary<string, SemanticCommand> commands)
        {
            var before = _diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            var text = SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text);
            _bindingGraphSpecification = true;
            var given = specification.Given.Select(step => BindSpecificationEvent(step, commands, historicalFact: true, subjectKey: text))
                .OfType<SemanticSpecificationEvent>().ToImmutableArray();
            var appended = specification.WhenAppended is { } append ? BindSpecificationEvent(append, commands, subjectKey: text) : null;
            if (HasNonGraphSteps(specification))
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Graph specification '{specification.Name}' states a command, query or outcome other than 'when append' and 'then graph'.", specification.Location);
            }

            foreach (var state in specification.GivenReadModels ?? [])
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Graph specification '{specification.Name}' has a 'given readmodel' block, which a graph specification does not use. Give the events that build it instead.", state.Location);
            }

            var thenQueries = specification.ThenQueries.Select(expectation => BindGraphQueryExpectation(slice, expectation))
                .OfType<SemanticGraphQueryExpectation>().ToImmutableArray();

            var givenGraphs = specification.GivenGraphs.Select(step => BindGraphStep(step, graphs)).OfType<SemanticGraphStep>().ToImmutableArray();
            var thenGraphs = specification.ThenGraphs.Select(step => BindGraphStep(step, graphs)).OfType<SemanticGraphStep>().ToImmutableArray();
            _bindingGraphSpecification = false;
            if (_diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error) > before) return null;

            return new SemanticGraphSpecification(slice.Name, specification.Name, given)
            {
                GivenGraphs = givenGraphs,
                WhenAppended = appended,
                ThenGraphs = thenGraphs,
                ThenQueries = thenQueries,
                Clock = specification.GivenClock is null ? null : BindClock(specification.GivenClock),
                GivenCaller = thenQueries.IsEmpty ? null : BindSpecificationCaller(specification.GivenCaller),
                ThenDenied = !thenQueries.IsEmpty && specification.ThenDenied is not null
            };
        }

        SemanticGraphQueryExpectation? BindGraphQueryExpectation(SliceSyntax slice, SpecificationQuerySyntax expectation)
        {
            var query = ScreenplayValidator.ScopedSlices(syntax).SelectMany(entry => entry.Slice.GraphQueries).FirstOrDefault(candidate => candidate.Name == expectation.Query);
            if (query is null || !_readModels.TryGetValue(query.ReturnType.Name, out var readModel))
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Graph specification of slice '{slice.Name}' asserts query '{expectation.Query}', which is not a graph query with a known read model.", expectation.Location);
                return null;
            }

            var arguments = BindGraphQueryArguments(query, expectation);
            var rows = expectation.Results.Select(result => BindGraphQueryRow(query, readModel, result)).ToImmutableArray();
            return new(query.Name, expectation.Exactly || expectation.Results.Any(result => result.Exactly), arguments, rows);
        }

        ImmutableArray<SemanticGraphPropertyValue> BindGraphQueryArguments(GraphQuerySyntax query, SpecificationQuerySyntax expectation)
        {
            var declared = (query.By is null ? [] : new[] { query.By }).Concat(query.Filters).ToDictionary(argument => argument.Name, StringComparer.Ordinal);
            var arguments = ImmutableArray.CreateBuilder<SemanticGraphPropertyValue>();
            foreach (var argument in expectation.Arguments)
            {
                if (!declared.TryGetValue(argument.Property, out var parameter))
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Graph query '{query.Name}' has no argument '{argument.Property}'.", argument.Location);
                    continue;
                }

                if (BindConcreteValue(argument.Source, BindTypeReference(parameter.Type), "graph query argument", false) is { } value) arguments.Add(new(argument.Property, value));
            }

            return arguments.ToImmutable();
        }

        SemanticGraphRow BindGraphQueryRow(GraphQuerySyntax query, BoundReadModel readModel, SpecificationQueryResultSyntax result)
        {
            var values = ImmutableArray.CreateBuilder<SemanticGraphPropertyValue>();
            foreach (var property in result.Properties)
            {
                if (!readModel.Properties.TryGetValue(property.Property, out var target))
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Read model '{readModel.Syntax.Name}' has no property '{property.Property}'.", property.Location);
                    continue;
                }

                // A collected property may be asserted null: a collect of one row assigns null when nothing is reached, and so may a row's absent node property.
                var collected = query.Collects.Any(collect => collect.Property == property.Property);
                if (BindConcreteValue(property.Source, target.Type, "graph query row", collected) is { } value) values.Add(new(property.Property, value));
            }

            return new(values.ToImmutable());
        }

        SemanticGraphStep? BindGraphStep(SpecificationGraphSyntax step, Dictionary<string, SemanticGraph> graphs)
        {
            if (!graphs.TryGetValue(step.Graph, out var graph))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Graph '{step.Graph}' is unresolved.", step.Location);
                return null;
            }

            var elements = ImmutableArray.CreateBuilder<SemanticGraphElementStep>();
            foreach (var element in step.Elements)
            {
                if (BindGraphElementStep(graph, element) is { } bound) elements.Add(bound);
            }

            return new(graph.Name, elements.ToImmutable());
        }

        SemanticGraphElementStep? BindGraphElementStep(SemanticGraph graph, SpecificationGraphElementSyntax element)
        {
            switch (element)
            {
                case SpecificationGraphNodeSyntax node when graph.Nodes.FirstOrDefault(candidate => candidate.Label == node.Label) is { } declared:
                    return BindGraphKey(graph, node.Label, node.Key) is { } key ? new(true, node.Absent, node.Label, key, BindGraphElementValues(node, declared.Properties)) : null;
                case SpecificationGraphEdgeSyntax edge when graph.Edges.FirstOrDefault(candidate => candidate.Type == edge.Type) is { } declared:
                    return BindGraphEdgeStep(graph, edge, declared);
                default:
                    Error(DiagnosticCodes.InvalidSemanticBinding, "A graph specification step names a node or edge the graph does not declare.", element.Location);
                    return null;
            }
        }

        SemanticGraphElementStep? BindGraphEdgeStep(SemanticGraph graph, SpecificationGraphEdgeSyntax edge, SemanticGraphEdge declared)
        {
            var source = BindGraphKey(graph, declared.Source, edge.Source);
            var target = BindGraphKey(graph, declared.Target, edge.Target);
            SemanticValue? identity = null;
            if (edge.Identity is not null)
            {
                var property = declared.Properties.FirstOrDefault(candidate => candidate.Name == declared.IdentifiedBy);
                identity = property is null ? null : BindConcreteValue(edge.Identity, property.Type, "graph edge identity", false);
            }

            return source is null || target is null || (edge.Identity is not null && identity is null)
                ? null
                : new(false, edge.Absent, edge.Type, source, BindGraphElementValues(edge, declared.Properties)) { Target = target, Identity = identity };
        }

        SemanticValue? BindGraphKey(SemanticGraph graph, string label, ExpressionSyntax expression)
        {
            var key = graph.Nodes.FirstOrDefault(node => node.Label == label)?.Properties.FirstOrDefault(property => property.IsKey);
            if (key is null)
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Graph node '{label}' is unresolved.", expression.Location);
                return null;
            }

            return BindConcreteValue(expression, key.Type, "graph key", false);
        }

        ImmutableArray<SemanticGraphPropertyValue> BindGraphElementValues(SpecificationGraphElementSyntax element, ImmutableArray<SemanticGraphProperty> properties)
        {
            var values = ImmutableArray.CreateBuilder<SemanticGraphPropertyValue>();
            foreach (var value in element.Properties)
            {
                var property = properties.FirstOrDefault(candidate => candidate.Name == value.Property);
                if (property is null)
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Graph property '{value.Property}' is unresolved.", value.Location);
                    continue;
                }

                if (BindConcreteValue(value.Source, property.Type, "graph property", true) is { } bound) values.Add(new(property.Name, bound));
            }

            return values.ToImmutable();
        }
    }
}
