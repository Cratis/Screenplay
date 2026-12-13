// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        static DiagnosticArguments MatchArguments(ValidationSubject subject, string pattern, int? offset)
        {
            var arguments = DiagnosticArguments.Empty.With("pattern", DiagnosticArgument.Text(pattern));
            if (subject.Owner is { } owner) arguments = arguments.With("subject", owner);
            if (subject.Property is { } property) arguments = arguments.With("property", DiagnosticArgument.Text(property));
            return offset is { } at ? arguments.With("offset", DiagnosticArgument.Index(at)) : arguments;
        }

        static bool IsEscapedPatternCharacter(string text, int offset, int end) =>
            text[offset] == '\\' && offset + 1 < end && "\\\"nrt".Contains(text[offset + 1], StringComparison.Ordinal);

        SemanticValidationRule? BindMatchRule(ValidationRuleSyntax rule, SemanticId property, ValidationSubject subject)
        {
            if (MatchPatternText(rule, subject) is not { } pattern)
            {
                return null;
            }

            var check = PortableMatchPattern.Check(pattern);
            if (check.Replacement is { } replacement)
            {
                Warning(DiagnosticCodes.DeprecatedStudioTextRulePattern, check.Description, rule.Location, MatchArguments(subject, pattern, null));
                return new(property, replacement.Kind, SemanticValue.Text(replacement.Value), rule.Message) { Severity = Severity(rule.Severity) };
            }

            var parsed = SemanticMatchPattern.Parse(pattern);
            if (!parsed.Accepted)
            {
                Error(
                    parsed.Invalid ? DiagnosticCodes.InvalidMatchPattern : DiagnosticCodes.PatternOutsidePortableMatchDialect,
                    $"Match pattern on {subject.Description}: {parsed.Description}",
                    MatchPatternLocation(rule, parsed.Offset),
                    MatchArguments(subject, pattern, parsed.Offset));
                return null;
            }

            if (MatchAmbiguity.Find(pattern) is { } ambiguity)
            {
                Warning(DiagnosticCodes.AmbiguousMatchPattern, ambiguity.Description, MatchPatternLocation(rule, ambiguity.Offset), MatchArguments(subject, pattern, ambiguity.Offset));
            }

            return new(property, SemanticValidationRuleKind.Matches, SemanticValue.Text(pattern), rule.Message) { Severity = Severity(rule.Severity) };
        }

        string? MatchPatternText(ValidationRuleSyntax rule, ValidationSubject subject)
        {
            switch (rule.Value)
            {
                case LiteralExpressionSyntax { Value: string text }:
                    return text;
                case PathExpressionSyntax { Path: "email" }:
                    return SemanticMatchPattern.Email;
                case PathExpressionSyntax path:
                    Error(DiagnosticCodes.UnknownMatchPattern, $"Named match pattern '{path.Path}' on {subject.Description} is not defined; use 'email' or a quoted ECMAScript regular expression.", rule.Location);
                    return null;
                default:
                    Error(DiagnosticCodes.InvalidSemanticBinding, $"The 'matches' operand on {subject.Description} must be a quoted ECMAScript regular expression or the named pattern 'email'.", rule.Location);
                    return null;
            }
        }

        SourceLocation MatchPatternLocation(ValidationRuleSyntax rule, int patternOffset)
        {
            if (DocumentAt(rule.Location) is not { } document) return rule.Location;
            var start = OffsetAt(document.Text, rule.Location);
            var end = document.Text.IndexOf('\n', start);
            if (end < 0) end = document.Text.Length;
            var quote = document.Text.IndexOf('"', start, end - start);
            if (quote < 0) return rule.Location;
            var offset = quote + 1;
            for (var decoded = 0; decoded < patternOffset && offset < end; decoded++, offset++)
            {
                if (IsEscapedPatternCharacter(document.Text, offset, end))
                {
                    offset++;
                }
            }

            return rule.Location with { Column = rule.Location.Column + (offset - start) };
        }
    }
}
