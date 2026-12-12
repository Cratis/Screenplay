// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses <c>capture</c> declarations - the change data capture sub-language.
/// </summary>
internal static partial class CaptureParser
{
    /// <summary>
    /// Parses the captures of a standalone capture document.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <returns>The parsed <see cref="CaptureSyntax">captures</see>.</returns>
    public static IReadOnlyList<CaptureSyntax> ParseDocument(ParserContext context)
    {
        var captures = new List<CaptureSyntax>();
        while (context.Reader.PeekSignificant() is { } line)
        {
            if (line.Content.StartsWith("capture", StringComparison.Ordinal))
            {
                context.Reader.TakeSignificant();
                captures.Add(Parse(context, line));
            }
            else
            {
                context.Error(DiagnosticCodes.ExpectedCapture, $"Expected 'capture', got '{LineText.FirstWord(line.Content)}'", line.Location);
                context.Reader.TakeSignificant();
                context.SkipBlock(line.Indent);
            }
        }

        if (captures.Count == 0 && context.Diagnostics.Count == 0)
        {
            context.Error(DiagnosticCodes.CaptureDocumentWithoutCapture, "Document must contain at least one capture", SourceLocation.Start);
        }

        return captures;
    }

    /// <summary>
    /// Parses a capture from its already consumed header line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="header">The consumed <see cref="SourceLine"/> holding the <c>capture</c> header.</param>
    /// <returns>The parsed <see cref="CaptureSyntax"/>.</returns>
    public static CaptureSyntax Parse(ParserContext context, SourceLine header)
    {
        var name = HeaderRegex().Match(header.Content);
        if (!name.Success)
        {
            context.Error(DiagnosticCodes.InvalidCaptureDeclaration, $"Invalid capture declaration '{header.Content}' - expected 'capture <Name>'", header.Location);
        }

        CaptureSourceSyntax? source = null;
        string? key = null;
        var map = new List<CaptureMapOperationSyntax>();
        var appends = new List<CaptureAppendSyntax>();
        var children = new List<CaptureChildrenSyntax>();
        var nested = new List<CaptureNestedSyntax>();
        SourceLocation? keyLocation = null;
        SourceLocation? mapLocation = null;
        var keyIsEventSource = false;

        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            switch (LineText.FirstWord(line.Content))
            {
                case "source":
                    source = ParseSource(context, line);
                    break;
                case "key":
                    key = ParseKey(line.Content["key".Length..].Trim(), ref keyIsEventSource);
                    keyLocation = line.Location;
                    break;
                case "map":
                    mapLocation = line.Location;
                    map.AddRange(ParseMap(context, line));
                    break;
                case "append":
                    if (ParseAppend(context, line) is { } append)
                    {
                        appends.Add(append);
                    }

                    break;
                case "children":
                    if (ParseChildren(context, line) is { } child)
                    {
                        children.Add(child);
                    }

                    break;
                case "nested":
                    if (ParseNested(context, line) is { } nestedBlock)
                    {
                        nested.Add(nestedBlock);
                    }

                    break;
                default:
                    context.Error(DiagnosticCodes.UnknownCaptureDirective, $"Unexpected '{line.Content}' in capture body", line.Location);
                    context.SkipBlock(line.Indent);
                    break;
            }
        }

