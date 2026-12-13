// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses <c>workflow</c> declarations: the subject read model and a graph of named nodes with their outlets.
/// </summary>
/// <remarks>
/// The node words are contextual. They are recognized only on the lines directly inside a <c>workflow</c>, never at
/// document level, so <c>trigger</c> (a top-level construct) and <c>join</c> (a projection keyword) keep their meaning elsewhere.
/// </remarks>
internal static partial class WorkflowParser
{
    internal static WorkflowSyntax Parse(ParserContext context, SourceLine header)
    {
        var match = HeaderRegex().Match(header.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Invalid workflow declaration '{header.Content}' - expected 'workflow <Name>'.", header.Location);
            context.SkipBlock(header.Indent);
            return new(LineText.FirstWord(header.Content), string.Empty, [], header.Location);
        }

        return ParseBody(context, header, match.Groups[1].Value);
    }

    static WorkflowSyntax ParseBody(ParserContext context, SourceLine header, string name)
    {
        var directives = new WorkflowDirectives(name);
        var nodes = new List<WorkflowNodeSyntax>();
        var triggers = 0;
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            var keyword = LineText.FirstWord(line.Content);
            if (directives.TryParse(context, line, keyword)) continue;
            var node = keyword == "trigger" ? ParseTrigger(context, line, ++triggers) : ReadNode(context, line, keyword, name);
            if (node is null)
            {
                context.SkipBlock(line.Indent);
                continue;
            }

            nodes.Add(ParseNodeBody(context, line, node));
        }

        if (directives.Subject is null) context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Workflow '{name}' must name its subject: 'for <ReadModel>'.", header.Location);
        ReportDuplicateNodes(context, nodes, name);
        return new(name, directives.Subject ?? string.Empty, nodes, header.Location)
        {
            Description = directives.Description,
            Specifications = directives.Specifications,
            DirectiveLocations = directives.Locations
        };
    }

    static void ReportDuplicateNodes(ParserContext context, List<WorkflowNodeSyntax> nodes, string name)
    {
        foreach (var duplicate in nodes.GroupBy(node => node.Name, StringComparer.Ordinal).SelectMany(group => group.Skip(1)))
        {
            context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Workflow '{name}' declares node '{duplicate.Name}' more than once.", duplicate.Location);
        }
    }

    [GeneratedRegex(@"^workflow\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^for\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex ForRegex();

    sealed class WorkflowDirectives(string name)
    {
        internal string? Description { get; private set; }

        internal string? Subject { get; private set; }

        internal List<LifecycleSpecificationSyntax> Specifications { get; } = [];

        internal Dictionary<string, SourceLocation> Locations { get; } = [];

        internal bool TryParse(ParserContext context, SourceLine line, string keyword)
        {
            switch (keyword)
            {
                case "description":
                    Description = DescriptionParser.Parse(context, line, Description, $"Workflow '{name}'", out _);
                    Locations.TryAdd("description", line.Location);
                    return true;
                case "specification":
                    Specifications.Add(SpecificationParser.ParseLifecycle(context, line, DiagnosticCodes.InvalidWorkflowDeclaration));
                    return true;
                case "for":
                    ParseSubject(context, line);
                    return true;
                default:
                    return false;
            }
        }

        void ParseSubject(ParserContext context, SourceLine line)
        {
            var subjectMatch = ForRegex().Match(line.Content);
            if (!subjectMatch.Success)
            {
                context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Invalid subject '{line.Content}' - expected 'for <ReadModel>'.", line.Location);
            }
            else if (Subject is not null)
            {
                context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Workflow '{name}' declares its subject more than once.", line.Location);
            }
            else
            {
                Subject = subjectMatch.Groups[1].Value;
                Locations["for"] = line.Location;
            }

            OperationParser.RejectChildren(context, line, DiagnosticCodes.InvalidWorkflowDeclaration, "A for line cannot have children.");
        }
    }
}
