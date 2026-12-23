// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        readonly Dictionary<object, SourceLocation> _graphLocations = new(ReferenceEqualityComparer.Instance);
        readonly Dictionary<SemanticGraphMapping, MappingSyntax> _graphEveryMappings = new(ReferenceEqualityComparer.Instance);

        internal IEnumerable<SemanticModelValidator.SemanticValidationFailure> WithoutRepeatedGraphEveryFailures(
            ImmutableArray<SemanticModelValidator.SemanticValidationFailure> failures)
        {
            // One authored mapping is copied into each handler. Its location need not be unique after syntax transport.
            var reported = new Dictionary<MappingSyntax, HashSet<(string Message, SemanticTypeReference? RejectedNumericType)>>(ReferenceEqualityComparer.Instance);
            foreach (var failure in failures)
            {
                if (failure.Source is SemanticGraphMapping mapping && _graphEveryMappings.TryGetValue(mapping, out var authored))
                {
                    if (!reported.TryGetValue(authored, out var signatures))
                    {
                        signatures = [];
                        reported.Add(authored, signatures);
                    }

                    if (!signatures.Add((failure.Message, failure.RejectedNumericType))) continue;
                }

                yield return failure;
            }
        }

        static SemanticTypeReference? GraphKeyType(SemanticGraph graph, string label) =>
            graph.Nodes.FirstOrDefault(node => node.Label == label)?.Properties.FirstOrDefault(property => property.IsKey)?.Type;

        SemanticGraphProjection? BindGraphProjection(GraphProjectionSyntax projection, SemanticId declaringSlice, Dictionary<string, SemanticGraph> graphs)
        {
            if (projection.File is not null)
            {
                Information(DiagnosticCodes.ReportOnlySemanticSyntax, $"Graph projection '{projection.Name}' file reference is realization provenance.", projection.File.Location);
            }

            if (!graphs.TryGetValue(projection.Graph, out var graph))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Graph projection '{projection.Name}' graph '{projection.Graph}' is unresolved.", projection.Location);
                return null;
            }

            var before = _diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            var nodes = ImmutableArray.CreateBuilder<SemanticGraphElementHandlers>();
            var edges = ImmutableArray.CreateBuilder<SemanticGraphElementHandlers>();
            foreach (var block in projection.Blocks)
            {
                switch (block)
                {
                    case GraphNodeBlockSyntax node when graph.Nodes.FirstOrDefault(candidate => candidate.Label == node.Label) is { } declared:
                        nodes.Add(new(node.Label, BindGraphHandlers(node.Blocks, declared.Properties, new(Key: GraphKeyType(graph, node.Label)))));
                        break;
                    case GraphEdgeBlockSyntax edge when graph.Edges.FirstOrDefault(candidate => candidate.Type == edge.Type) is { } declared:
                        var identity = declared.Properties.FirstOrDefault(property => property.Name == declared.IdentifiedBy)?.Type;
                        edges.Add(new(edge.Type, BindGraphHandlers(edge.Blocks, declared.Properties, new(
                            Source: GraphKeyType(graph, declared.Source),
                            Target: GraphKeyType(graph, declared.Target),
                            Identity: identity))));
                        break;
                    default:
                        Error(DiagnosticCodes.InvalidSemanticBinding, $"Graph projection '{projection.Name}' builds an element graph '{graph.Name}' does not declare.", block.Location);
                        break;
                }
            }

            return _diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error) > before ? null : new(projection.Name, graph.Name, nodes.ToImmutable(), edges.ToImmutable()) { DeclaringSlice = declaringSlice };
        }

        ImmutableArray<SemanticGraphHandler> BindGraphHandlers(IEnumerable<ProjectionBlockSyntax> blocks, ImmutableArray<SemanticGraphProperty> properties, GraphKeyTypes keys)
        {
            var every = blocks.OfType<EverySyntax>().SelectMany(block => block.Mappings).ToArray();
            var handlers = ImmutableArray.CreateBuilder<SemanticGraphHandler>();
            foreach (var block in blocks)
            {
                switch (block)
                {
                    case GraphFromSyntax from when _events.TryGetValue(ShortName(from.Event), out var @event):
                        handlers.Add(BindGraphUpsertHandler(from, @event, every, properties, keys));
                        _graphForEach = null;
                        break;
                    case GraphRemoveSyntax remove when _events.TryGetValue(ShortName(remove.Event), out var @event):
                        handlers.Add(BindGraphRemoveHandler(remove, @event, keys));
                        _graphForEach = null;
                        break;
                    case GraphFromSyntax or GraphRemoveSyntax:
                        Error(DiagnosticCodes.InvalidSemanticBinding, "A graph handler event is unresolved.", block.Location);
                        break;
                }
            }

            return handlers.ToImmutable();
        }

        SemanticGraphHandler BindGraphUpsertHandler(GraphFromSyntax from, BoundEvent @event, MappingSyntax[] every, ImmutableArray<SemanticGraphProperty> properties, GraphKeyTypes keys)
        {
            var forEach = BeginGraphForEach(from.ForEach, @event, from.Location);
            return new(@event.Contract.Id, BindGraphMappings([.. every, .. from.Mappings], every.Length, properties, @event, from.Location))
            {
                Key = BindGraphValue(from.Key, keys.Key, @event),
                Source = BindGraphValue(from.Source, keys.Source, @event),
                Target = BindGraphValue(from.Target, keys.Target, @event),
                Identity = BindGraphValue(from.Identity, keys.Identity, @event),
                ForEach = forEach
            };
        }

        SemanticGraphHandler BindGraphRemoveHandler(GraphRemoveSyntax remove, BoundEvent @event, GraphKeyTypes keys)
        {
            var forEach = BeginGraphForEach(remove.ForEach, @event, remove.Location);
            return new(@event.Contract.Id, [])
            {
                Key = BindGraphValue(remove.Key, keys.Key, @event),
                Source = BindGraphValue(remove.Source, keys.Source, @event),
                Target = BindGraphValue(remove.Target, keys.Target, @event),
                Identity = BindGraphValue(remove.Identity, keys.Identity, @event),
                Removes = true,
                Detach = remove.Detach,
                ForEach = forEach
            };
        }

        // Names the collection the handler iterates for the expressions bound next, and returns its identity; null when the handler iterates nothing.
        SemanticId? BeginGraphForEach(string? collection, BoundEvent @event, SourceLocation location)
        {
            _graphForEach = null;
            if (collection is null) return null;
            if (!@event.Properties.TryGetValue(collection, out var property))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"'foreach {collection}': event '{@event.Contract.Name}' has no such property.", location);
                return null;
            }

            if (!property.Type.IsCollection || property.Type.Kind != SemanticTypeReferenceKind.CompositeType)
            {
                Error(DiagnosticCodes.UnsupportedGraphForEach, $"'foreach {collection}' needs a list of a composite type; '{collection}' of '{@event.Contract.Name}' is not one.", location);
                return null;
            }

            _graphForEach = collection;
            return property.Id;
        }

        SemanticProjectionValue? BindGraphValue(ExpressionSyntax? expression, SemanticTypeReference? target, BoundEvent @event)
        {
            if (expression is null) return null;
            var value = BindKeyValue(target is null ? expression : CheckedTimeSource(expression, target), @event, "graph key");
            if (value is not null and not SemanticProjectionEventSourceIdentity) _graphLocations.Add(value, expression.Location);
            return value;
        }

        ImmutableArray<SemanticGraphMapping> BindGraphMappings(MappingSyntax[] mappings, int everyCount, ImmutableArray<SemanticGraphProperty> properties, BoundEvent @event, SourceLocation handlerLocation)
        {
            var bound = ImmutableArray.CreateBuilder<SemanticGraphMapping>();
            var mapped = mappings.Select(mapping => mapping.Property).ToHashSet(StringComparer.Ordinal);
            foreach (var property in properties.Where(property => !mapped.Contains(property.Name) && @event.Properties.ContainsKey(property.Name)))
            {
                var mapping = new SemanticGraphMapping(property.Name, SemanticProjectionOperation.Set, SemanticProjectionValue.EventProperty([@event.Properties[property.Name].Id]));
                _graphLocations.Add(mapping, handlerLocation);
                bound.Add(mapping);
            }

            for (var index = 0; index < mappings.Length; index++)
            {
                var mapping = mappings[index];
                if (properties.FirstOrDefault(property => property.Name == mapping.Property) is not { } target)
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Graph property '{mapping.Property}' not found.", mapping.Location);
                    continue;
                }

                if (BindGraphMapping(CheckedTimeMapping(mapping, target.Type), @event) is { } value)
                {
                    _graphLocations.Add(value, mapping.Location);
                    if (index < everyCount) _graphEveryMappings.Add(value, mapping);
                    bound.Add(value);
                }
            }

            return bound.ToImmutable();
        }

        SemanticGraphMapping? BindGraphMapping(MappingSyntax mapping, BoundEvent @event)
        {
            var template = mapping switch
            {
                SetMappingSyntax { Source: TemplateExpressionSyntax part } => part,
                SetOnceMappingSyntax { Source: TemplateExpressionSyntax part } => part,
                AddMappingSyntax add => add.Value as TemplateExpressionSyntax ?? add.Factor as TemplateExpressionSyntax,
                SubtractMappingSyntax subtract => subtract.Value as TemplateExpressionSyntax ?? subtract.Factor as TemplateExpressionSyntax,
                _ => null
            };
            if (template is not null)
            {
                Error(DiagnosticCodes.ProjectionTemplateInGraphMapping, "A graph projection cannot use a template. Store the derived text on the event and map that property.", template.Location);
                return null;
            }

            SemanticGraphMapping? Source(SemanticProjectionOperation operation, ExpressionSyntax value, ExpressionSyntax? factor = null)
            {
                var source = BindProjectionValue(value, @event, "graph mapping");
                var multiplier = factor is null ? null : BindProjectionValue(factor, @event, "graph mapping");
                return source is null || (factor is not null && multiplier is null) ? null : new(mapping.Property, operation, source) { Factor = multiplier };
            }

            return mapping switch
            {
                SetMappingSyntax { Source: LiteralExpressionSyntax { Value: null } } => new(mapping.Property, SemanticProjectionOperation.Clear, null),
                SetMappingSyntax set => Source(SemanticProjectionOperation.Set, set.Source),
                ClearMappingSyntax => new(mapping.Property, SemanticProjectionOperation.Clear, null),
                IncrementMappingSyntax or CountMappingSyntax => new(mapping.Property, SemanticProjectionOperation.Increment, null),
                DecrementMappingSyntax => new(mapping.Property, SemanticProjectionOperation.Decrement, null),
                AddMappingSyntax add => Source(SemanticProjectionOperation.Add, add.Value, add.Factor),
                SubtractMappingSyntax subtract => Source(SemanticProjectionOperation.Subtract, subtract.Value, subtract.Factor),
                _ => Unsupported()
            };

            SemanticGraphMapping? Unsupported()
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Graph mapping '{mapping.GetType().Name}' on '{mapping.Property}' is not admitted: a graph property has no set-once or dictionary-key form.", mapping.Location);
                return null;
            }
        }

        // The declared types a graph handler's keys, endpoints and identity are compared as; null where the handler's element has none.
        sealed record GraphKeyTypes(
            SemanticTypeReference? Key = null,
            SemanticTypeReference? Source = null,
            SemanticTypeReference? Target = null,
            SemanticTypeReference? Identity = null);
    }
}
