// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses <c>constraint</c> declarations.
/// </summary>
internal static partial class ConstraintParser
{
    /// <summary>
    /// Parses a constraint from its already consumed header line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="header">The consumed <see cref="SourceLine"/> holding the <c>constraint</c> header.</param>
    /// <returns>The parsed <see cref="ConstraintSyntax"/>.</returns>
    public static ConstraintSyntax Parse(ParserContext context, SourceLine header)
    {
        var name = HeaderRegex().Match(header.Content) is { Success: true } match
            ? match.Groups[1].Value
            : ReportInvalidHeader(context, header);

        var rules = new List<ConstraintSyntax>();
        var releases = new List<string>();
        var releaseLocations = new List<SourceLocation>();
        var directiveLocations = new Dictionary<string, SourceLocation> { ["header"] = header.Location };
        string? message = null;
        string? description = null;
        var ignoreCasing = false;
        var buffers = new Dictionary<string, IntervalBuffer>();
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            if (DescriptionParser.TryParse(context, line, ref description, $"Constraint '{name}'", directiveLocations)) continue;
            if (ReleaseRegex().Match(line.Content) is { Success: true } release)
            {
                var releaseName = release.Groups[1].Value;
                if (releases.Contains(releaseName))
                {
                    context.Error(DiagnosticCodes.DuplicateConstraintBody, $"Constraint '{name}' already releases with event '{releaseName}'", line.Location);
                }
                else
                {
                    releases.Add(releaseName);
                    releaseLocations.Add(line.Location);
                }

                continue;
            }

            if (MessageRegex().Match(line.Content) is { Success: true } text)
            {
                if (message is not null)
                {
                    context.Error(DiagnosticCodes.DuplicateConstraintBody, $"Constraint '{name}' already has a message", line.Location);
                }
                else
                {
                    message = StringLiteral.Unescape(text.Groups[1].Value);
                    directiveLocations["message"] = line.Location;
                }

                continue;
            }

            if (line.Content == "ignore casing")
            {
                if (ignoreCasing)
                {
                    context.Error(DiagnosticCodes.DuplicateConstraintBody, $"Constraint '{name}' already ignores casing", line.Location);
                }

                if (!ignoreCasing)
                {
                    directiveLocations["ignore casing"] = line.Location;
                }

                ignoreCasing = true;
                continue;
            }

            if (LineText.FirstWord(line.Content) == "buffer")
            {
                ParseBuffer(context, name, line, buffers, directiveLocations);
                continue;
            }

            var parsed = ParseRule(context, name, line);
            if (parsed is null)
            {
                continue;
            }

            if (rules.Count > 0 && (parsed is FileConstraintSyntax || parsed.GetType() != rules[0].GetType()))
            {
                context.Error(DiagnosticCodes.DuplicateConstraintBody, $"Constraint '{name}' cannot mix constraint kinds", line.Location);
                continue;
            }

            var eventName = TargetOf(parsed);
            if (eventName is not null && rules.Exists(rule => TargetOf(rule) == eventName))
            {
                context.Error(DiagnosticCodes.DuplicateConstraintBody, $"Constraint '{name}' already targets event '{eventName}'", line.Location);
                continue;
            }

            rules.Add(parsed);
        }

        foreach (var release in releases.Where(release => rules.Exists(rule => TargetOf(rule) == release)))
        {
            context.Error(DiagnosticCodes.DuplicateConstraintBody, $"Constraint '{name}' cannot target and release event '{release}'", header.Location);
        }

        if (rules.Count == 0)
        {
            context.Error(DiagnosticCodes.ConstraintWithoutRule, $"Constraint '{name}' must declare 'unique ... on ...', 'unique event ...' or 'file ...'", header.Location);
            rules.Add(new UniqueEventConstraintSyntax(name, string.Empty, header.Location));
        }

