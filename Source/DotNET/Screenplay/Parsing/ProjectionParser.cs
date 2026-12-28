// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses the projection sub-language - the body of a <c>projection</c> declaration.
/// </summary>
internal static partial class ProjectionParser
{
    static readonly string[] _blocks = ["from", "every", "all", "join", "children", "nested", "remove"];
    static readonly string[] _rootDirectives = ["description", "file", "sequence", "automap", "no automap", "key", "variant", .. _blocks];
    static readonly string[] _nestedDirectives = ["automap", "no automap", "clear", .. _blocks];

    /// <summary>
    /// Parses the projections of a standalone projection document.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <returns>The parsed <see cref="ProjectionSyntax">projections</see>.</returns>
    public static IReadOnlyList<ProjectionSyntax> ParseDocument(ParserContext context)
    {
        var projections = new List<ProjectionSyntax>();
        while (context.Reader.PeekSignificant() is { } line)
        {
            if (line.Content.StartsWith("projection", StringComparison.Ordinal))
            {
                context.Reader.TakeSignificant();
                projections.Add(Parse(context, line));
            }
            else
            {
                context.Error(DiagnosticCodes.ExpectedProjection, $"Expected 'projection', got '{FirstWord(line.Content)}'", line.Location);
                context.Reader.TakeSignificant();
                context.SkipBlock(line.Indent);
            }
        }

        if (projections.Count == 0 && context.Diagnostics.Count == 0)
        {
            context.Error(DiagnosticCodes.ProjectionDocumentWithoutProjection, "Document must contain at least one projection", SourceLocation.Start);
        }

        return projections;
    }

    /// <summary>
    /// Parses a projection from its already consumed header line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="header">The consumed <see cref="SourceLine"/> holding the <c>projection</c> header.</param>
    /// <returns>The parsed <see cref="ProjectionSyntax"/>.</returns>
    public static ProjectionSyntax Parse(ParserContext context, SourceLine header)
    {
        if (GraphProjectionParser.IsGraphHeader(header.Content))
        {
            context.Error(DiagnosticCodes.GraphProjectionOutsideSlice, $"A graph projection '{header.Content}' is declared in a slice, next to its graph", header.Location);
            context.SkipBlock(header.Indent);
            return new(FirstWord(header.Content), null, null, AutoMapMode.Inherit, null, [], header.Location) { SourceOptions = context.SourceOptions };
        }

        var match = HeaderRegex().Match(header.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidProjectionDeclaration, $"Invalid projection declaration '{header.Content}' - expected 'projection <Name> [=> <ReadModel>]'", header.Location);
            context.SkipBlock(header.Indent);
            return new(FirstWord(header.Content), null, null, AutoMapMode.Inherit, null, [], header.Location) { SourceOptions = context.SourceOptions };
        }

