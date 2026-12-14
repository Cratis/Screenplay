// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>Parses top-level group declarations with an optional single-line description.</summary>
internal static partial class GroupParser
{
    /// <summary>Parses a group from its already consumed header line.</summary>
    /// <param name="context">The parser context.</param>
    /// <param name="header">The consumed header line.</param>
    /// <returns>The group, or <see langword="null"/> when the header is invalid.</returns>
    internal static GroupSyntax? Parse(ParserContext context, SourceLine header)
    {
        var match = HeaderRegex().Match(header.Content);
        var name = match.Groups[1].Value;
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidGroupDeclaration, $"Invalid group declaration '{header.Content}' - expected 'group <Name>', where a name starts with a letter or underscore followed by letters, digits, '_', '.', ':' or '-'", header.Location);
        }

        string? description = null;
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            description = ParseDescription(context, line, name, description);
        }

        return match.Success ? new GroupSyntax(name, header.Location) { Description = description } : null;
    }

    static string? ParseDescription(ParserContext context, SourceLine line, string name, string? previous)
    {
        var match = DescriptionRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidGroupDeclaration, $"Unexpected '{line.Content}' in group '{name}' - expected 'description \"<text>\"'", line.Location);
            context.SkipBlock(line.Indent);
            return previous;
        }

        if (previous is not null)
        {
            context.Error(DiagnosticCodes.InvalidGroupDeclaration, $"Group '{name}' already declares a description - at most one is allowed", line.Location);
        }

        if (context.TryPeekChild(line.Indent, out var child))
        {
            context.Error(DiagnosticCodes.InvalidGroupDeclaration, "A group's description is written on one line", child.Location);
            context.SkipBlock(line.Indent);
        }

        return previous ?? StringLiteral.Unescape(match.Groups[1].Value);
    }

    [GeneratedRegex(@"^group\s+([A-Za-z_][A-Za-z0-9_.:\-]*)$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^description\s+""(" + StringLiteral.BodyPattern + @")""$", RegexOptions.NonBacktracking)]
    private static partial Regex DescriptionRegex();
}
