// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class WorkflowParser
{
    static WorkflowNodeSyntax? ReadNode(ParserContext context, SourceLine line, string keyword, string workflow) => keyword switch
    {
        "action" => ParseAction(context, line),
        "decide" => ParseDecide(context, line),
        "wait" => ParseWait(context, line),
        "approval" => ParseApproval(context, line),
        "foreach" => ParseForEach(context, line),
        "join" => ParseJoin(context, line),
        "compute" => ParseCompute(context, line),
        _ => Unexpected(context, line, workflow)
    };

    static WorkflowNodeSyntax? ParseCompute(ParserContext context, SourceLine line)
    {
        var match = ComputeRegex().Match(line.Content);
        if (match.Success) return new(WorkflowNodeKind.Compute, match.Groups[1].Value, [], line.Location);
        context.Error(DiagnosticCodes.InvalidComputeDeclaration, $"Invalid compute '{line.Content}' - expected 'compute <Name>'.", line.Location);
        return null;
    }

    static WorkflowNodeSyntax? Unexpected(ParserContext context, SourceLine line, string workflow)
    {
        context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Unexpected '{line.Content}' in workflow '{workflow}' - expected for, description, specification or a node: trigger, action, compute, decide, wait, approval, foreach or join.", line.Location);
        return null;
    }

    static WorkflowNodeSyntax? ParseDecide(ParserContext context, SourceLine line)
    {
        var match = DecideRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Invalid decide '{line.Content}' - expected 'decide <Name> when <condition>'.", line.Location);
            return null;
        }

        var condition = ConditionParser.Parse(context, match.Groups[2].Value, line.Location);
        return condition is null ? null : new(WorkflowNodeKind.Decide, match.Groups[1].Value, [], line.Location) { Condition = condition };
    }

    static WorkflowNodeSyntax? ParseForEach(ParserContext context, SourceLine line)
    {
        var match = ForEachRegex().Match(line.Content);
        var count = PositiveCount(match.Groups[3].Value);
        if (!match.Success || InvalidOptionalCount(match.Groups[3], count))
        {
            context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Invalid foreach '{line.Content}' - expected 'foreach <Name> over <property> [parallel <n>]'.", line.Location);
            return null;
        }

        return new(WorkflowNodeKind.ForEach, match.Groups[1].Value, [], line.Location)
        {
            Items = match.Groups[2].Value,
            Parallel = count
        };
    }

    static WorkflowNodeSyntax? ParseJoin(ParserContext context, SourceLine line)
    {
        var match = JoinRegex().Match(line.Content);
        var count = PositiveCount(match.Groups[3].Value);
        if (!match.Success || InvalidOptionalCount(match.Groups[3], count))
        {
            context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Invalid join '{line.Content}' - expected 'join <Name> all', 'join <Name> any' or 'join <Name> at least <n>'.", line.Location);
            return null;
        }

        var mode = match.Groups[2].Value switch { "all" => WorkflowJoinMode.All, "any" => WorkflowJoinMode.Any, _ => WorkflowJoinMode.AtLeast };
        return new(WorkflowNodeKind.Join, match.Groups[1].Value, [], line.Location)
        {
            JoinMode = mode,
            JoinCount = count
        };
    }

    static bool InvalidOptionalCount(Group group, int? count) => group.Success && count is null;

    [GeneratedRegex(@"^compute\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex ComputeRegex();

    [GeneratedRegex(@"^decide\s+([A-Za-z_]\w*)\s+when\s+(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex DecideRegex();

    [GeneratedRegex(@"^foreach\s+([A-Za-z_]\w*)\s+over\s+([A-Za-z_][\w.]*)(?:\s+parallel\s+(\d+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex ForEachRegex();

    [GeneratedRegex(@"^join\s+([A-Za-z_]\w*)\s+(all|any|at\s+least\s+(\d+))$", RegexOptions.NonBacktracking)]
    private static partial Regex JoinRegex();
}
