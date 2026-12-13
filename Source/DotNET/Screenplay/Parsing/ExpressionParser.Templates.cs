// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Parsing;

internal static partial class ExpressionParser
{
    static TemplateExpressionSyntax ParseTemplate(ParserContext context, string text, SourceLocation location, bool projectionTemplate)
    {
        var parts = new List<TemplatePartSyntax>();
        if (!text.EndsWith('`') || text.Length < 2)
        {
            context.Error(DiagnosticCodes.UnterminatedTemplateExpression, "Unterminated template expression - expected a closing backtick", location);
            return new(parts, location);
        }

        var inner = text[1..^1];
        var textStart = 0;
        while (true)
        {
            var start = inner.IndexOf("${", textStart, StringComparison.Ordinal);
            if (start < 0)
            {
                break;
            }

            AppendTemplateText(parts, inner[textStart..start], location);
            var end = inner.IndexOf('}', start);
            var operand = inner[(start + 2)..(end == -1 ? inner.Length : end)];
            if (projectionTemplate && IsLiteralInterpolationOpener(inner, start, end, operand))
            {
                context.Error(DiagnosticCodes.LiteralTemplateInterpolationOpener, "A template cannot contain a literal '${' or escape a hole with a backslash. Use a plain string or read the literal text from a source property.", location);
                return new(parts, location);
            }

            if (end == -1)
            {
                context.Error(DiagnosticCodes.UnterminatedInterpolation, "Unterminated ${...} interpolation in template expression", location);
                return new(parts, location);
            }

            var expression = ParseProjectionExpression(context, operand, location, projectionTemplate);
            if (projectionTemplate && ReadsEventContextDateTime(expression))
            {
                ProjectionTemplateValidator.ReportDateTime(context, location);
            }

            parts.Add(new TemplateInterpolationSyntax(expression, location));
            textStart = end + 1;
        }

        AppendTemplateText(parts, inner[textStart..], location);
        return new(parts, location);
    }

    static bool IsLiteralInterpolationOpener(string inner, int start, int end, string operand) =>
        (start > 0 && inner[start - 1] == '\\') || operand.Contains("${", StringComparison.Ordinal) ||
        (end == -1 && string.IsNullOrWhiteSpace(operand));

    static bool ReadsEventContextDateTime(ExpressionSyntax expression) =>
        expression is EventContextExpressionSyntax eventContext &&
        EventContextCatalog.Resolve(eventContext.Path) is { IsKnown: true, Member.Type: var type } &&
        string.Equals(type, "DateTimeOffset", StringComparison.Ordinal);

    static void AppendTemplateText(List<TemplatePartSyntax> parts, string text, SourceLocation location)
    {
        if (text.Length > 0)
        {
            parts.Add(new TemplateTextSyntax(text, location));
        }
    }
}