        var name = match.Groups[1].Value;
        var readModel = match.Groups[2].Success ? match.Groups[2].Value : null;
        return new ProjectionBody(context, name, readModel).Parse(header);
    }

    static void RecordAutoMap(ParserContext context, Dictionary<string, SourceLocation> locations, ref AutoMapMode mode, AutoMapMode next, SourceLocation location)
    {
        if (locations.TryGetValue("automap", out var previous))
        {
            context.Warning(DiagnosticCodes.RepeatedProjectionAutoMap, "Repeated automap directive in one block - the last setting wins", location);
            locations[$"automap previous:{mode}:{previous.Line}"] = previous;
        }

        mode = next;
        locations["automap"] = location;
    }

    static Dictionary<string, SourceLocation> AddSequenceLocation(Dictionary<string, SourceLocation> locations, SourceLocation? sequence)
    {
        if (sequence is not null) locations["sequence"] = sequence;
        return locations;
    }

    static ProjectionBlockSyntax? ParseBlock(ParserContext context, SourceLine line, bool nestedScope, bool rootScope = false)
    {
        switch (FirstWord(line.Content))
        {
            case "from":
                return ParseFrom(context, line, rootScope);
            case "every":
                return ParseEvery(context, line);
            case "all":
                return ParseAll(context, line, rootScope);
            case "join":
                return ParseJoin(context, line);
            case "children":
                return ParseChildren(context, line);
            case "nested":
                return ParseNested(context, line);
            case "remove":
                return ParseRemove(context, line);
            case "clear":
                if (!nestedScope)
                {
                    context.Error(DiagnosticCodes.ClearWithOutsideNestedBlock, "'clear with' is only valid inside a nested block", line.Location);
                }

                return ParseClearWith(context, line);
            case "insert" or "sort":
                context.Error(DiagnosticCodes.InvalidChildrenOrdering, $"'{line.Content}' orders a children collection and is only valid directly inside a 'children' block", line.Location);
                context.SkipBlock(line.Indent);
                return null;
            default:
                var keyword = FirstWord(line.Content);
                var expected = ExpectedDirectives(rootScope, nestedScope);
                context.Error(DiagnosticCodes.UnknownProjectionDirective, $"Unexpected '{keyword}' in projection body - expected {string.Join(", ", expected)}{NameSuggestions.Suffix(keyword, expected)}", line.Location);
                context.SkipBlock(line.Indent);
                return null;
        }
    }

    static string[] ExpectedDirectives(bool rootScope, bool nestedScope) => (rootScope, nestedScope) switch
    {
        (true, _) => _rootDirectives,
        (_, true) => _nestedDirectives,
        _ => _blocks
    };

    static FromSyntax ParseFrom(ParserContext context, SourceLine line, bool rootScope)
    {
        var suffix = UpdateOnlyRegex().Match(line.Content);
        var updateOnly = suffix.Success;
        var header = updateOnly ? line.Content[..suffix.Index] : line.Content;
        var events = ParseFromEvents(context, line, header, updateOnly);
        var key = default(KeySyntax);
        var parentKey = default(ExpressionSyntax);
        SourceLocation? parentLocation = null;
        var mappings = new List<MappingSyntax>();

        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (FirstWord(child.Content) == "key")
            {
                if (key is not null)
                {
                    context.Error(DiagnosticCodes.DuplicateFromKey, "Duplicate key directive - a from block can only declare one key", child.Location);
                }

                key = ParseKey(context, child);
            }
            else if (FirstWord(child.Content) == "parent")
            {
                parentKey = ExpressionParser.ParseProjectionExpression(context, child.Content["parent".Length..], child.Location);
                parentLocation = child.Location;
            }
            else if (ParseMapping(context, child) is { } mapping)
            {
                mappings.Add(mapping);
            }
        }

        if (updateOnly)
        {
            if (!rootScope)
            {
                context.Error(DiagnosticCodes.UpdateOnlyOutsideProjectionRoot, "'update only' is only valid in a projection's own from handlers, not inside children or nested blocks", line.Location);
            }
            else if (events is not [{ Key: PathExpressionSyntax }] || key is not null || parentKey is not null)
            {
                context.Error(DiagnosticCodes.InvalidUpdateOnlyHandler, "'update only' takes a single event with an inline payload key: from <Event> key <property> update only", line.Location);
            }
        }

        return new(events, key, parentKey, mappings, line.Location)
        {
            UpdateOnly = updateOnly,
            DirectiveLocations = parentLocation is null ? [] : new Dictionary<string, SourceLocation> { ["parent"] = parentLocation }
        };
    }

    static List<EventSpecSyntax> ParseFromEvents(ParserContext context, SourceLine line, string header, bool updateOnly)
    {
        var events = new List<EventSpecSyntax>();
        foreach (var spec in SplitTopLevel(header["from".Length..], ','))
        {
            var text = spec.Trim();
            if (text.Length == 0)
            {
                context.Error(DiagnosticCodes.FromWithoutEvent, "Expected an event type after 'from'", line.Location);
                continue;
            }

            var specMatch = EventSpecRegex().Match(text);
            if (!specMatch.Success)
            {
                context.Error(DiagnosticCodes.InvalidEventReference, $"Invalid event reference '{text}'", line.Location);
                continue;
            }

            var keyExpression = ParseFromKey(context, line, specMatch.Groups[2], updateOnly);
            events.Add(new(Unescape(specMatch.Groups[1].Value), keyExpression, line.Location));
        }

        return events;
    }

    static ExpressionSyntax? ParseFromKey(ParserContext context, SourceLine line, Group key, bool updateOnly)
    {
        if (!key.Success) return null;
        return updateOnly
            ? ExpressionParser.ParseProjectionPayloadPath(key, line.Location)
            : ExpressionParser.ParseProjectionExpression(context, key.Value, line.Location);
    }

    static EverySyntax ParseEvery(ParserContext context, SourceLine line)
    {
        var includeChildren = true;
        var autoMap = AutoMapMode.Inherit;
        var directiveLocations = new Dictionary<string, SourceLocation>();
        var mappings = ParseMappingBlock(context, line, ref autoMap, directiveLocations, child =>
        {
            if (child.Content == "exclude children")
            {
                includeChildren = false;
                directiveLocations["exclude children"] = child.Location;
                return true;
            }

            return false;
        });

        return new(mappings, includeChildren, autoMap, line.Location) { DirectiveLocations = directiveLocations, ParsedAutoMapMode = autoMap };
    }

    static AllSyntax ParseAll(ParserContext context, SourceLine line, bool rootScope)
    {
        const string directive = "include unmatched joins";
        var autoMap = AutoMapMode.Inherit;
        var directiveLocations = new Dictionary<string, SourceLocation>();
        var mappings = ParseMappingBlock(context, line, ref autoMap, directiveLocations, child =>
        {
            if (child.Content != directive)
            {
                return false;
            }

            if (!rootScope || !directiveLocations.TryAdd(directive, child.Location))
            {
                context.Error(DiagnosticCodes.InvalidIncludeUnmatchedJoins, "'include unmatched joins' is only valid once in an 'all' block at the root of a projection", child.Location);
            }

            return true;
        });
        return new(mappings, autoMap, line.Location)
        {
            IncludeUnmatchedJoins = directiveLocations.ContainsKey(directive),
            DirectiveLocations = directiveLocations,
            ParsedAutoMapMode = autoMap
        };
    }

    static JoinSyntax ParseJoin(ParserContext context, SourceLine line)
    {
        var match = JoinRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidJoinDeclaration, $"Invalid join declaration '{line.Content}' - expected 'join <property> on <key>'", line.Location);
            context.SkipBlock(line.Indent);
            return new(string.Empty, string.Empty, [], line.Location);
        }

        var events = new List<JoinEventSyntax>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            var withMatch = WithRegex().Match(child.Content);
            if (!withMatch.Success)
            {
                context.Error(DiagnosticCodes.JoinWithoutEvent, $"Expected 'with <EventType>' in join block, got '{child.Content}'", child.Location);
                context.SkipBlock(child.Indent);
                continue;
            }

            var autoMap = AutoMapMode.Inherit;
            var directiveLocations = new Dictionary<string, SourceLocation>();
            var mappings = ParseMappingBlock(context, child, ref autoMap, directiveLocations, _ => false);
            events.Add(new JoinEventSyntax(Unescape(withMatch.Groups[1].Value), autoMap, mappings, child.Location) { DirectiveLocations = directiveLocations, ParsedAutoMapMode = autoMap });
        }

        return new(Unescape(match.Groups[1].Value), Unescape(match.Groups[2].Value), events, line.Location);
    }

    static ChildrenSyntax ParseChildren(ParserContext context, SourceLine line)
    {
        var match = ChildrenRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidChildrenDeclaration, $"Invalid children declaration '{line.Content}' - expected 'children <collection> identified by <key>'", line.Location);
            context.SkipBlock(line.Indent);
            return new(string.Empty, new RawExpressionSyntax(string.Empty, line.Location), AutoMapMode.Inherit, [], line.Location);
        }

        var identifiedBy = ExpressionParser.ParseProjectionExpression(context, match.Groups[2].Value, line.Location);
        var autoMap = AutoMapMode.Inherit;
        var directiveLocations = new Dictionary<string, SourceLocation>();
        var orderings = new List<ChildrenOrderingSyntax>();
        var blocks = ParseChildBlocks(context, line, ref autoMap, directiveLocations, nestedScope: true, orderings);
        return new(Unescape(match.Groups[1].Value), identifiedBy, autoMap, blocks, line.Location)
        {
            DirectiveLocations = directiveLocations,
            ParsedAutoMapMode = autoMap,
            Ordering = orderings.FirstOrDefault()
        };
    }

    static NestedSyntax ParseNested(ParserContext context, SourceLine line)
    {
        var match = NestedRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidNestedDeclaration, $"Invalid nested declaration '{line.Content}' - expected 'nested <property>'", line.Location);
            context.SkipBlock(line.Indent);
            return new(string.Empty, AutoMapMode.Inherit, [], line.Location);
        }

        var name = Unescape(match.Groups[1].Value);
        var autoMap = AutoMapMode.Inherit;
        var directiveLocations = new Dictionary<string, SourceLocation>();
        var blocks = ParseChildBlocks(context, line, ref autoMap, directiveLocations, nestedScope: true);
        if (!blocks.OfType<FromSyntax>().Any())
        {
            context.Error(DiagnosticCodes.NestedBlockWithoutFrom, $"Nested block '{name}' must contain at least one 'from' directive", line.Location);
        }

        return new(name, autoMap, blocks, line.Location) { DirectiveLocations = directiveLocations, ParsedAutoMapMode = autoMap };
    }

    static List<ProjectionBlockSyntax> ParseChildBlocks(ParserContext context, SourceLine line, ref AutoMapMode autoMap, Dictionary<string, SourceLocation> directiveLocations, bool nestedScope, List<ChildrenOrderingSyntax>? orderings = null)
    {
        var blocks = new List<ProjectionBlockSyntax>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (orderings is not null && IsOrderingLine(child.Content))
            {
                ReadChildrenOrdering(context, line, child, orderings);
            }
            else if (child.Content == "automap")
            {
                RecordAutoMap(context, directiveLocations, ref autoMap, AutoMapMode.Enabled, child.Location);
            }
            else if (child.Content == "no automap")
            {
                RecordAutoMap(context, directiveLocations, ref autoMap, AutoMapMode.Disabled, child.Location);
            }
            else if (ParseBlock(context, child, nestedScope) is { } block)
            {
                blocks.Add(block);
            }
        }

        return blocks;
    }

    static void ReadChildrenOrdering(ParserContext context, SourceLine line, SourceLine child, List<ChildrenOrderingSyntax> orderings)
    {
        if (ParseOrdering(context, child) is not { } ordering) return;
        if (orderings.Count == 0)
        {
            orderings.Add(ordering);
            return;
        }

        var first = orderings[0];
        var conflict = first.Placement != ordering.Placement || first.SortBy != ordering.SortBy || first.Direction != ordering.Direction;
        context.Error(
            DiagnosticCodes.DuplicateChildrenOrdering,
            conflict
                ? $"Children '{line.Content}' declares conflicting orderings - a children block takes one 'insert first', 'insert last' or 'sort by' line"
                : $"Children '{line.Content}' declares its ordering twice - a children block takes one 'insert first', 'insert last' or 'sort by' line",
            child.Location);
    }

    static ChildrenOrderingSyntax? ParseOrdering(ParserContext context, SourceLine line)
    {
        if (context.TryPeekChild(line.Indent, out _))
        {
            context.Error(DiagnosticCodes.InvalidChildrenOrdering, $"Children ordering '{line.Content}' takes no indented lines", line.Location);
            context.SkipBlock(line.Indent);
        }

        var match = ChildrenOrderingRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidChildrenOrdering, $"Invalid children ordering '{line.Content}' - expected 'insert first', 'insert last' or 'sort by <property> [ascending|descending]'", line.Location);
            return null;
        }

        if (match.Groups[1].Success)
        {
            var placement = match.Groups[1].Value == "first" ? ChildrenPlacement.Prepend : ChildrenPlacement.Append;
            return new(placement, null, ChildrenSortDirection.Ascending, line.Location);
        }

        var direction = match.Groups[3].Value == "descending" ? ChildrenSortDirection.Descending : ChildrenSortDirection.Ascending;
        return new(ChildrenPlacement.Sorted, Unescape(match.Groups[2].Value), direction, line.Location);
    }

    static ProjectionBlockSyntax? ParseRemove(ParserContext context, SourceLine line)
    {
        var viaJoin = RemoveViaJoinRegex().Match(line.Content);
        if (viaJoin.Success)
        {
            var joinKey = viaJoin.Groups[2].Success
                ? ExpressionParser.ParseProjectionExpression(context, viaJoin.Groups[2].Value, line.Location)
                : null;
            return new RemoveViaJoinSyntax(Unescape(viaJoin.Groups[1].Value), joinKey, line.Location);
        }

        var match = RemoveWithRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidRemoveDeclaration, $"Invalid remove declaration '{line.Content}' - expected 'remove with <EventType>' or 'remove via join on <EventType>'; to delete a dictionary entry, write 'remove <target>' as a mapping line inside a from, join or every block", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var key = match.Groups[2].Success
            ? ExpressionParser.ParseProjectionExpression(context, match.Groups[2].Value, line.Location)
            : null;

        CompositeKeySyntax? partsKey = null;
        ExpressionSyntax? parentKey = null;
        SourceLocation? parentLocation = null;
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (FirstWord(child.Content) == "parent")
            {
                parentKey = ExpressionParser.ParseProjectionExpression(context, child.Content["parent".Length..], child.Location);
                parentLocation = child.Location;
            }
            else if (FirstWord(child.Content) == "key")
            {
                if (key is not null || partsKey is not null)
                {
                    context.Error(DiagnosticCodes.InvalidReadModelKeyLookup, "A removal can only declare one key.", child.Location);
                }

                switch (ParseKey(context, child))
                {
                    case CompositeKeySyntax composite:
                        partsKey = composite;
                        break;
                    case ExpressionKeySyntax expression:
                        key = expression.Expression;
                        break;
                }
            }
            else
            {
                context.Error(DiagnosticCodes.UnknownRemoveDirective, $"Unexpected '{child.Content}' in remove block - only 'parent' or 'key' is allowed", child.Location);
            }
        }

        return new RemoveWithSyntax(Unescape(match.Groups[1].Value), key, parentKey, line.Location)
        {
            PartsKey = partsKey,
            DirectiveLocations = parentLocation is null ? [] : new Dictionary<string, SourceLocation> { ["parent"] = parentLocation }
        };
    }

    /// <summary>
    /// Parses a <c>variant</c> block from its already consumed header line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="line">The consumed <see cref="SourceLine"/> holding the <c>variant</c> header.</param>
    /// <returns>The parsed <see cref="ProjectionVariantSyntax"/>.</returns>
    static ProjectionVariantSyntax ParseProjectionVariant(ParserContext context, SourceLine line)
    {
        var match = VariantHeaderRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidProjectionVariantDeclaration, $"Invalid variant declaration '{line.Content}' - expected 'variant <Name>'", line.Location);
            context.SkipBlock(line.Indent);
            return new(FirstWord(line.Content), [], [], line.Location);
        }

        var name = Unescape(match.Groups[1].Value);
        var entersOn = new List<ProjectionEntersOnSyntax>();
        var blocks = new List<ProjectionBlockSyntax>();

        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (FirstWord(child.Content) == "enters")
            {
                entersOn.Add(ParseEntersOn(context, child));
            }
            else if (FirstWord(child.Content) == "variant")
            {
                context.Error(DiagnosticCodes.NestedProjectionVariantNotAllowed, "A variant cannot be declared inside another variant", child.Location);
                context.SkipBlock(child.Indent);
            }
            else if (ParseBlock(context, child, nestedScope: false) is { } block)
            {
                blocks.Add(block);
            }
        }

        if (entersOn.Count == 0)
        {
            context.Error(DiagnosticCodes.VariantRequiresEnteringEvent, $"Variant '{name}' must declare at least one 'enters on' event", line.Location);
        }

        return new(name, entersOn, blocks, line.Location);
    }

    /// <summary>
    /// Parses an <c>enters on</c> line from within a <c>variant</c> block.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="line">The <see cref="SourceLine"/> holding the <c>enters on</c> declaration.</param>
    /// <returns>The parsed <see cref="ProjectionEntersOnSyntax"/>.</returns>
    static ProjectionEntersOnSyntax ParseEntersOn(ParserContext context, SourceLine line)
    {
        var match = EntersOnRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidEntersOnDeclaration, $"Invalid 'enters on' declaration '{line.Content}' - expected 'enters on <EventType> [key <expression>]'", line.Location);
            context.SkipBlock(line.Indent);
            return new(string.Empty, null, line.Location);
        }

        var eventName = Unescape(match.Groups[1].Value);
        var key = match.Groups[2].Success
            ? ExpressionParser.ParseProjectionExpression(context, match.Groups[2].Value, line.Location)
            : null;

        return new(eventName, key, line.Location);
    }

    static ClearWithSyntax ParseClearWith(ParserContext context, SourceLine line)
    {
        var match = ClearWithRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidClearDeclaration, $"Invalid clear declaration '{line.Content}' - expected 'clear with <EventType>'", line.Location);
            return new(string.Empty, line.Location);
        }

        return new(Unescape(match.Groups[1].Value), line.Location);
    }

    static KeySyntax ParseKey(ParserContext context, SourceLine line)
    {
        var text = line.Content["key".Length..].Trim();
        if (!context.TryPeekChild(line.Indent, out _))
        {
            return new ExpressionKeySyntax(ExpressionParser.ParseProjectionExpression(context, text, line.Location), line.Location);
        }

        var type = text.TrimEnd('{').Trim();
        if (text.EndsWith('{'))
        {
            context.Add(new(
                DiagnosticSeverity.Information,
                DiagnosticCodes.RedundantCompositeKeyBraces,
                "Write the composite key without braces; the indented parts already belong to the key.",
                line.Location));
        }

        var parts = ParseKeyParts(context, line, type);
        if (context.Reader.PeekSignificant() is { } closing && closing.Indent == line.Indent && closing.Content == "}")
        {
            context.Reader.TakeSignificant();
        }

        if (parts.Count == 0)
        {
            context.Error(DiagnosticCodes.EmptyCompositeKey, "Composite keys must contain at least one part", line.Location);
        }

        return new CompositeKeySyntax(type, parts, line.Location);
    }

    static List<KeyPartSyntax> ParseKeyParts(ParserContext context, SourceLine line, string type)
    {
        var parts = new List<KeyPartSyntax>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (child.Content == "}") continue;
            if (ParseKeyPart(context, child, type) is { } part)
            {
                parts.Add(part);
            }
        }

        return parts;
    }

    static KeyPartSyntax? ParseKeyPart(ParserContext context, SourceLine line, string type)
    {
        var match = AssignmentRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidCompositeKeyPart, $"Invalid composite key part '{line.Content}' - expected '<property> = <expression>'", line.Location);
            return null;
        }

        var expression = ExpressionParser.ParseProjectionExpression(context, match.Groups[2].Value, line.Location);
        if (type.Length > 0 && expression is TemplateExpressionSyntax)
        {
            context.Error(DiagnosticCodes.TemplateInCompositeKey, "Template expressions are not allowed in composite keys", line.Location);
        }

        return new(Unescape(match.Groups[1].Value), expression, line.Location);
    }

    static List<MappingSyntax> ParseMappingBlock(ParserContext context, SourceLine line, ref AutoMapMode autoMap, Dictionary<string, SourceLocation> directiveLocations, Func<SourceLine, bool> extras)
    {
        var mappings = new List<MappingSyntax>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (child.Content == "automap")
            {
                RecordAutoMap(context, directiveLocations, ref autoMap, AutoMapMode.Enabled, child.Location);
            }
            else if (child.Content == "no automap")
            {
                RecordAutoMap(context, directiveLocations, ref autoMap, AutoMapMode.Disabled, child.Location);
            }
            else if (!extras(child) && ParseMapping(context, child) is { } mapping)
            {
                mappings.Add(mapping);
            }
        }

        return mappings;
    }

    static MappingSyntax? ParseMapping(ParserContext context, SourceLine line)
    {
        var mapping = ParseMappingLine(context, line);
        if (mapping is not null)
        {
            EventContextPathValidator.ValidateDynamicKey(context, mapping.Property, line.Location);
        }

        if (mapping is RemoveKeyMappingSyntax remove && !EventContextPathValidator.HasDynamicKey(remove.Property))
        {
            context.Error(
                DiagnosticCodes.RemoveKeyWithoutDynamicKey,
                $"'remove {remove.Property}' names no dictionary entry - the target must end in a dynamic key, such as '{remove.Property}.$eventContent.<event property>'; to clear the property, write 'clear {remove.Property}'",
                line.Location);
        }

        // Clearing a dictionary entry would keep its key with a null value; removing it is what deletes the entry.
        if (mapping is ClearMappingSyntax clear && EventContextPathValidator.HasDynamicKey(clear.Property))
        {
            context.Error(
                DiagnosticCodes.ClearDynamicKey,
                $"'clear {clear.Property}' would keep the dictionary entry with no value - write 'remove {clear.Property}' to delete the entry",
                line.Location);
        }

        return mapping;
    }

    static MappingSyntax? ParseMappingLine(ParserContext context, SourceLine line)
    {
        // 'remove with' and 'remove via join' are block directives of the projection body; inside a handler they would
        // otherwise read as an invalid mapping with no hint about where they belong.
        if (IsRemovalDirective(line.Content))
        {
            context.Error(DiagnosticCodes.InvalidProjectionMapping, $"Invalid mapping '{line.Content}' - '{string.Join(' ', line.Content.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2))}' is a block directive of the projection or children body, not a mapping line", line.Location, DiagnosticArguments.Empty.With("text", DiagnosticArgument.Text(line.Content)));
            return null;
        }

        var keyword = KeywordMappingRegex().Match(line.Content);
        if (keyword.Success)
        {
            return ParseKeywordMapping(context, line, keyword);
        }

        var arithmetic = ArithmeticRegex().Match(line.Content);
        if (arithmetic.Success)
        {
            return ParseArithmeticMapping(context, line, arithmetic);
        }

        var setOnce = SetOnceRegex().Match(line.Content);
        if (setOnce.Success)
        {
            var source = ExpressionParser.ParseProjectionMappingSource(context, setOnce.Groups[2], line);
            return new SetOnceMappingSyntax(Unescape(setOnce.Groups[1].Value), source, line.Location);
        }

        var assignment = MatchSetMapping(line.Content);
        if (assignment.Success)
        {
            var source = ExpressionParser.ParseProjectionMappingSource(context, assignment.Groups[2], line);
            return new SetMappingSyntax(Unescape(assignment.Groups[1].Value), source, line.Location);
        }

        // Structured literals exist only in exact numeric mode, written as an indented block under the property.
        if (context.SourceOptions.NumericMode == NumericMode.Exact && StructuredBlockParser.TryParseMapping(context, line, out var structured))
        {
            return new SetMappingSyntax(structured.Property, structured.Source, line.Location);
        }

        context.Error(DiagnosticCodes.InvalidProjectionMapping, $"Invalid mapping '{line.Content}'", line.Location, DiagnosticArguments.Empty.With("text", DiagnosticArgument.Text(line.Content)));
        return null;
    }

    static bool IsRemovalDirective(string content) => RemoveWithRegex().IsMatch(content) || RemoveViaJoinRegex().IsMatch(content);

    static MappingSyntax? ParseKeywordMapping(ParserContext context, SourceLine line, Match keyword)
    {
        var verb = keyword.Groups[1].Value;
        var target = keyword.Groups[2].Value;

        // 'clear with' in a mapping position is a block directive someone stopped typing, not a property named
        // 'with' - reading it as a clear would quietly do something other than what was meant. The escape gets
        // the property back, so the guard costs nothing. 'remove with' and 'remove via' are guarded the same way.
        if (IsReservedMappingTarget(verb, target))
        {
            context.Error(DiagnosticCodes.InvalidProjectionMapping, $"Invalid mapping '{line.Content}' - '{verb} {target}' is a block directive and needs an event type; to {verb} a property named '{target}', write '{verb} @{target}'", line.Location, DiagnosticArguments.Empty.With("text", DiagnosticArgument.Text(line.Content)));
            return null;
        }

        var property = Unescape(target);
        return verb switch
        {
            "increment" => new IncrementMappingSyntax(property, line.Location),
            "decrement" => new DecrementMappingSyntax(property, line.Location),
            "clear" => new ClearMappingSyntax(property, line.Location),
            "remove" => new RemoveKeyMappingSyntax(property, line.Location),
            _ => new CountMappingSyntax(property, line.Location)
        };
    }

    static bool IsReservedMappingTarget(string verb, string target) =>
        (verb == "clear" && target == "with") || (verb == "remove" && ReservedWords.RemoveKeyMapping.Contains(target));

    static MappingSyntax ParseArithmeticMapping(ParserContext context, SourceLine line, Match arithmetic)
    {
        var property = Unescape(arithmetic.Groups[2].Value);
        var value = ExpressionParser.ParseProjectionMappingSource(context, arithmetic.Groups[3], line);
        var factor = arithmetic.Groups[4].Success ? ExpressionParser.ParseProjectionMappingSource(context, arithmetic.Groups[4], line) : null;
        return arithmetic.Groups[1].Value == "add"
            ? new AddMappingSyntax(property, value, line.Location) { Factor = factor }
            : new SubtractMappingSyntax(property, value, line.Location) { Factor = factor };
    }

    static Match MatchSetMapping(string content)
    {
        var set = SetRegex().Match(content);
        return set.Success ? set : AssignmentRegex().Match(content);
    }

    static string FirstWord(string content) => LineText.FirstWord(content);

    static bool IsOrderingLine(string content)
    {
        var word = FirstWord(content);
        return string.Equals(word, "insert", StringComparison.Ordinal) || string.Equals(word, "sort", StringComparison.Ordinal);
    }

    static string Unescape(string identifier) => LineText.Unescape(identifier);

    static IEnumerable<string> SplitTopLevel(string text, char separator) => LineText.SplitTopLevel(text, separator);

    [GeneratedRegex(@"^projection\s+(@?[\w.]+)\s*(?:=>\s*([\w.]+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^(@?[\w.]+)(?:\s+key\s+(.+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex EventSpecRegex();

    [GeneratedRegex(@"\s+update\s+only$", RegexOptions.NonBacktracking)]
    private static partial Regex UpdateOnlyRegex();

    [GeneratedRegex(@"^join\s+(@?[\w.]+)\s+on\s+(@?[\w.]+)$", RegexOptions.NonBacktracking)]
    private static partial Regex JoinRegex();

    [GeneratedRegex(@"^with\s+(@?[\w.]+)$", RegexOptions.NonBacktracking)]
    private static partial Regex WithRegex();

    [GeneratedRegex(@"^children\s+(@?[\w.]+)\s+identified\s+by\s+(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex ChildrenRegex();

    [GeneratedRegex(@"^nested\s+(@?[\w.]+)$", RegexOptions.NonBacktracking)]
    private static partial Regex NestedRegex();

    [GeneratedRegex(@"^remove\s+with\s+(@?[\w.]+)(?:\s+key\s+(.+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex RemoveWithRegex();

    [GeneratedRegex(@"^remove\s+via\s+join\s+on\s+(@?[\w.]+)(?:\s+key\s+(.+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex RemoveViaJoinRegex();

    [GeneratedRegex(@"^clear\s+with\s+(@?[\w.]+)$", RegexOptions.NonBacktracking)]
    private static partial Regex ClearWithRegex();

    [GeneratedRegex(@"^variant\s+(@?[\w.]+)\s*$", RegexOptions.NonBacktracking)]
    private static partial Regex VariantHeaderRegex();

    [GeneratedRegex(@"^enters\s+on\s+(@?[\w.]+)(?:\s+key\s+(.+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex EntersOnRegex();

    [GeneratedRegex(@"^(?:insert\s+(first|last)|sort\s+by\s+(@?[\w.]+)(?:\s+(ascending|descending))?)$", RegexOptions.NonBacktracking)]
    private static partial Regex ChildrenOrderingRegex();

    [GeneratedRegex(@"^set\s+once\s+(@?[$\w.]+)\s+(?:=|to)\s+(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex SetOnceRegex();

    [GeneratedRegex(@"^(increment|decrement|count|clear|remove)\s+(@?[$\w.]+)$", RegexOptions.NonBacktracking)]
    private static partial Regex KeywordMappingRegex();

    [GeneratedRegex(@"^(add|subtract)\s+(@?[$\w.]+)\s+by\s+(.+?)(?:\s+\*\s+(.+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex ArithmeticRegex();

    [GeneratedRegex(@"^set\s+(@?[$\w.]+)\s+(?:=|to)\s+(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex SetRegex();

    [GeneratedRegex(@"^(@?[$\w.@]+)\s*=(?:\s+(?<2>.+)|(?<2>[^=>\n].*))$", RegexOptions.NonBacktracking)]
    private static partial Regex AssignmentRegex();

    sealed class ProjectionBody(ParserContext context, string name, string? readModel)
    {
        readonly Dictionary<string, SourceLocation> _directiveLocations = [];
        readonly List<ProjectionBlockSyntax> _blocks = [];
        string? _sequence;
        string? _description;
        SourceLocation? _sequenceLocation;
        AutoMapMode _autoMap = AutoMapMode.Inherit;
        KeySyntax? _key;
        FileReferenceSyntax? _file;

        public ProjectionSyntax Parse(SourceLine header)
        {
            while (context.TryPeekChild(header.Indent, out var line))
            {
                context.Reader.TakeSignificant();
                ParseLine(line);
            }

            ValidateVariantNames();
            ValidateEnteringEvents();
            ProjectionEventScopeValidator.Validate(context, name, _blocks);

            if (_blocks.Count == 0)
            {
                context.Error(DiagnosticCodes.EmptyProjection, $"Projection '{name}' must contain at least one directive", header.Location);
            }

            return new(name, readModel, _sequence, _autoMap, _key, _blocks, header.Location)
            {
                SourceOptions = context.SourceOptions,
                File = _file,
                DirectiveLocations = AddSequenceLocation(_directiveLocations, _sequenceLocation),
                ParsedAutoMapMode = _autoMap,
                Description = _description
            };
        }

        void ParseLine(SourceLine line)
        {
            if (DescriptionParser.TryParse(context, line, ref _description, $"Projection '{name}'", _directiveLocations)) return;
            if (FileReferenceParser.IsDirective(line))
            {
                _file = FileReferenceParser.ParseReplacing(context, line, _file, _directiveLocations);
                return;
            }

            ParseDirective(line);
        }

        void ParseDirective(SourceLine line)
        {
            switch (FirstWord(line.Content))
            {
                case "sequence":
                    _sequence = line.Content["sequence".Length..].Trim();
                    _sequenceLocation = line.Location;
                    break;
                case "automap":
                    RecordAutoMap(context, _directiveLocations, ref _autoMap, AutoMapMode.Enabled, line.Location);
                    break;
                case "no" when line.Content == "no automap":
                    RecordAutoMap(context, _directiveLocations, ref _autoMap, AutoMapMode.Disabled, line.Location);
                    break;
                case "key":
                    ReadKey(line);
                    break;
                case "variant":
                    _blocks.Add(ParseProjectionVariant(context, line));
                    break;
                default:
                    if (ParseBlock(context, line, nestedScope: false, rootScope: true) is { } block)
                    {
                        _blocks.Add(block);
                    }

                    break;
            }
        }

        void ReadKey(SourceLine line)
        {
            context.Warning(DiagnosticCodes.UnusedProjectionKey, "A projection-level key does not route events - declare the key on each 'from' (or its events)", line.Location);
            if (_key is not null)
            {
                context.Error(DiagnosticCodes.DuplicateProjectionKey, "Duplicate key directive - a projection can only declare one key", line.Location);
            }

            _key = ParseKey(context, line);
        }

        void ValidateVariantNames()
        {
            foreach (var duplicate in _blocks.OfType<ProjectionVariantSyntax>()
                .GroupBy(variant => variant.Name, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .SelectMany(group => group.Skip(1)))
            {
                context.Error(DiagnosticCodes.DuplicateProjectionVariant, $"Duplicate variant '{duplicate.Name}' - a variant name is declared once", duplicate.Location);
            }
        }

        void ValidateEnteringEvents()
        {
            var entering = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in _blocks.OfType<ProjectionVariantSyntax>().SelectMany(variant => variant.EntersOn))
            {
                if (!string.IsNullOrEmpty(entry.Event) && !entering.Add(entry.Event))
                {
                    context.Error(DiagnosticCodes.DuplicateVariantEnteringEvent, $"Entering event '{entry.Event}' is claimed more than once in projection '{name}'", entry.Location);
                }
            }
        }
    }
}
