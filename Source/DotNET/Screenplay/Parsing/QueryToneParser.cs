// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

internal static partial class QueryToneParser
{
    internal static QueryToneSyntax? Parse(ParserContext context, SourceLine line)
    {
        var header = Header().Match(line.Content);
        if (!header.Success)
        {
            Invalid(context, line, "Expected 'tone <name>'");
            context.SkipBlock(line.Indent);
            return null;
        }

        var cases = new List<QueryToneCaseSyntax>();
        var labels = new Dictionary<string, QueryTone>(StringComparer.Ordinal);
        var diagnosticsBefore = context.Diagnostics.Count;
        QueryToneCaseSyntax? otherwise = null;
        while (context.TryPeekChild(line.Indent, out var child) && otherwise is null)
        {
            context.Reader.TakeSignificant();
            var @case = ReadChild(context, child, labels);
            if (@case is null) continue;
            if (@case.Condition is null) otherwise = @case;
            else cases.Add(@case);
        }

        while (context.TryPeekChild(line.Indent, out var afterFallback))
        {
            context.Reader.TakeSignificant();
            Invalid(context, afterFallback, "The 'otherwise' tone must be last and appear only once");
            context.SkipBlock(afterFallback.Indent);
        }

        if (cases.Count == 0 && context.Diagnostics.Count == diagnosticsBefore)
        {
            Invalid(context, line, "A query tone requires at least one case with 'when'");
        }

        return new(header.Groups[1].Value, cases, otherwise, line.Location);
    }

    internal static void Duplicate(ParserContext context, SourceLine line)
    {
        Invalid(context, line, "A query admits only one 'tone' block");
        context.SkipBlock(line.Indent);
    }

    static QueryToneCaseSyntax? ReadChild(ParserContext context, SourceLine line, Dictionary<string, QueryTone> labels)
    {
        var @case = ParseCase(context, line);
        var accepted = @case is not null && RememberLabel(context, line, @case, labels);
        RejectNestedBody(context, line);
        return accepted ? @case : null;
    }

    static bool RememberLabel(ParserContext context, SourceLine line, QueryToneCaseSyntax @case, Dictionary<string, QueryTone> labels)
    {
        if (labels.TryGetValue(@case.Label, out var previous) && previous != @case.Tone)
        {
            Invalid(context, line, $"Status label '{@case.Label}' cannot represent different tones");
            return false;
        }
        labels[@case.Label] = @case.Tone;
        return true;
    }

    static void RejectNestedBody(ParserContext context, SourceLine line)
    {
        if (!context.TryPeekChild(line.Indent, out var nested)) return;
        Invalid(context, nested, "A query tone case cannot have a body");
        context.SkipBlock(line.Indent);
    }

    static QueryToneCaseSyntax? ParseCase(ParserContext context, SourceLine line)
    {
        var match = Case().Match(line.Content);
        var fallback = match.Groups[1].Success;
        var when = match.Groups[5];
        if (!match.Success || fallback == when.Success)
        {
            Invalid(context, line, "Expected '<tone> <label> when <condition>' or 'otherwise <tone> <label>'; use success, warning or danger (Scene), corresponding to positive, caution or critical (Components)");
            return null;
        }

        if (match.Groups[4].Success)
        {
            context.Error(DiagnosticCodes.LocalizedQueryToneLabelUnsupported, "Tone words must be literal text in ESM v63; localised tone words are not yet supported", line.Location);
            return null;
        }

        var label = StringLiteral.Unescape(match.Groups[3].Value);
        if (string.IsNullOrWhiteSpace(label))
        {
            Invalid(context, line, "A tone case requires visible status words");
            return null;
        }

        var tone = match.Groups[2].Value switch
        {
            "success" => QueryTone.Success,
            "warning" => QueryTone.Warning,
            _ => QueryTone.Danger
        };
        if (fallback) return new(tone, label, null, line.Location);
        var condition = ParseCaseCondition(context, line, when.Value);
        return condition is null ? null : new(tone, label, condition, line.Location);
    }

    static ConditionSyntax? ParseCaseCondition(ParserContext context, SourceLine line, string text)
    {
        var temporary = ParserContext.ForDiagnostics();
        temporary.SourceOptions = context.SourceOptions;
        temporary.DeferIdentityValidation = true;
        var condition = ConditionParser.Parse(temporary, text, line.Location, strict: true);
        if (condition is not null && temporary.Diagnostics.Count == 0) return condition;

        Invalid(context, line, "Expected a comparison over the query's row in the tone case");
        return null;
    }

    static void Invalid(ParserContext context, SourceLine line, string message) => context.Error(DiagnosticCodes.InvalidQueryTone, message, line.Location);

    [GeneratedRegex(@"^tone\s+([a-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex Header();

    [GeneratedRegex("^(?:(otherwise)\\s+)?(success|warning|danger)\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\$strings\\.\\w+(?:\\.\\w+)*))(?:\\s+when\\s+(.+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex Case();
}