        return new(name.Groups[1].Value, source, key, map, appends, children, nested, header.Location)
        {
            SourceOptions = context.SourceOptions,
            KeyIsEventSource = keyIsEventSource,
            DirectiveLocations = MapLocations(keyLocation, mapLocation)
        };
    }

    static Dictionary<string, SourceLocation> MapLocations(SourceLocation? key, SourceLocation? map)
    {
        var locations = new Dictionary<string, SourceLocation>();
        if (key is not null) locations["key"] = key;
        if (map is not null) locations["map"] = map;
        return locations;
    }

    static CaptureSourceSyntax ParseSource(ParserContext context, SourceLine line)
    {
        var kind = line.Content["source".Length..].Trim();
        var settings = new List<CaptureSourceSettingSyntax>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            var settingName = LineText.FirstWord(child.Content);
            settings.Add(new(settingName, child.Content[settingName.Length..].Trim(), child.Location));
        }

        if (kind == CaptureEventsSource.Kind) ValidateEventsSource(context, line, settings);

        return new(kind, settings, line.Location);
    }

    static void ValidateEventsSource(ParserContext context, SourceLine line, List<CaptureSourceSettingSyntax> settings)
    {
        if (settings.Count == 0)
        {
            context.Error(DiagnosticCodes.InvalidCaptureEventsSource, "'source events' needs at least one 'from <Event>' line naming a public event to consume", line.Location);
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var setting in settings)
        {
            if (setting.Name != CaptureEventsSource.FromSetting)
            {
                context.Error(DiagnosticCodes.InvalidCaptureEventsSource, $"'source events' accepts only 'from <Event>' lines, got '{setting.Name}'", setting.Location);
            }
            else if (!EventNameRegex().IsMatch(setting.Value))
            {
                context.Error(DiagnosticCodes.InvalidCaptureEventsSource, $"Invalid event '{setting.Value}' - expected 'from <Event>', optionally qualified with dots", setting.Location);
            }
            else if (!seen.Add(setting.Value))
            {
                context.Error(DiagnosticCodes.InvalidCaptureEventsSource, $"Event '{setting.Value}' is already consumed by this 'source events'", setting.Location);
            }
        }
    }

    static List<CaptureMapOperationSyntax> ParseMap(ParserContext context, SourceLine line)
    {
        var operations = new List<CaptureMapOperationSyntax>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (LineText.FirstWord(child.Content) == "split")
            {
                if (ParseSplit(context, child) is { } split)
                {
                    operations.Add(split);
                }

                continue;
            }

            if (ParseMapEntry(context, child) is { } entry)
            {
                operations.Add(entry);
            }
        }

        return operations;
    }

    static CaptureMapEntrySyntax? ParseMapEntry(ParserContext context, SourceLine line)
    {
        var match = MapEntryRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidMapEntry, $"Invalid map entry '{line.Content}' - expected '<property> = <source> [translate]'", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var (sourceText, hasTranslate) = SplitTranslateSuffix(match.Groups[2].Value.Trim(), context.SourceOptions.NumericMode);
        var source = ExpressionParser.ParseProjectionExpression(context, sourceText, line.Location, projectionTemplate: false);

        var translations = new List<CaptureTranslationSyntax>();
        if (hasTranslate)
        {
            while (context.TryPeekChild(line.Indent, out var translation))
            {
                context.Reader.TakeSignificant();
                var translationMatch = TranslationRegex().Match(translation.Content);
                if (!translationMatch.Success)
                {
                    context.Error(DiagnosticCodes.InvalidTranslation, $"Invalid translation '{translation.Content}' - expected '\"<source>\" => <target>'", translation.Location);
                    continue;
                }

                translations.Add(new(StringLiteral.Unescape(translationMatch.Groups[1].Value), translationMatch.Groups[2].Value, translation.Location));
            }
        }

        return new(match.Groups[1].Value, source, translations, line.Location);
    }

    static (string Source, bool HasTranslate) SplitTranslateSuffix(string raw, NumericMode mode)
    {
        if (raw.StartsWith('`'))
        {
            var closing = raw.IndexOf('`', 1);
            if (closing == -1)
            {
                return (raw, false);
            }

            var trailing = raw[(closing + 1)..].Trim();
            if (mode == NumericMode.Exact && trailing.Length != 0 && trailing != "translate") return (raw, false);

            return (raw[..(closing + 1)], trailing == "translate");
        }

        const string suffix = " translate";
        return raw.EndsWith(suffix, StringComparison.Ordinal)
            ? (raw[..^suffix.Length].TrimEnd(), true)
            : (raw, false);
    }

    static CaptureSplitSyntax? ParseSplit(ParserContext context, SourceLine line)
    {
        var match = SplitRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidSplitDeclaration, $"Invalid split operation '{line.Content}' - expected 'split <property> by \"<separator>\"'", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var source = ExpressionParser.ParseProjectionExpression(context, match.Groups[1].Value, line.Location, projectionTemplate: false);
        var targets = new List<string>();
        var directiveLocations = new Dictionary<string, SourceLocation>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (!TargetRegex().IsMatch(child.Content))
            {
                context.Error(DiagnosticCodes.InvalidSplitTarget, $"Invalid split target '{child.Content}' - expected a property path", child.Location);
                continue;
            }

            targets.Add(child.Content);
            directiveLocations[DirectiveLocationKeys.ForValue("target", targets, targets.Count - 1)] = child.Location;
        }

        return new(source, StringLiteral.Unescape(match.Groups[2].Value), targets, line.Location) { DirectiveLocations = directiveLocations };
    }

    static CaptureAppendSyntax? ParseAppend(ParserContext context, SourceLine line)
    {
        var match = AppendRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidAppendDeclaration, $"Invalid append declaration '{line.Content}' - expected 'append <EventType>'", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        CaptureWhenSyntax? when = null;
        var mappings = new List<PropertyMappingSyntax>();
        var tags = new List<TagSyntax>();

        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (LineText.FirstWord(child.Content) == "when")
            {
                when = ParseWhen(context, child);
                ParseMappings(context, child, mappings, tags);
            }
            else if (LineText.FirstWord(child.Content) == "tag")
            {
                if (TagParser.Parse(context, child) is { } tag)
                {
                    tags.Add(tag);
                }
            }
            else if (!TryParseMapping(context, child, mappings))
            {
                context.Error(DiagnosticCodes.UnknownAppendDirective, $"Unexpected '{child.Content}' in append body", child.Location);
            }
        }

        return new(match.Groups[1].Value, when, mappings, line.Location, tags);
    }

    static CaptureWhenSyntax? ParseWhen(ParserContext context, SourceLine line)
    {
        var trigger = line.Content["when".Length..].Trim();
        if (trigger.Length == 0)
        {
            context.Error(DiagnosticCodes.WhenWithoutTrigger, "Expected a trigger after 'when'", line.Location);
            return null;
        }

        switch (trigger)
        {
            case "added":
                return new(CaptureWhenKind.Added, [], null, null, null, line.Location);
            case "removed":
                return new(CaptureWhenKind.Removed, [], null, null, null, line.Location);
        }

        if (trigger.StartsWith('`'))
        {
            if (!trigger.EndsWith('`') || trigger.Length < 2)
            {
                context.Error(DiagnosticCodes.UnterminatedTemplateExpression, "Unterminated template expression in 'when' - expected a closing backtick", line.Location);
            }

            return new(CaptureWhenKind.Expression, [], null, null, trigger, line.Location);
        }

        return ParseWhenPropertyClause(context, line, trigger);
    }

    static CaptureWhenSyntax? ParseWhenPropertyClause(ParserContext context, SourceLine line, string trigger)
    {
        HostLanguageFragments.Warn(context, trigger, line.Location);
        var tokens = (context.SourceOptions.NumericMode == NumericMode.Exact ? ExactWhenTokenRegex() : WhenTokenRegex()).Matches(trigger).Select(_ => _.Value).ToList();
        if (tokens.Count == 0)
        {
            context.Error(DiagnosticCodes.InvalidWhenClause, $"Invalid 'when' clause '{line.Content}'", line.Location);
            return null;
        }

        var property = Unquote(tokens[0]);
        if (tokens.Count == 1)
        {
            return new(CaptureWhenKind.PropertyChanged, [property], null, null, null, line.Location);
        }

        if (tokens[1] == "from")
        {
            if (tokens.Count == 5 && tokens[3] == "to")
            {
                return new(CaptureWhenKind.ValueTransition, [property], Unquote(tokens[2]), Unquote(tokens[4]), null, line.Location);
            }

            context.Error(DiagnosticCodes.InvalidWhenTransitionClause, $"Invalid 'when ... from ... to ...' clause '{line.Content}' - expected 'when <Path> from <value> to <value>'", line.Location);
            return null;
        }

        if (tokens[1] == "or" || tokens[1] == "and")
        {
            return ParseWhenCombinator(context, line, tokens, property);
        }

        context.Error(
            DiagnosticCodes.InvalidWhenClause,
            $"Invalid 'when' clause '{line.Content}' - expected 'added', 'removed', a template, or '<Path> [from <value> to <value> | (or|and) <Path>...]'",
            line.Location);
        return null;
    }

    static CaptureWhenSyntax? ParseWhenCombinator(ParserContext context, SourceLine line, List<string> tokens, string property)
    {
        var combinator = tokens[1];
        var properties = new List<string> { property };
        for (var i = 1; i < tokens.Count - 1; i += 2)
        {
            if (tokens[i] != combinator)
            {
                context.Error(DiagnosticCodes.MixedWhenCombinators, $"Cannot mix 'and' and 'or' in a single 'when' clause '{line.Content}'", line.Location);
                return null;
            }

            properties.Add(Unquote(tokens[i + 1]));
        }

        if (tokens.Count % 2 == 0)
        {
            context.Error(DiagnosticCodes.WhenCombinatorWithoutProperty, $"Invalid 'when' clause '{line.Content}' - expected a property after '{combinator}'", line.Location);
            return null;
        }

        var kind = combinator == "or" ? CaptureWhenKind.LogicalOr : CaptureWhenKind.LogicalAnd;
        return new(kind, properties, null, null, null, line.Location);
    }

    static string Unquote(string token) =>
        token.Length >= 2 && token.StartsWith('"') && token.EndsWith('"') ? StringLiteral.Unescape(token[1..^1]) : token;

    static void ParseMappings(ParserContext context, SourceLine parent, List<PropertyMappingSyntax> mappings, List<TagSyntax> tags)
    {
        while (context.TryPeekChild(parent.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (LineText.FirstWord(child.Content) == "tag")
            {
                if (TagParser.Parse(context, child) is { } tag)
                {
                    tags.Add(tag);
                }
            }
            else if (!TryParseMapping(context, child, mappings))
            {
                context.Error(DiagnosticCodes.InvalidPropertyMapping, $"Invalid property mapping '{child.Content}' - expected '<property> = <source>'", child.Location, DiagnosticArguments.Empty.With("text", DiagnosticArgument.Text(child.Content)));
            }
        }
    }

    static bool TryParseMapping(ParserContext context, SourceLine line, List<PropertyMappingSyntax> mappings)
    {
        var match = MappingRegex().Match(line.Content);
        if (!match.Success)
        {
            if (!StructuredBlockParser.TryParseMapping(context, line, out var structured))
            {
                return false;
            }

            mappings.Add(structured);
            return true;
        }

        mappings.Add(ExpressionParser.ParseMapping(context, LineText.Unescape(match.Groups[1].Value), match.Groups[2], line));
        return true;
    }

    static CaptureChildrenSyntax? ParseChildren(ParserContext context, SourceLine line)
    {
        var match = ChildrenRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidChildrenDeclaration, $"Invalid children declaration '{line.Content}' - expected 'children <collection> identified by <key>'", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var (map, appends, mapLocation) = ParseMapAndAppends(context, line, "children");
        return new(match.Groups[1].Value, match.Groups[2].Value, map, appends, line.Location)
        {
            DirectiveLocations = mapLocation is null ? [] : new Dictionary<string, SourceLocation> { ["map"] = mapLocation }
        };
    }

    static CaptureNestedSyntax? ParseNested(ParserContext context, SourceLine line)
    {
        var match = NestedRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidNestedDeclaration, $"Invalid nested declaration '{line.Content}' - expected 'nested <Property>'", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var (map, appends, mapLocation) = ParseMapAndAppends(context, line, "nested");
        return new(match.Groups[1].Value, map, appends, line.Location)
        {
            DirectiveLocations = mapLocation is null ? [] : new Dictionary<string, SourceLocation> { ["map"] = mapLocation }
        };
    }

    static (IEnumerable<CaptureMapOperationSyntax> Map, List<CaptureAppendSyntax> Appends, SourceLocation? MapLocation) ParseMapAndAppends(ParserContext context, SourceLine line, string blockName)
    {
        IEnumerable<CaptureMapOperationSyntax> map = [];
        SourceLocation? mapLocation = null;
        var appends = new List<CaptureAppendSyntax>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            switch (LineText.FirstWord(child.Content))
            {
                case "map":
                    mapLocation = child.Location;
                    map = ParseMap(context, child);
                    break;
                case "append":
                    if (ParseAppend(context, child) is { } append)
                    {
                        appends.Add(append);
                    }

                    break;
                default:
                    context.Error(DiagnosticCodes.UnknownCaptureBlockDirective, $"Unexpected '{child.Content}' in {blockName} block - expected 'map' or 'append <EventType>'", child.Location);
                    context.SkipBlock(child.Indent);
                    break;
            }
        }

        return (map, appends, mapLocation);
    }

    static string ParseKey(string key, ref bool keyIsEventSource)
    {
        if (EventSourceKeyRegex().Match(key) is { Success: true } marker)
        {
            keyIsEventSource = true;
            return key[..marker.Index];
        }

        return key;
    }

    [GeneratedRegex(@"\s+is\s+event\s+source$", RegexOptions.NonBacktracking)]
    private static partial Regex EventSourceKeyRegex();

    [GeneratedRegex(@"^capture\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^([a-z_]\w*)\s*=\s*(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex MapEntryRegex();

    [GeneratedRegex("^\"(" + StringLiteral.BodyPattern + ")\"\\s*=>\\s*(\\w+)$", RegexOptions.NonBacktracking)]
    private static partial Regex TranslationRegex();

    [GeneratedRegex("^split\\s+(\\S+)\\s+by\\s+\"(" + StringLiteral.BodyPattern + ")\"$", RegexOptions.NonBacktracking)]
    private static partial Regex SplitRegex();

    [GeneratedRegex(@"^[\w.]+$", RegexOptions.NonBacktracking)]
    private static partial Regex TargetRegex();

    [GeneratedRegex(@"^append\s+([A-Za-z]\w*(?:-\w+)*)$", RegexOptions.NonBacktracking)]
    private static partial Regex AppendRegex();

    [GeneratedRegex("\"" + StringLiteral.BodyPattern + "\"|[^\\s]+", RegexOptions.NonBacktracking)]
    private static partial Regex ExactWhenTokenRegex();

    [GeneratedRegex("\"" + StringLiteral.BodyPattern + "\"|[\\w.]+", RegexOptions.NonBacktracking)]
    private static partial Regex WhenTokenRegex();

    [GeneratedRegex(@"^(@?[\w.]+)\s*=(?:\s+(?<2>.+)|(?<2>[^=>\n].*))$", RegexOptions.NonBacktracking)]
    private static partial Regex MappingRegex();

    [GeneratedRegex(@"^children\s+([a-z_]\w*)\s+identified\s+by\s+([\w.]+)$", RegexOptions.NonBacktracking)]
    private static partial Regex ChildrenRegex();

    [GeneratedRegex(@"^nested\s+([\w.]+)$", RegexOptions.NonBacktracking)]
    private static partial Regex NestedRegex();

    [GeneratedRegex(@"^[A-Za-z_][\w.-]*$", RegexOptions.NonBacktracking)]
    private static partial Regex EventNameRegex();
}