        if (rules[0] is not IntervalConstraintSyntax)
        {
            foreach (var side in buffers.Keys)
            {
                context.Error(DiagnosticCodes.InvalidIntervalConstraint, $"Constraint '{name}' can only use 'buffer {side}' with 'no overlap'", directiveLocations[$"buffer {side}"]);
            }

            buffers.Clear();
        }

        if (rules[0] is FileConstraintSyntax && (releases.Count > 0 || message is not null || ignoreCasing))
        {
            context.Error(DiagnosticCodes.InvalidConstraintBody, $"File constraint '{name}' cannot have declarative options", header.Location);
        }

        for (var index = 0; index < releases.Count; index++)
        {
            directiveLocations[DirectiveLocationKeys.ForValue("released by", releases, index)] = releaseLocations[index];
        }

        directiveLocations["rule"] = rules[0].Location;
        foreach (var location in rules[0].DirectiveLocations)
        {
            directiveLocations[location.Key] = location.Value;
        }

        return rules[0] with
        {
            Description = description,
            AdditionalRules = [.. rules.Skip(1)],
            ReleasedBy = releases,
            Message = message,
            BufferBefore = buffers.GetValueOrDefault("before"),
            BufferAfter = buffers.GetValueOrDefault("after"),
            IgnoreCasing = ignoreCasing,
            DirectiveLocations = directiveLocations
        };
    }

    [GeneratedRegex(@"^no\s+overlap\s+(?<start>[A-Za-z_]\w*)\s+(?:for\s+(?<length>[0-9]+|[A-Za-z_]\w*)\s+(?<unit>minutes?|hours?|days?)|until\s+(?<end>[A-Za-z_]\w*))\s+on\s+(?<event>[A-Z]\w*)(?:\s+per\s+(?<scope>[A-Za-z_]\w*(?:\s*,\s*[A-Za-z_]\w*)*))?$", RegexOptions.NonBacktracking)]
    internal static partial Regex IntervalRegex();

    static ConstraintSyntax? ParseRule(ParserContext context, string name, SourceLine line)
    {
        if (OverlapPrefixRegex().IsMatch(line.Content)) return ParseInterval(context, name, line);

        if (UniqueEventRegex().Match(line.Content) is { Success: true } uniqueEvent)
        {
            return new UniqueEventConstraintSyntax(name, uniqueEvent.Groups[1].Value, line.Location)
            {
                DirectiveLocations = new Dictionary<string, SourceLocation> { ["rule"] = line.Location }
            };
        }

        if (UniquePropertyRegex().Match(line.Content) is { Success: true } uniqueProperty)
        {
            var properties = uniqueProperty.Groups[1].Value.Split(',').Select(_ => _.Trim()).ToArray();
            if (properties.Distinct(StringComparer.Ordinal).Count() != properties.Length)
            {
                context.Error(DiagnosticCodes.DuplicateConstraintBody, $"Constraint '{name}' repeats a property in its composite key", line.Location);
                return null;
            }

            return new UniquePropertyConstraintSyntax(name, properties[0], uniqueProperty.Groups[2].Value, line.Location)
            {
                AdditionalProperties = [.. properties.Skip(1)],
                DirectiveLocations = new Dictionary<string, SourceLocation> { ["rule"] = line.Location }
            };
        }

        if (FileReferenceParser.IsDirective(line))
        {
            context.Warning(
                DiagnosticCodes.FileConstraintOnlySupportsUniqueness,
                "A file constraint can only declare unique constraints in Chronicle - declare them with 'unique ...' so they are portable; a rule that is not uniqueness belongs in command validation or a 'require' condition",
                line.Location);
            return new FileConstraintSyntax(name, FileReferenceParser.Parse(context, line), line.Location)
            {
                DirectiveLocations = new Dictionary<string, SourceLocation> { ["file"] = line.Location }
            };
        }

        context.Error(DiagnosticCodes.InvalidConstraintBody, $"Invalid constraint body '{line.Content}'", line.Location);
        return null;
    }

    static string? TargetOf(ConstraintSyntax rule) => rule switch
    {
        UniquePropertyConstraintSyntax property => property.Event,
        UniqueEventConstraintSyntax occurrence => occurrence.Event,
        IntervalConstraintSyntax interval => interval.Event,
        _ => null
    };

    static IntervalConstraintSyntax? ParseInterval(ParserContext context, string name, SourceLine line)
    {
        var match = IntervalRegex().Match(line.Content);
        var length = match.Groups["length"].Value;
        var scope = match.Groups["scope"].Success ? match.Groups["scope"].Value.Split(',').Select(property => property.Trim()).ToArray() : [];
        var literal = length.Length > 0 && char.IsAsciiDigit(length[0]);
        var amount = 0;
        if (!match.Success || (literal && !TryPositiveAmount(length, out amount)) || scope.Distinct(StringComparer.Ordinal).Count() != scope.Length)
        {
            context.Error(DiagnosticCodes.InvalidIntervalConstraint, $"Invalid interval rule in constraint '{name}': '{line.Content}'", line.Location);
            return null;
        }

        return new IntervalConstraintSyntax(name, match.Groups["start"].Value, match.Groups["event"].Value, line.Location)
        {
            End = match.Groups["end"].Success ? match.Groups["end"].Value : null,
            LengthAmount = literal ? amount : null,
            LengthProperty = !literal && length.Length > 0 ? length : null,
            LengthUnit = match.Groups["unit"].Success ? match.Groups["unit"].Value : null,
            Scope = scope,
            DirectiveLocations = new Dictionary<string, SourceLocation> { ["rule"] = line.Location }
        };
    }

    static void ParseBuffer(ParserContext context, string name, SourceLine line, Dictionary<string, IntervalBuffer> buffers, Dictionary<string, SourceLocation> locations)
    {
        var match = BufferRegex().Match(line.Content);
        if (!match.Success || !TryPositiveAmount(match.Groups[2].Value, out var amount))
        {
            context.Error(DiagnosticCodes.InvalidIntervalConstraint, $"Invalid interval buffer in constraint '{name}': '{line.Content}'", line.Location);
            return;
        }

        var side = match.Groups[1].Value;
        if (!buffers.TryAdd(side, new IntervalBuffer(amount, match.Groups[3].Value)))
        {
            context.Error(DiagnosticCodes.InvalidIntervalConstraint, $"Constraint '{name}' already has a 'buffer {side}'", line.Location);
            return;
        }

        locations[$"buffer {side}"] = line.Location;
    }

    static bool TryPositiveAmount(string text, out int amount) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out amount) && amount > 0;

    [GeneratedRegex(@"^no\s+overlap(?:\s|$)", RegexOptions.NonBacktracking)]
    private static partial Regex OverlapPrefixRegex();

    [GeneratedRegex(@"^buffer\s+(before|after)\s+([0-9]+)\s+(minutes?|hours?|days?)$", RegexOptions.NonBacktracking)]
    private static partial Regex BufferRegex();

    static string ReportInvalidHeader(ParserContext context, SourceLine header)
    {
        context.Error(DiagnosticCodes.InvalidConstraintDeclaration, $"Invalid constraint declaration '{header.Content}' - expected 'constraint <Name>'", header.Location);
        return LineText.FirstWord(header.Content);
    }

    [GeneratedRegex(@"^constraint\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^unique\s+event\s+([A-Z]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex UniqueEventRegex();

    [GeneratedRegex(@"^unique\s+([a-z_][\w.]*(?:\s*,\s*[a-z_][\w.]*)*)\s+on\s+([A-Z]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex UniquePropertyRegex();

    [GeneratedRegex(@"^released\s+by\s+([A-Z]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex ReleaseRegex();

    [GeneratedRegex("^message\\s+\"(" + StringLiteral.BodyPattern + ")\"$", RegexOptions.NonBacktracking)]
    private static partial Regex MessageRegex();
}
