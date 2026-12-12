// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class WorkflowParser
{
    static WorkflowNodeSyntax? ParseAction(ParserContext context, SourceLine line)
    {
        var match = ActionRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Invalid action '{line.Content}' - expected 'action <Name> invokes <Command> [attempts <n>] [timeout <n> <unit>] [retry after <n> <unit>]'.", line.Location);
            return null;
        }

        if (match.Groups[2].Value == "sends") context.Warning(DiagnosticCodes.LegacyInlineCodeFence, "'action ... sends' is deprecated - use 'action <Name> invokes <Command>'.", line.Location);
        var options = new ActionOptions(context, line);
        foreach (Match option in ActionOptionRegex().Matches(match.Groups[4].Value)) options.Parse(option);
        return new(WorkflowNodeKind.Action, match.Groups[1].Value, [], line.Location)
        {
            Command = match.Groups[3].Value,
            Attempts = options.Attempts,
            Timeout = options.Timeout,
            RetryAfter = options.Retry,
            ExpiresAfter = options.Expiry
        };
    }

    [GeneratedRegex(@"^action\s+([A-Za-z_]\w*)\s+(sends|invokes)\s+([A-Za-z_]\w*(?:\.[A-Za-z_]\w*)?)((?:\s+(?:attempts\s+\d+|timeout\s+\d+\s+\w+|retry\s+after\s+\d+\s+\w+|expires\s+after\s+\d+\s+\w+))*)$", RegexOptions.NonBacktracking)]
    private static partial Regex ActionRegex();

    [GeneratedRegex(@"attempts\s+(\d+)|timeout\s+(\d+)\s+(\w+)|retry\s+after\s+(\d+)\s+(\w+)|expires\s+after\s+(\d+)\s+(\w+)", RegexOptions.NonBacktracking)]
    private static partial Regex ActionOptionRegex();

    sealed class ActionOptions(ParserContext context, SourceLine line)
    {
        internal int? Attempts { get; private set; }

        internal WorkflowDurationSyntax? Timeout { get; private set; }

        internal WorkflowDurationSyntax? Retry { get; private set; }

        internal WorkflowDurationSyntax? Expiry { get; private set; }

        internal void Parse(Match option)
        {
            if (option.Groups[1].Success) ParseAttempts(option.Groups[1].Value);
            else if (option.Groups[2].Success) Timeout = ParseDurationOption(Timeout, option.Groups[2], option.Groups[3], "timeout");
            else if (option.Groups[6].Success) Expiry = ParseDurationOption(Expiry, option.Groups[6], option.Groups[7], "expiry");
            else Retry = ParseDurationOption(Retry, option.Groups[4], option.Groups[5], "retry");
        }

        void ParseAttempts(string value)
        {
            if (Attempts is not null || PositiveCount(value) is not { } count)
            {
                InvalidOption("attempts");
                return;
            }

            Attempts = count;
        }

        WorkflowDurationSyntax? ParseDurationOption(WorkflowDurationSyntax? previous, Group amount, Group unit, string option)
        {
            if (previous is not null || Duration(context, amount.Value, unit.Value, line) is not { } parsed)
            {
                InvalidOption(option);
                return previous;
            }

            return parsed;
        }

        void InvalidOption(string option) => context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Invalid or repeated {option} in '{line.Content}'.", line.Location);
    }
}
