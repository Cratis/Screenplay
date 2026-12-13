// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class WorkflowParser
{
    static WorkflowNodeSyntax? ParseWait(ParserContext context, SourceLine line)
    {
        var match = WaitRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Invalid wait '{line.Content}' - expected 'wait <Name> for <Event> [expires after <n> <unit>]' or 'wait <Name> for <n> <unit>'.", line.Location);
            return null;
        }

        var name = match.Groups[1].Value;
        if (match.Groups[2].Success)
        {
            return Duration(context, match.Groups[2].Value, match.Groups[3].Value, line) is { } duration
                ? new(WorkflowNodeKind.Wait, name, [], line.Location) { Duration = duration }
                : null;
        }

        WorkflowDurationSyntax? expires = null;
        if (match.Groups[5].Success && (expires = Duration(context, match.Groups[5].Value, match.Groups[6].Value, line)) is null) return null;
        return new(WorkflowNodeKind.Wait, name, [], line.Location) { Event = match.Groups[4].Value, ExpiresAfter = expires };
    }

    static WorkflowNodeSyntax? ParseApproval(ParserContext context, SourceLine line)
    {
        var match = ApprovalRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Invalid approval '{line.Content}' - expected 'approval <Name> by <Persona or Policy> [via <System>.<Ability>] [expires after <n> <unit>]'.", line.Location);
            return null;
        }

        WorkflowDurationSyntax? expires = null;
        if (match.Groups[4].Success && (expires = Duration(context, match.Groups[4].Value, match.Groups[5].Value, line)) is null) return null;
        return new(WorkflowNodeKind.Approval, match.Groups[1].Value, [], line.Location) { By = match.Groups[2].Value, Via = match.Groups[3].Success ? match.Groups[3].Value : null, ExpiresAfter = expires };
    }

    static WorkflowDurationSyntax? Duration(ParserContext context, string amount, string unit, SourceLine line)
    {
        if (PositiveCount(amount) is not { } count)
        {
            context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Invalid duration '{amount} {unit}' in '{line.Content}' - an amount is at least 1.", line.Location);
            return null;
        }

        var parsed = unit.TrimEnd('s') switch
        {
            "second" => IntervalUnit.Seconds,
            "minute" => IntervalUnit.Minutes,
            "hour" => IntervalUnit.Hours,
            _ => IntervalUnit.Days
        };
        return new(count, parsed, line.Location);
    }

    static int? PositiveCount(string value) =>
        int.TryParse(value, CultureInfo.InvariantCulture, out var count) && count >= 1 ? count : null;

    [GeneratedRegex(@"^wait\s+([A-Za-z_]\w*)\s+for\s+(?:(\d+)\s+(seconds?|minutes?|hours?|days?)|([A-Za-z_][\w.]*)(?:\s+expires\s+after\s+(\d+)\s+(seconds?|minutes?|hours?|days?))?)$", RegexOptions.NonBacktracking)]
    private static partial Regex WaitRegex();

    [GeneratedRegex(@"^approval\s+([A-Za-z_]\w*)\s+by\s+([A-Za-z_]\w*)(?:\s+via\s+([A-Za-z_]\w*\.[A-Za-z_]\w*))?(?:\s+expires\s+after\s+(\d+)\s+(seconds?|minutes?|hours?|days?))?$", RegexOptions.NonBacktracking)]
    private static partial Regex ApprovalRegex();
}
