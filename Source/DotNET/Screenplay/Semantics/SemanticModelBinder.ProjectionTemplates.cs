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
        static SemanticProjectionValue? BindProjectionTemplateContext(string path)
        {
            var context = SemanticEventContextScalars.Resolve(path);
            return context.Kind switch
            {
                SemanticEventContextScalarKind.EventSource => SemanticProjectionValue.EventSourceIdentity,
                SemanticEventContextScalarKind.Scalar => SemanticProjectionValue.EventContext(context.Path),
                _ => null
            };
        }

        SemanticProjectionTemplate? BindProjectionTemplate(
            TemplateExpressionSyntax template,
            BoundEvent? @event,
            SemanticProperty target,
            SemanticProjectionOperation operation)
        {
            if (@event is null)
            {
                Error(DiagnosticCodes.ProjectionTemplateInEveryBlock, "An 'every' or 'all' projection block cannot use a template. Move the assignment to a 'from' or 'join' block with one source event.", template.Location);
                return null;
            }

            if (operation is not (SemanticProjectionOperation.Set or SemanticProjectionOperation.SetOnce) ||
                target.Type.IsCollection || TemplatePrimitive(target.Type) != SemanticPrimitiveType.Text)
            {
                Error(DiagnosticCodes.ProjectionTemplateTargetNotText, $"A projection template cannot map '{target.Name}' with '{operation}'. Assign a single text property with set or set once, or map a value from the event.", template.Location);
                return null;
            }

            var parts = ImmutableArray.CreateBuilder<SemanticProjectionTemplatePart>();
            foreach (var part in template.Parts)
            {
                switch (part)
                {
                    case TemplateTextSyntax text when !text.Text.Contains('`'):
                        parts.Add(new(text.Text, null));
                        break;
                    case TemplateInterpolationSyntax interpolation when BindProjectionTemplatePart(interpolation.Expression, @event) is { } value:
                        parts.Add(new(null, value));
                        break;
                    default:
                        Error(DiagnosticCodes.ProjectionTemplatePartNotAdmitted, "A projection template part must be text without backticks or read a scalar event property, '$eventSourceId', an admitted '$eventContext' path, or a '$causedBy' member. Store other derived values on the event.", part.Location);
                        return null;
                }
            }

            return new(parts.Count == 0 ? [new(string.Empty, null)] : parts.ToImmutable());
        }

        SemanticProjectionValue? BindProjectionTemplatePart(ExpressionSyntax expression, BoundEvent @event) => expression switch
        {
            PathExpressionSyntax path when ResolvePath(path.Path, @event.Properties) is { Property.Type: { IsCollection: false } type } resolved &&
                TemplatePrimitive(type) != SemanticPrimitiveType.Unknown => SemanticProjectionValue.EventProperty(resolved.Path),
            EventSourceIdExpressionSyntax => SemanticProjectionValue.EventSourceIdentity,
            EventContextExpressionSyntax context => BindProjectionTemplateContext(context.Path),
            CausedByExpressionSyntax { Property: { } member } => BindProjectionTemplateContext($"causedBy.{member}"),
            _ => null
        };

        SemanticPrimitiveType TemplatePrimitive(SemanticTypeReference type) => type.Kind switch
        {
            SemanticTypeReferenceKind.Primitive => type.Primitive,
            SemanticTypeReferenceKind.Concept when _boundConcepts.TryGetValue(type.Target, out var concept) => concept.Primitive,
            _ => SemanticPrimitiveType.Unknown
        };
    }
}
