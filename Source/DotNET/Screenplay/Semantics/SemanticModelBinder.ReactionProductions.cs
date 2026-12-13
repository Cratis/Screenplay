// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        static SemanticProperty? RequiredOccurrenceValue(PathExpressionSyntax path, Dictionary<string, SemanticProperty> values) =>
            values.TryGetValue(path.Path, out var property) && property.Type is { IsCollection: false, IsOptional: false } ? property : null;

        SemanticProducedEvent? BindReactionProduces(
            ReactionSyntax reaction,
            SemanticReactionTriggerKind kind,
            ProducesSyntax produced,
            SemanticExpressionRootKind root,
            Dictionary<string, SemanticProperty> values) => BindReactionProduces(new(reaction, kind, root, values), produced);

        SemanticProducedEvent? BindReactionProduces(ReactionOccurrence scope, ProducesSyntax produced)
        {
            if (!_events.TryGetValue(ShortName(produced.Event), out var @event))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"Reaction '{scope.Reaction.Name}' produces '{produced.Event}', which is not a declared event.", produced.Location);
                return null;
            }

            if (produced.When is not null)
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Reaction '{scope.Reaction.Name}' conditions what it produces with 'when'; a reaction narrows its occurrences with 'where'.", produced.When.Location);
            }

            if (BindReactionDestination(scope, produced) is not { } destination) return null;

            var mappings = BindReactionEventMappings(scope, produced, @event);
            return new(@event.Contract.Id, null, destination.Expression, mappings) { Tags = BindTags(produced.Tags), DestinationType = destination.Type };
        }

        (SemanticExpression? Expression, SemanticTypeReference? Type)? BindReactionDestination(ReactionOccurrence scope, ProducesSyntax produced)
        {
            switch (produced.For)
            {
                case null when scope.Kind == SemanticReactionTriggerKind.Event:
                    return (null, null);
                case null:
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Reaction '{scope.Reaction.Name}' must say with 'for' which event source '{produced.Event}' is appended to; only an event's reaction appends to that event's source by default.", produced.Location);
                    return null;
                case PathExpressionSyntax path when RequiredOccurrenceValue(path, scope.Values) is { } property:
                    return (SemanticExpression.Property(scope.Root, property.Id), property.Type);
                case LiteralExpressionSyntax { Value: string text } when !string.IsNullOrWhiteSpace(text):
                    return (SemanticExpression.FromValue(SemanticValue.Text(text)), SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text));
                default:
                    Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Reaction '{scope.Reaction.Name}' appends '{produced.Event}' for something that is neither a required value of its occurrence nor literal text.", produced.For.Location);
                    return null;
            }
        }

        ImmutableArray<SemanticPropertyMapping> BindReactionEventMappings(ReactionOccurrence scope, ProducesSyntax produced, BoundEvent @event)
        {
            var mappings = ImmutableArray.CreateBuilder<SemanticPropertyMapping>();
            foreach (var mapping in produced.Mappings)
            {
                if (!@event.Properties.TryGetValue(mapping.Property, out var target))
                {
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"Reaction '{scope.Reaction.Name}' sets '{mapping.Property}', which '{@event.Syntax.Name}' does not declare.", mapping.Location);
                    continue;
                }

                if (!IsCompatibleMapping(mapping, scope.Values, target, $"event '{@event.Syntax.Name}'")) continue;
                if (BindOccurrenceSource(mapping.Source, target.Type, scope.Root, scope.Values, "reaction mapping") is { } source)
                {
                    mappings.Add(new(target.Id, source));
                }
            }

            return mappings.ToImmutable();
        }
    }
}
