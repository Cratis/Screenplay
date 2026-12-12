// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class WorkflowParser
{
    static readonly HashSet<string> _triggerKeywords = new(StringComparer.Ordinal) { "on", "when", "every", "at", "manual" };

    static WorkflowNodeSyntax? ParseTrigger(ParserContext context, SourceLine line, int ordinal)
    {
        var match = TriggerRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Invalid trigger '{line.Content}' - expected 'trigger [<Name>] on <Event>', 'when <StateMachine> enters <State>', 'every <n> <unit>', 'at <HH:mm>' or 'manual'.", line.Location);
            return null;
        }

        var fallbackName = ordinal == 1 ? "Trigger" : $"Trigger{ordinal.ToString(CultureInfo.InvariantCulture)}";
        var named = match.Groups[1].Success && !_triggerKeywords.Contains(match.Groups[1].Value);
        var name = named ? match.Groups[1].Value : fallbackName;
        var rest = named ? match.Groups[2].Value : line.Content["trigger".Length..].TrimStart();
        return ParseTriggerSource(context, line, name, rest);
    }

    static WorkflowNodeSyntax? ParseTriggerSource(ParserContext context, SourceLine line, string name, string rest)
    {
        var location = line.Location;
        if (rest == "manual") return new(WorkflowNodeKind.Trigger, name, [], location) { TriggerKind = WorkflowTriggerKind.Manual };
        if (OnEventRegex().Match(rest) is { Success: true } onEvent) return new(WorkflowNodeKind.Trigger, name, [], location) { TriggerKind = WorkflowTriggerKind.Event, Event = onEvent.Groups[1].Value };
        if (EntersRegex().Match(rest) is { Success: true } enters) return new(WorkflowNodeKind.Trigger, name, [], location) { TriggerKind = WorkflowTriggerKind.StateEntered, StateMachine = enters.Groups[1].Value, State = enters.Groups[2].Value };
        if (rest.StartsWith("every ", StringComparison.Ordinal) || rest.StartsWith("at ", StringComparison.Ordinal))
        {
            return TriggerParser.ParseSource(context, line with { Content = rest }) is { } schedule
                ? new(WorkflowNodeKind.Trigger, name, [], location) { TriggerKind = WorkflowTriggerKind.Schedule, Schedule = schedule }
                : null;
        }

        context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Invalid trigger '{line.Content}' - expected 'on <Event>', 'when <StateMachine> enters <State>', 'every <n> <unit>', 'at <HH:mm>' or 'manual'.", location);
        return null;
    }

    [GeneratedRegex(@"^trigger\s+(?:([A-Za-z_]\w*)\s+)?(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex TriggerRegex();

    [GeneratedRegex(@"^on\s+([A-Za-z_][\w.]*)$", RegexOptions.NonBacktracking)]
    private static partial Regex OnEventRegex();

    [GeneratedRegex(@"^when\s+([A-Za-z_]\w*)\s+enters\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex EntersRegex();
}
