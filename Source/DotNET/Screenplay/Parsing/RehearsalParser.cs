// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses top-level <c>rehearsal</c> declarations: a name, an optional description, the <c>available</c>, <c>authorize</c>
/// and <c>overrides</c> lines deciding who may use it, and the <c>grants</c> and <c>suspends</c> lines of its availability preset.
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

        var body = new Body(name);
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            ParseBodyLine(context, line, body);
        }

        return match.Success
            ? new RehearsalSyntax(name, body.Grants, body.Suspends, header.Location)
            {
                Description = body.Description,
                Available = body.Available,
                Authorize = body.Authorize,
                Overrides = body.Overrides
            }
            : null;
    }

    static void ParseBodyLine(ParserContext context, SourceLine line, Body body)
    {
        switch (LineText.FirstWord(line.Content))
        {
            case "description":
                body.Description = DescriptionParser.Parse(context, line, body.Description, $"Rehearsal '{body.Name}'");
                break;
            case "available":
                AvailabilityParser.AddGate(context, line, body.Available);
                break;
            case "authorize":
                body.Authorize = ParseSingle(context, line, body.Authorize, () => ParseAuthorize(context, line, $"rehearsal '{body.Name}'"));
                break;
            case "overrides":
                body.Overrides = ParseSingle(context, line, body.Overrides, () => ParseOverrides(context, line, body.Name));
                break;
            case "grants":
                if (ParseLine(context, line, GrantsRegex(), "grants <Audience>") is { } audience) body.Grants.Add(new(audience, line.Location));
                break;
            case "suspends":
                if (ParseLine(context, line, SuspendsRegex(), "suspends <Module>[/<Feature>[/<Slice>]]") is { } path) body.Suspends.Add(new(path, line.Location));
                break;
            default:
                context.Error(DiagnosticCodes.InvalidRehearsalDeclaration, $"Unexpected '{LineText.FirstWord(line.Content)}' in rehearsal '{body.Name}' - expected description, available, authorize, overrides, grants or suspends", line.Location);
                context.SkipBlock(line.Indent);
                break;
        }
    }

    static T? ParseSingle<T>(ParserContext context, SourceLine line, T? previous, Func<T?> parse)
        where T : class
    {
        if (previous is null) return parse();
        context.Error(DiagnosticCodes.InvalidRehearsalDeclaration, $"A rehearsal has one '{LineText.FirstWord(line.Content)}' line", line.Location);
        context.SkipBlock(line.Indent);
        return previous;
    }

    static AuthorizeSyntax? ParseAuthorize(ParserContext context, SourceLine line, string owner)
    {
        var authorize = AuthorizeParser.Parse(context, line);
        if (authorize is null or { Requirement: PolicyReferenceSyntax, Mappings: null }) return authorize;
        context.Error(DiagnosticCodes.InvalidRehearsalDeclaration, $"The 'authorize' of {owner} names one declared policy - write 'authorize <Policy>'", line.Location);
        return null;
    }

    static RehearsalOverridesSyntax? ParseOverrides(ParserContext context, SourceLine line, string name)
    {
        var match = OverridesRegex().Match(line.Content);
        var permission = match.Success ? Enum.Parse<RehearsalOverridePermission>(match.Groups[1].Value, ignoreCase: true) : default;
        var available = match.Success ? AvailabilityParser.ParseAudiences(context, match.Groups[2].Value, line.Location) : null;
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidRehearsalDeclaration, $"Invalid '{line.Content}' - expected 'overrides narrow|widen for <Audience> [and|or <Audience> ...]'", line.Location);
        }

        AuthorizeSyntax? authorize = null;
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (LineText.FirstWord(child.Content) == "authorize")
            {
                authorize = ParseSingle(context, child, authorize, () => ParseAuthorize(context, child, $"the overrides of rehearsal '{name}'"));
                continue;
            }

            context.Error(DiagnosticCodes.InvalidRehearsalDeclaration, $"Unexpected '{LineText.FirstWord(child.Content)}' under the overrides of rehearsal '{name}' - expected authorize", child.Location);
            context.SkipBlock(child.Indent);
        }

        return available is null ? null : new RehearsalOverridesSyntax(permission, available, line.Location) { Authorize = authorize };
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

    [GeneratedRegex(@"^overrides\s+(narrow|widen)\s+for(?:\s+(.*))?$", RegexOptions.NonBacktracking)]
    private static partial Regex OverridesRegex();

    sealed class Body(string name)
    {
        public string Name { get; } = name;

        public string? Description { get; set; }

        public List<AvailableSyntax> Available { get; } = [];

        public AuthorizeSyntax? Authorize { get; set; }

        public RehearsalOverridesSyntax? Overrides { get; set; }

        public List<RehearsalGrantSyntax> Grants { get; } = [];

        public List<RehearsalSuspensionSyntax> Suspends { get; } = [];
    }
}
