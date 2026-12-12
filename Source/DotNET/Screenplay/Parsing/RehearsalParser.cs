// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses top-level <c>rehearsal</c> declarations: a name, an optional description, and the <c>grants</c> and
/// <c>suspends</c> lines of its availability preset.
/// </summary>
internal static partial class RehearsalParser
{
    /// <summary>
    /// The names a rehearsal can never have: production is the absence of a rehearsal.
    /// </summary>
    internal static readonly IReadOnlySet<string> ReservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Production", "Main" };

    /// <summary>
    /// Gets whether a name is a valid rehearsal name: a letter followed by up to 31 letters, digits or hyphens.
    /// </summary>
    /// <param name="name">The name to check.</param>
    /// <returns><see langword="true"/> when the name is valid.</returns>
    internal static bool IsValidName(string name) => NameRegex().IsMatch(name);

    /// <summary>
    /// Parses a <c>rehearsal</c> declaration from its already consumed header line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="header">The consumed <see cref="SourceLine"/> holding the header.</param>
    /// <returns>The parsed <see cref="RehearsalSyntax"/>, or <see langword="null"/> when the header names no rehearsal.</returns>
    internal static RehearsalSyntax? Parse(ParserContext context, SourceLine header)
    {
        var match = HeaderRegex().Match(header.Content);
        if (!match.Success) context.Error(DiagnosticCodes.InvalidRehearsalDeclaration, $"Invalid rehearsal declaration '{header.Content}' - expected 'rehearsal <Name>'", header.Location);
        var name = match.Success ? match.Groups[1].Value : string.Empty;
        if (match.Success) ValidateName(context, name, header.Location);

        string? description = null;
        var grants = new List<RehearsalGrantSyntax>();
        var suspends = new List<RehearsalSuspensionSyntax>();
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            switch (LineText.FirstWord(line.Content))
            {
                case "description":
                    description = DescriptionParser.Parse(context, line, description, $"Rehearsal '{name}'");
                    break;
                case "grants":
                    if (ParseLine(context, line, GrantsRegex(), "grants <Audience>") is { } audience) grants.Add(new(audience, line.Location));
                    break;
                case "suspends":
                    if (ParseLine(context, line, SuspendsRegex(), "suspends <Module>[/<Feature>[/<Slice>]]") is { } path) suspends.Add(new(path, line.Location));
                    break;
                default:
                    context.Error(DiagnosticCodes.InvalidRehearsalDeclaration, $"Unexpected '{LineText.FirstWord(line.Content)}' in rehearsal '{name}' - expected description, grants or suspends", line.Location);
                    context.SkipBlock(line.Indent);
                    break;
            }
        }

        return match.Success ? new RehearsalSyntax(name, grants, suspends, header.Location) { Description = description } : null;
    }

    static void ValidateName(ParserContext context, string name, SourceLocation location)
    {
        if (ReservedNames.Contains(name))
        {
            context.Error(DiagnosticCodes.ReservedRehearsalName, $"'{name}' cannot be a rehearsal - production is where no rehearsal is selected, so 'Production' and 'Main' are reserved", location);
        }
        else if (!IsValidName(name))
        {
            context.Error(DiagnosticCodes.InvalidRehearsalName, $"Invalid rehearsal name '{name}' - a rehearsal name starts with a letter followed by up to 31 letters, digits or hyphens", location);
        }
    }

    static string? ParseLine(ParserContext context, SourceLine line, Regex regex, string expected)
    {
        if (context.TryPeekChild(line.Indent, out var child))
        {
            context.Error(DiagnosticCodes.InvalidRehearsalDeclaration, $"A rehearsal's '{LineText.FirstWord(line.Content)}' line is written on one line", child.Location);
            context.SkipBlock(line.Indent);
        }

        var match = regex.Match(line.Content);
        if (match.Success) return match.Groups[1].Value;
        context.Error(DiagnosticCodes.InvalidRehearsalDeclaration, $"Invalid '{line.Content}' - expected '{expected}'", line.Location);
        return null;
    }

    [GeneratedRegex(@"^rehearsal\s+(\S+)$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9-]{0,31}$", RegexOptions.NonBacktracking)]
    private static partial Regex NameRegex();

    [GeneratedRegex(@"^grants\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex GrantsRegex();

    [GeneratedRegex(@"^suspends\s+([A-Za-z_]\w*(?:/[A-Za-z_]\w*)*)$", RegexOptions.NonBacktracking)]
    private static partial Regex SuspendsRegex();
}
