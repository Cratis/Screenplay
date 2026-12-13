// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class WorkflowParser
{
    static WorkflowNodeSyntax ParseNodeBody(ParserContext context, SourceLine header, WorkflowNodeSyntax node)
    {
        var edges = new List<WorkflowEdgeSyntax>();
        var mappings = new List<PropertyMappingSyntax>();
        var returns = new List<PropertySyntax>();
        var compute = new ComputeBody(returns);
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            if (node.NodeKind == WorkflowNodeKind.Compute && compute.TryParse(context, header, line)) continue;
            if (ParseMapping(context, line, node.NodeKind, mappings)) continue;

            if (ParseEdge(context, line) is { } edge) edges.Add(edge);
        }

        return node with { Edges = edges, Mappings = mappings, Returns = returns, File = compute.File, Code = compute.Code };
    }

    static bool ParseMapping(ParserContext context, SourceLine line, WorkflowNodeKind kind, List<PropertyMappingSyntax> mappings)
    {
        if (kind != WorkflowNodeKind.Action || line.Content.Contains("->", StringComparison.Ordinal)) return false;
        var mapping = MappingLineRegex().Match(line.Content);
        if (!mapping.Success) return false;
        mappings.Add(ExpressionParser.ParseMapping(context, LineText.Unescape(mapping.Groups[1].Value), mapping.Groups[2], line));
        return true;
    }

    static WorkflowEdgeSyntax? ParseEdge(ParserContext context, SourceLine line)
    {
        if (ReadEdge(line) is not { } edge)
        {
            context.Error(DiagnosticCodes.InvalidWorkflowDeclaration, $"Invalid edge '{line.Content}' - expected '<outlet> -> <Node>'.", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        OperationParser.RejectChildren(context, line, DiagnosticCodes.InvalidWorkflowDeclaration, "An edge cannot have children.");
        return edge;
    }

    static WorkflowEdgeSyntax? ReadEdge(SourceLine line)
    {
        var shorthand = ShorthandEdgeRegex().Match(line.Content);
        var edge = EdgeRegex().Match(line.Content);
        if (shorthand.Success) return new("next", shorthand.Groups[1].Value, line.Location);
        if (!edge.Success) return null;
        return new(edge.Groups[1].Success ? edge.Groups[1].Value : edge.Groups[2].Value, edge.Groups[3].Success ? edge.Groups[3].Value : string.Empty, line.Location);
    }

    [GeneratedRegex(@"^->\s*([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex ShorthandEdgeRegex();

    [GeneratedRegex("^(?:\"([^\"]+)\"|([A-Za-z_]\\w*))(?:\\s*->\\s*([A-Za-z_]\\w*))?$", RegexOptions.NonBacktracking)]
    private static partial Regex EdgeRegex();

    [GeneratedRegex(@"^(@?[\w.]+)\s*=(?:\s+(?<2>.+)|(?<2>[^=>\n].*))$", RegexOptions.NonBacktracking)]
    private static partial Regex MappingLineRegex();
}
