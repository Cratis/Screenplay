// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class SpecificationValueConsistencyValidator
{
    readonly struct AssignmentValidation(ConsistencyDeclarations declarations, ParserContext context)
    {
        public void Validate(ExpressionSyntax expression, TypeRefSyntax type, string path)
        {
            var assignment = new AssignmentType(type, declarations.TypeProperties(type.Name), declarations.Enumeration(type), declarations.IsPrimitive(type.Name));
            switch (expression)
            {
                case LiteralExpressionSyntax { Value: null } when type.IsOptional:
                    return;
                case ListExpressionSyntax list:
                    ValidateList(list, assignment, path);
                    break;
                case ObjectExpressionSyntax obj:
                    ValidateObject(obj, assignment, path);
                    break;
                default:
                    ValidateScalar(expression, assignment, path);
                    break;
            }
        }

        static bool IsAllowedEnumValue(object? value, TypeRefSyntax type, ConceptSyntax enumeration) =>
            (value is null && type.IsOptional) || (value is string member && enumeration.Values.Contains(member, StringComparer.Ordinal));

        void ValidateList(ListExpressionSyntax list, AssignmentType assignment, string path)
        {
            if (!assignment.Type.IsCollection)
            {
                if (assignment.Properties is not null || assignment.IsKnownScalar)
                {
                    ShapeError(list, path, "a scalar or object");
                }

                return;
            }

            var itemType = assignment.Type with { IsCollection = false, IsOptional = false };
            foreach (var item in list.Items)
            {
                Validate(item, itemType, path);
            }
        }

        void ValidateObject(ObjectExpressionSyntax obj, AssignmentType assignment, string path)
        {
            if (assignment.Type.IsCollection)
            {
                ShapeError(obj, path, "a list");
                return;
            }

            if (assignment.Properties is not { } properties)
            {
                if (assignment.IsKnownScalar)
                {
                    ShapeError(obj, path, "a scalar");
                }

                return;
            }

            foreach (var item in obj.Members)
            {
                var property = declarations.Property(properties, item.Name, out var missing);
                if (property is not null)
                {
                    Validate(item.Value, property.Type, $"{path}.{item.Name}");
                }
                else if (missing)
                {
                    context.Error(DiagnosticCodes.UnknownStructuredValueMember, $"Unknown property '{item.Name}' in structured value for '{assignment.Type.Name}'", item.Location);
                }
            }
        }

        void ValidateScalar(ExpressionSyntax expression, AssignmentType assignment, string path)
        {
            if (assignment.Type.IsCollection && expression is LiteralExpressionSyntax)
            {
                ShapeError(expression, path, "a list");
                return;
            }

            if (assignment.Properties is not null && expression is LiteralExpressionSyntax)
            {
                ShapeError(expression, path, "an object");
                return;
            }

            if (assignment.Enumeration is { } enumeration &&
                TryValue(expression, assignment.Type, declarations, out var value) &&
                !IsAllowedEnumValue(value, assignment.Type, enumeration))
            {
                context.Error(
                    DiagnosticCodes.UnknownSpecificationEnumMember,
                    $"Value '{value ?? "null"}' for '{path}' is not a declared member of enum '{enumeration.Name}'",
                    expression.Location);
            }
        }

        void ShapeError(ExpressionSyntax expression, string path, string expected) =>
            context.Error(DiagnosticCodes.IncompatibleStructuredValue, $"Value for '{path}' must be {expected}", expression.Location);
    }

    readonly record struct AssignmentType(TypeRefSyntax Type, IEnumerable<PropertySyntax>? Properties, ConceptSyntax? Enumeration, bool IsPrimitive)
    {
        public bool IsKnownScalar => Enumeration is not null || IsPrimitive;
    }
}
