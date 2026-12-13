// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses top-level <c>role</c> declarations: a name, an optional description, the <c>carries</c> lines naming the
/// roles it carries and an optional <c>operator only</c> line.
/// </summary>
internal static partial class RoleParser
{
    /// <summary>
    /// Gets whether a role name belongs to another system: it is written <c>prefix:name</c>, such as
    /// <c>cratis-identity:access-administrator</c>.
    /// </summary>
    /// <param name="name">The role name.</param>
    /// <returns><see langword="true"/> when the name has a non-empty prefix and name around a colon.</returns>
    internal static bool IsExternal(string name)
    {
        var colon = name.IndexOf(':', StringComparison.Ordinal);
        return colon > 0 && colon < name.Length - 1;
    }

    /// <summary>
    /// Parses a <c>role</c> declaration from its already consumed header line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="header">The consumed <see cref="SourceLine"/> holding the header.</param>
    /// <returns>The parsed <see cref="RoleSyntax"/>, or <see langword="null"/> when the header names no role.</returns>
    internal static RoleSyntax? Parse(ParserContext context, SourceLine header)
    {
        var match = HeaderRegex().Match(header.Content);
        if (!match.Success) context.Error(DiagnosticCodes.InvalidRoleDeclaration, $"Invalid role declaration '{header.Content}' - expected 'role <Name>', where a name starts with a letter or underscore followed by letters, digits, '_', '.', ':' or '-'", header.Location);
        var name = match.Success ? match.Groups[1].Value : string.Empty;

        string? description = null;
        var operatorOnly = false;
        var carries = new List<RoleCarriesSyntax>();
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            switch (LineText.FirstWord(line.Content))
            {
                case "description":
                    description = DescriptionParser.Parse(context, line, description, $"Role '{name}'");
                    break;
                case "carries":
                    if (ParseCarries(context, line) is { } carried) carries.Add(new(carried, line.Location));
                    break;
                case "operator":
                    operatorOnly = ParseOperatorOnly(context, line, name, operatorOnly);
                    break;
                default:
                    context.Error(DiagnosticCodes.InvalidRoleDeclaration, $"Unexpected '{LineText.FirstWord(line.Content)}' in role '{name}' - expected description, carries or operator only", line.Location);
                    context.SkipBlock(line.Indent);
                    break;
            }
        }

        return match.Success ? new RoleSyntax(name, carries, header.Location) { Description = description, OperatorOnly = operatorOnly } : null;
    }

    static string? ParseCarries(ParserContext context, SourceLine line)
    {
        RejectChildren(context, line);
        var match = CarriesRegex().Match(line.Content);
        if (match.Success) return match.Groups[1].Value;
        context.Error(DiagnosticCodes.InvalidRoleDeclaration, $"Invalid '{line.Content}' - expected 'carries <Role>'", line.Location);
        return null;
    }

    static bool ParseOperatorOnly(ParserContext context, SourceLine line, string name, bool already)
    {
        RejectChildren(context, line);
        if (!OperatorOnlyRegex().IsMatch(line.Content))
        {
            context.Error(DiagnosticCodes.InvalidRoleDeclaration, $"Invalid '{line.Content}' - expected 'operator only'", line.Location);
            return already;
        }

        if (already) context.Error(DiagnosticCodes.InvalidRoleDeclaration, $"Role '{name}' says 'operator only' more than once", line.Location);
        return true;
    }

    static void RejectChildren(ParserContext context, SourceLine line)
    {
        if (!context.TryPeekChild(line.Indent, out var child)) return;
        context.Error(DiagnosticCodes.InvalidRoleDeclaration, $"A role's '{LineText.FirstWord(line.Content)}' line is written on one line", child.Location);
        context.SkipBlock(line.Indent);
    }

    [GeneratedRegex(@"^role\s+([A-Za-z_][A-Za-z0-9_.:\-]*)$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^carries\s+([A-Za-z_][A-Za-z0-9_.:\-]*)$", RegexOptions.NonBacktracking)]
    private static partial Regex CarriesRegex();

    [GeneratedRegex(@"^operator\s+only$", RegexOptions.NonBacktracking)]
    private static partial Regex OperatorOnlyRegex();
}
