// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        static bool IsEventSourceTarget(SemanticTypeReference target) =>
            !target.IsCollection && !target.IsOptional && target.Kind != SemanticTypeReferenceKind.CompositeType;

        bool IsRefusalMemberAvailable(string member) => _refusalSelector is not null && member switch
        {
            "reason" or "message" => true,
            "constraint" => _refusalSelector == "constraint",
            _ => false
        };

        SemanticRefusalExpression? BindRefusalValue(RefusalExpressionSyntax refusal, SemanticTypeReference target)
        {
            if (!IsRefusalMemberAvailable(refusal.Member))
            {
                Error(DiagnosticCodes.InvalidRefusalValue, $"'$refusal.{refusal.Member}' is unavailable in this mapping scope.", refusal.Location);
                return null;
            }

            var text = SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text);
            var primitive = target.Kind == SemanticTypeReferenceKind.Concept ? Primitive(syntax.Concepts.Single(concept => _concepts[concept.Name].Id == target.Target).Type) : target.Primitive;
            if (target.IsCollection || primitive != SemanticPrimitiveType.Text)
            {
                Error(DiagnosticCodes.InvalidRefusalValue, $"'$refusal.{refusal.Member}' requires a String mapping target.", refusal.Location);
                return null;
            }

            return new SemanticRefusalExpression(refusal.Member, text);
        }

        SemanticEventContextExpression? BindReactionEventSource(ExpressionSyntax source, SemanticTypeReference target, SemanticExpressionRootKind root)
        {
            if (root != SemanticExpressionRootKind.Event || !IsEventSourceTarget(target))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, "$eventSourceId requires an event-triggered reaction and a required scalar mapping target.", source.Location);
                return null;
            }

            return new(SemanticEventContextValueKind.EventSourceIdentity, target);
        }

        SemanticExpression? BindOccurrenceSource(
            PropertyMappingSyntax mapping,
            SemanticTypeReference target,
            SemanticExpressionRootKind root,
            Dictionary<string, SemanticProperty> values,
            string description) => BindOccurrenceSource(mapping, target, new(root, values, description));

        SemanticExpression? BindOccurrenceSource(
            PropertyMappingSyntax mapping,
            SemanticTypeReference target,
            OccurrenceReferenceContext scope,
            bool routeInput = false) => mapping.Source switch
            {
                EventSourceIdExpressionSyntax or EventContextExpressionSyntax { Path: "eventSourceId" } => BindReactionEventSource(mapping.Source, target, scope.Root),
                RefusalExpressionSyntax refusal => BindRefusalValue(refusal, target),
                InvocationValueExpressionSyntax invocationValue => BindInvocationValue(invocationValue, target, mapping.Property),
                LiteralExpressionSyntax literal => BindOccurrenceLiteral(literal, target, scope.Description, routeInput),
                _ => BindOccurrenceReference(mapping.Source, target, scope)
            };

        SemanticExpression? BindOccurrenceLiteral(LiteralExpressionSyntax literal, SemanticTypeReference target, string description, bool routeInput) =>
            BindConcreteValue(literal, target, description, false, routeInput) is { } value ? SemanticExpression.FromValue(value) : null;

        SemanticExpression? BindOccurrenceReference(ExpressionSyntax source, SemanticTypeReference target, OccurrenceReferenceContext context) => source switch
        {
            ContextExpressionSyntax occurrence => BindOccurrence(occurrence, target),
            IdentityExpressionSyntax identity => BindOccurrence(identity, target),
            PathExpressionSyntax path when OccurrenceEnumerationMember(path, target, context.Values) is { } member => SemanticExpression.FromValue(SemanticValue.Text(member)),
            _ => BindExpression(source, context.Values, context.Root, context.Description)
        };

        string? OccurrenceEnumerationMember(PathExpressionSyntax path, SemanticTypeReference target, Dictionary<string, SemanticProperty> values) =>
            values.ContainsKey(path.Path) ? null : EnumerationMember(path.Path, target);

        readonly record struct OccurrenceReferenceContext(SemanticExpressionRootKind Root, Dictionary<string, SemanticProperty> Values, string Description);
    }
}
