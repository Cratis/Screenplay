// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    private sealed partial class ValidationContext
    {
        void ValidateMappings(
            ImmutableArray<SemanticPropertyMapping> mappings,
            Dictionary<SemanticId, SemanticProperty> targets,
            SemanticExpressionRootKind root,
            Dictionary<SemanticId, SemanticProperty> sources,
            HashSet<SemanticId>? routedInputs = null,
            bool allowClock = false,
            bool allowIdentityDetail = false)
        {
            RequireObjects(mappings, nameof(mappings), "property mapping");
            var mapped = new HashSet<SemanticId>();
            foreach (var mapping in mappings)
            {
                if (!mapped.Add(mapping.TargetProperty))
                {
                    throw new InvalidSemanticContract($"Mapping target property '{mapping.TargetProperty}' is duplicated.");
                }

                if (!targets.TryGetValue(mapping.TargetProperty, out var target))
                {
                    throw new InvalidSemanticContract($"Mapping target property '{mapping.TargetProperty}' is unresolved.");
                }

                ValidateMappingSource(mapping, target, root, sources, routedInputs?.Contains(target.Id) == true, allowClock, allowIdentityDetail);
            }
        }

        void ValidateMappingSource(
            SemanticPropertyMapping mapping,
            SemanticProperty target,
            SemanticExpressionRootKind root,
            Dictionary<SemanticId, SemanticProperty> sources,
            bool routeInput,
            bool allowClock,
            bool allowIdentityDetail)
        {
            if (allowIdentityDetail && mapping.Source is SemanticIdentityDetailExpression { Kind: SemanticExpressionKind.IdentityDetail } identity)
            {
                ValidateIdentityMapping(identity, target.Type);
                return;
            }

            if (allowClock && mapping.Source is SemanticClockExpression { Kind: SemanticExpressionKind.Clock } clock)
            {
                ValidateClockMapping(clock, target.Type);
                return;
            }

            if (mapping.Source is SemanticValueExpression { Kind: SemanticExpressionKind.Value } value)
            {
                ValidateValue(value.Value, target.Type, "property mapping", routeInput);
                return;
            }

            var sourceType = ResolveExpression(mapping.Source, root, sources);
            if (mapping.Source is SemanticRefusalExpression && !target.Type.IsCollection && UnderlyingPrimitive(target.Type) == SemanticPrimitiveType.Text)
            {
                return;
            }
            RequireCompatible(sourceType, target.Type, "property mapping");
        }

        void ValidateIdentityMapping(SemanticIdentityDetailExpression expression, SemanticTypeReference target)
        {
            var detail = _eventRoutesApplication.Identity?.Details.FirstOrDefault(detail => detail.Name == expression.Detail);
            if (expression.Member is { } member)
            {
                ValidateIdentityMemberMapping(expression, detail, member, target);
                return;
            }

            if (!_semanticVersion.IsAtLeast(SemanticVersion.V81) || detail is null || detail.Type != expression.Type ||
                detail.Type.IsCollection || detail.Type.Kind is not (SemanticTypeReferenceKind.Primitive or SemanticTypeReferenceKind.Concept))
            {
                throw new InvalidSemanticContract("An identity mapping requires a declared scalar identity detail and ESM v81.");
            }

            RequireCompatible(detail.Type, target, "identity detail mapping");
        }

        // The detail is always optional, so only the member's own type decides here; an absent detail is settled when the command runs.
        void ValidateIdentityMemberMapping(SemanticIdentityDetailExpression expression, SemanticIdentityDetail? detail, SemanticId member, SemanticTypeReference target)
        {
            if (!_semanticVersion.IsAtLeast(EsmSchemaV93Support.Semantic) || detail is not { Source: SemanticQueryIdentitySource } ||
                !_readModels.TryGetValue(detail.Type.Target, out var readModel) ||
                readModel.Properties.FirstOrDefault(property => property.Id == member) is not { } property ||
                property.Type != expression.Type || !IsIdentityMemberType(property.Type))
            {
                throw new InvalidSemanticContract("An identity member mapping requires a primitive or concept member of a query-sourced identity detail and ESM v93.");
            }

            RequireCompatible(property.Type, target, "identity detail member mapping");
        }

        void ValidateClockMapping(SemanticClockExpression clock, SemanticTypeReference target)
        {
            if (!_semanticVersion.IsAtLeast(SemanticVersion.V62)) throw new InvalidSemanticContract("Clock mappings require ESM v62 or later.");
            RejectNull(clock.Operand, "clock operand");
            ValidateClockOperand(clock.Operand);
            if (clock.Operand.AmountFrom is not null) throw new InvalidSemanticContract("Clock value offsets are not admitted in event mappings.");
            ValidateTypeReference(clock.Type);
            if (clock.Type != target || target.IsCollection || UnderlyingPrimitive(target) != Primitive(clock.Operand))
                throw new InvalidSemanticContract("The clock mapping source must have the same Date or DateTime type as the scalar target.");
        }

        SemanticTypeReference? ResolveExpression(
            SemanticExpression expression,
            SemanticExpressionRootKind expectedRoot,
            Dictionary<SemanticId, SemanticProperty> properties)
        {
            RejectNull(expression, "expression");
            ValidateEnum(expression.Kind, SemanticExpressionKind.Unknown, "expression kind");
            return expression switch
            {
                SemanticValueExpression value when expression.Kind == SemanticExpressionKind.Value => ResolveValueExpression(value),
                SemanticEventContextExpression context when expression.Kind == SemanticExpressionKind.EventContext => ResolveEventContext(context, expectedRoot),
                SemanticRefusalExpression refusal when expression.Kind == SemanticExpressionKind.Refusal => ResolveRefusalExpression(refusal),
                SemanticInvocationValueExpression invocationValue when expression.Kind == SemanticExpressionKind.InvocationValue => ResolveInvocationValue(invocationValue),
                SemanticReadPathExpression read when expression.Kind == SemanticExpressionKind.ReadPath && expectedRoot == SemanticExpressionRootKind.Command => ResolveDecisionReadProperty(read.Read, read.PropertyId),
                SemanticResolvedExpression resolved when expression.Kind == SemanticExpressionKind.Resolved => ResolveResolvedExpression(resolved, expectedRoot, properties),
                _ => throw new InvalidSemanticContract("A semantic expression variant is malformed or unknown.")
            };
        }

        SemanticTypeReference? ResolveValueExpression(SemanticValueExpression value)
        {
            RejectNull(value.Value, "semantic value");
            ValidateValueVariant(value.Value);
            return TypeOf(value.Value);
        }

        SemanticTypeReference ResolveEventContext(SemanticEventContextExpression context, SemanticExpressionRootKind expectedRoot)
        {
            ValidateTypeReference(context.Type);
            if (!IsAdmittedOccurrenceContext(context, expectedRoot))
            {
                throw new InvalidSemanticContract("Only scalar command occurrence fields are admitted in ESM v2 produces mappings.");
            }

            var primitive = context.Type.Kind == SemanticTypeReferenceKind.Concept
                ? _concepts[context.Type.Target].Primitive : context.Type.Primitive;
            if (!IsCompatibleOccurrencePrimitive(context.Value, primitive))
            {
                throw new InvalidSemanticContract("The occurrence context field and mapping target have incompatible types.");
            }

            return context.Type;
        }

        bool IsAdmittedOccurrenceContext(SemanticEventContextExpression context, SemanticExpressionRootKind expectedRoot) =>
            _semanticVersion != SemanticVersion.V1 &&
            (expectedRoot == SemanticExpressionRootKind.Command || _occurrenceRoots) &&
            (IsOccurrenceField(context.Value) ||
                (context.Value == SemanticEventContextValueKind.EventSourceIdentity && _occurrenceRoots && expectedRoot == SemanticExpressionRootKind.Event && context.Type.Kind != SemanticTypeReferenceKind.CompositeType)) &&
            IsRequiredScalar(context.Type);

        bool IsOccurrenceField(SemanticEventContextValueKind value) =>
            value is SemanticEventContextValueKind.Occurred or SemanticEventContextValueKind.CausedBySubject or
                SemanticEventContextValueKind.CausedByName or SemanticEventContextValueKind.CausedByUserName;

        bool IsCompatibleOccurrencePrimitive(SemanticEventContextValueKind value, SemanticPrimitiveType primitive) =>
            value == SemanticEventContextValueKind.EventSourceIdentity ||
            (value == SemanticEventContextValueKind.Occurred
                ? primitive == SemanticPrimitiveType.DateTime
                : primitive is SemanticPrimitiveType.Text or SemanticPrimitiveType.Uuid);

        SemanticTypeReference ResolveResolvedExpression(
            SemanticResolvedExpression resolved,
            SemanticExpressionRootKind expectedRoot,
            Dictionary<SemanticId, SemanticProperty> properties)
        {
            ValidateEnum(resolved.Root, SemanticExpressionRootKind.Unknown, "expression root");
            ValidateEnum(resolved.Source, SemanticExpressionSourceKind.Unknown, "expression source");
            if (resolved.Root != expectedRoot || !resolved.Target.IsSet)
            {
                throw new InvalidSemanticContract("A resolved expression uses the wrong root or a default target identity.");
            }

            return resolved.Source switch
            {
                SemanticExpressionSourceKind.Property when properties.TryGetValue(resolved.Target, out var property) => property.Type,
                _ => throw new InvalidSemanticContract($"Resolved expression target '{resolved.Target}' is unresolved in its root scope.")
            };
        }

        void ValidateValue(SemanticValue value, SemanticTypeReference target, string description, bool routeInput = false)
        {
            _valueValidator.Validate(value, target, description);
            if (!routeInput) UsesExactNumberLiterals = UsesExactNumberLiterals || ContainsExactNumberLiteral(value);
        }

        void ValidateValueVariant(SemanticValue value)
        {
            _valueValidator.ValidateVariant(value);
            UsesExactNumberLiterals = UsesExactNumberLiterals || ContainsExactNumberLiteral(value);
        }

        SemanticTypeReference? TypeOf(SemanticValue value) => _valueValidator.TypeOf(value);
    }
}
