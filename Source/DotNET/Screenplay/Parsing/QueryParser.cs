// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses <c>query</c> declarations with their description, parameters, authorization and performer.
/// </summary>
internal static partial class QueryParser
{
    /// <summary>
    /// Parses a query from its already consumed header line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="header">The consumed <see cref="SourceLine"/> holding the <c>query</c> header.</param>
    /// <returns>The parsed <see cref="QuerySyntax"/>.</returns>
    public static QuerySyntax Parse(ParserContext context, SourceLine header)
    {
        var match = HeaderRegex().Match(header.Content);
        if (!match.Success)
        {
            var keyedOnHeader = KeyedHeaderRegex().Match(header.Content);
            var message = keyedOnHeader.Success
                ? $"Invalid query declaration '{header.Content}' - a query's key goes on its own line in the query body: 'by {keyedOnHeader.Groups[1].Value}'"
                : $"Invalid query declaration '{header.Content}' - expected 'query <Name> => [observable] <ReadModel>'";
            context.Error(DiagnosticCodes.InvalidQueryDeclaration, message, header.Location);
            context.SkipBlock(header.Indent);
            return new(LineText.FirstWord(header.Content), new(string.Empty, false, false, header.Location), null, [], null, header.Location);
        }

        var name = match.Groups[1].Value;
        var isObservable = match.Groups[2].Success;
        var returnType = PropertyLineParser.ParseTypeRef(match.Groups[3].Value, header.LocationAt(match.Groups[3].Index));

        // This one '?' has no equivalent keyword spelling: 'observable optional' is a live query
        // returning the type named 'optional'. It is neither deprecated nor a migration occurrence.
        if (!(!isObservable && returnType.Name == QuerySyntax.ObservableModifier && returnType is { IsOptional: true, IsCollection: false }))
        {
            PropertyLineParser.ReportLegacyOptionalSuffix(context, returnType, header);
        }
        QueryParameterSyntax? by = null;
        var byParts = new List<QueryParameterSyntax>();
        var filters = new List<QueryParameterSyntax>();
        var rowFilters = new List<QueryRowFilterSyntax>();
        AuthorizeSyntax? authorize = null;
        var available = new List<AvailableSyntax>();
        var authorizationDepthExceeded = false;
        PerformerSyntax? performer = null;
        string? description = null;
        string? scope = null;
        NarrowSyntax? narrow = null;
        QueryToneSyntax? tone = null;
        var computedFields = new List<QueryComputedFieldSyntax>();
        var sawTone = false;
        CommandCalendarSyntax? calendar = null;
        var sawCalendar = false;
        var directiveLocations = new Dictionary<string, SourceLocation>();

        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            switch (CommandCalendarParser.IsKeyword(line.Content) ? "calendar" : LineText.FirstWord(line.Content))
            {
                case "description":
                    var previousDescription = description;
                    description = DescriptionParser.Parse(context, line, description, $"Query '{name}'");
                    if (previousDescription is null && description is not null)
                    {
                        directiveLocations["description"] = line.Location;
                    }

                    break;
                case "by":
                    if (line.Content == "by")
                    {
                        if (directiveLocations.ContainsKey("by"))
                        {
                            context.Error(DiagnosticCodes.InvalidReadModelKeyLookup, "A query cannot combine a by block with another by declaration.", line.Location);
                        }
                        by = null;
                        byParts.Clear();
                        while (context.TryPeekChild(line.Indent, out var part))
                        {
                            context.Reader.TakeSignificant();
                            if (ParseParameter(context, part, string.Empty) is { } parsed) byParts.Add(parsed);
                        }
                        if (byParts.Count < 2 || byParts.Select(part => part.Name).Distinct(StringComparer.Ordinal).Count() != byParts.Count)
                        {
                            context.Error(DiagnosticCodes.InvalidReadModelKeyLookup, "A query by block requires at least two distinct named key parts.", line.Location);
                        }
                        directiveLocations["by"] = line.Location;
                    }
                    else if (ParseParameter(context, line, "by") is { } parameter)
                    {
                        if (directiveLocations.TryGetValue("by", out var previousBy))
                        {
                            context.Error(DiagnosticCodes.InvalidQueryParameter, $"Query '{name}' already declares 'by' - a query can have at most one key parameter", line.Location);
                            directiveLocations[$"omitted:by:{previousBy.Line}"] = previousBy;
                        }

                        if (byParts.Count > 0)
                        {
                            context.Error(DiagnosticCodes.InvalidReadModelKeyLookup, "A query cannot combine a by block with a single by line.", line.Location);
                        }
                        byParts.Clear();
                        by = parameter;
                        directiveLocations["by"] = line.Location;
                    }

                    break;
                case "available" when AvailabilityParser.IsGate(line.Content):
                    AvailabilityParser.AddGate(context, line, available);
                    break;
                case "calendar":
                    if (sawCalendar || CommandCalendarParser.Parse(line) is not { } parsedCalendar)
                    {
                        context.Error(DiagnosticCodes.InvalidQueryCalendar, "A query declares at most one 'calendar \"<id>\"' or 'calendar from $context.<member>'.", line.Location);
                    }
                    else if (context.TryPeekChild(line.Indent, out var nested))
                    {
                        context.Error(DiagnosticCodes.InvalidQueryCalendar, "A query calendar does not accept nested declarations.", nested.Location);
                    }
                    else
                    {
                        calendar = parsedCalendar;
                    }
                    sawCalendar = true;
                    context.SkipBlock(line.Indent);
                    break;
                case "compute":
                    if (QueryComputedFieldParser.Parse(context, line) is { } field) computedFields.Add(field);
                    break;
                case "tone":
                    if (sawTone) QueryToneParser.Duplicate(context, line);
                    else tone = QueryToneParser.Parse(context, line);
                    sawTone = true;
                    break;
                case "filter":
                    var predicate = line.Content["filter".Length..].TrimStart();
                    if (QueryRowFilterParser.IsPredicate(predicate))
                    {
                        if (QueryRowFilterParser.Parse(context, line, predicate) is { } rowFilter) rowFilters.Add(rowFilter);
                    }
                    else if (ParseParameter(context, line, "filter") is { } filter)
                    {
                        filters.Add(filter);
                    }

                    break;
                case "authorize":
                    var next = AuthorizeParser.Parse(context, line);
                    if (!authorizationDepthExceeded)
                    {
                        var previous = authorize;
                        authorize = AuthorizeParser.Combine(authorize, next, context);
                        authorizationDepthExceeded = previous is not null && authorize is null;
                    }

                    break;
                case "narrow":
                    if (NarrowRegex().Match(line.Content) is { Success: true } narrowing)
                    {
                        if (narrow is not null) context.Error(DiagnosticCodes.UnknownQueryDirective, "A query declares at most one 'narrow' policy; combine the conditions in one policy.", line.Location);
                        else narrow = new NarrowSyntax(narrowing.Groups[1].Value, line.Location);
                    }
                    else
                    {
                        context.Error(DiagnosticCodes.UnknownQueryDirective, $"Invalid narrow declaration '{line.Content}' - expected 'narrow <Policy>'", line.Location);
                    }

                    break;
                case "performer":
                    performer = ParsePerformer(context, line, performer, name);
                    break;
                case "scoped":
                    if (ParseScope(context, line, scope, name) is { } parsedScope)
                    {
                        scope = parsedScope;
                        directiveLocations["scoped to"] = line.Location;
                    }

                    break;
                default:
                    context.Error(DiagnosticCodes.UnknownQueryDirective, $"Unexpected '{line.Content}' in query body - expected description, by, filter, calendar, authorize, available, narrow, scoped or performer", line.Location);
                    context.SkipBlock(line.Indent);
                    break;
            }
        }

        return new(name, returnType, by, filters, authorize, header.Location, description, performer, isObservable)
        {
            Scope = scope,
            Narrow = narrow,
            ByParts = byParts,
            Tones = tone is null ? [] : [tone],
            ComputedFields = computedFields,
            RowFilters = rowFilters,
            Calendar = calendar,
            DirectiveLocations = directiveLocations,
            Available = available
        };
    }

    internal static QueryParameterSyntax? ParseParameter(ParserContext context, SourceLine line, string keyword)
    {
        var parameter = line.Content[keyword.Length..];
        var leading = parameter.Length - parameter.TrimStart().Length;
        var matching = MatchingParameter(parameter);
        var match = ParameterRegex().Match((matching < 0 ? parameter : parameter[..matching]).Trim());
        if (!match.Success || (matching >= 0 && keyword != "filter"))
        {
            var form = keyword == "filter" ? "filter <name> <Type> [from <source>] [matching <condition>] or filter <field> <op> <value>" : $"{keyword} <name> <Type> [from <source>]";
            context.Error(DiagnosticCodes.InvalidQueryParameter, $"Invalid '{keyword}' parameter '{line.Content}' - expected '{form}'", line.Location);
            return null;
        }

        var source = match.Groups[3].Success
            ? ExpressionParser.ParseMapping(context, match.Groups[1].Value, match.Groups[3], line with { Indent = line.Indent + keyword.Length + leading }).Source
            : null;

        var type = PropertyLineParser.ParseTypeRef(match.Groups[2].Value, line.LocationAt(keyword.Length + leading + match.Groups[2].Index));
        PropertyLineParser.ReportLegacyOptionalSuffix(context, type, line);

        return new(match.Groups[1].Value, type, line.Location, source)
        {
            Matching = matching < 0 ? null : ParseMatching(context, parameter[(matching + " matching".Length)..].Trim(), line.Location)
        };
    }

    static int MatchingParameter(string parameter)
    {
        var offset = 0;
        foreach (var token in LineText.SplitTopLevel(parameter, ' '))
        {
            if (token == "matching" && offset > 0 && ParameterRegex().IsMatch(parameter[..(offset - 1)].Trim())) return offset - 1;
            offset += token.Length + 1;
        }

        return -1;
    }

    static ConditionSyntax? ParseMatching(ParserContext context, string text, SourceLocation location)
    {
        var matchingContext = ParserContext.ForDiagnostics();
        matchingContext.SourceOptions = context.SourceOptions;
        matchingContext.DeferIdentityValidation = true;
        var condition = ConditionParser.Parse(matchingContext, text, location, strict: true);
        if (condition is not null && matchingContext.Diagnostics.Count == 0) return condition;

        context.Error(DiagnosticCodes.MatchingFilterComparisonUnsupported, "Expected a matching condition comparing a read-model text property to the filter argument with 'contains' or 'starts with'", location);
        return null;
    }

    [GeneratedRegex(@"^narrow\s+([A-Z]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex NarrowRegex();

    static PerformerSyntax? ParsePerformer(ParserContext context, SourceLine line, PerformerSyntax? existing, string queryName)
    {
        if (line.Content != "performer")
        {
            context.Error(DiagnosticCodes.InvalidPerformerDeclaration, $"Invalid performer declaration '{line.Content}' - expected 'performer'", line.Location);
            context.SkipBlock(line.Indent);
            return existing;
        }

        if (existing is not null)
        {
            context.Error(DiagnosticCodes.DuplicatePerformer, $"Query '{queryName}' already declares a performer - a query can have at most one", line.Location);
            context.SkipBlock(line.Indent);
            return existing;
        }

        if (!context.TryPeekChild(line.Indent, out var body))
        {
            context.Error(DiagnosticCodes.PerformerWithoutImplementation, "Expected a 'file' directive or an inline code block in the performer", line.Location);
            return null;
        }

        context.Reader.TakeSignificant();
        if (FileReferenceParser.IsDirective(body))
        {
            return new(FileReferenceParser.Parse(context, body), null, line.Location);
        }

        if (CodeBlockParser.IsCodeLine(context, body))
        {
            var code = CodeBlockParser.Parse(context, body);
            return code is null ? null : new PerformerSyntax(null, code, line.Location);
        }

        context.Error(DiagnosticCodes.UnknownPerformerDirective, $"Unexpected '{body.Content}' in performer - expected 'file <path>' or an inline code block", body.Location);
        context.SkipBlock(line.Indent);
        return null;
    }

    /// <summary>
    /// Parses a <c>scoped to &lt;scope&gt;</c> line, keeping the first when a query declares more than one.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <param name="line">The <see cref="SourceLine"/> holding the declaration.</param>
    /// <param name="existing">The scope already declared, when there is one.</param>
    /// <param name="queryName">The name of the query, used in diagnostics.</param>
    /// <returns>The parsed scope, or <c>null</c> when the line is malformed.</returns>
    static string? ParseScope(ParserContext context, SourceLine line, string? existing, string queryName)
    {
        var match = ScopeRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidScopeDeclaration, $"Invalid scope declaration '{line.Content}' - expected 'scoped to <scope>'", line.Location);
            return null;
        }

        if (existing is not null)
        {
            context.Error(DiagnosticCodes.DuplicateScope, $"Query '{queryName}' already declares a scope - results are narrowed one way", line.Location);
            return null;
        }

        return match.Groups[1].Value;
    }

    [GeneratedRegex(@"^query\s+[A-Za-z_]\w*\s*=>\s*(?:observable\s+)?[\w.]+(?:\[\])?(?:\?|\s+optional)?\s+by\s+(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex KeyedHeaderRegex();

    [GeneratedRegex(@"^scoped\s+to\s+([a-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex ScopeRegex();

    [GeneratedRegex(@"^query\s+([A-Za-z_]\w*)\s*=>\s*(observable\s+)?([\w.]+(?:\[\])?(?:\?|\s+optional)?)$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^([a-z_]\w*)\s+([\w.]+(?:\[\])?(?:\?|\s+optional)?)(?:\s+from\s+(.+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex ParameterRegex();
}
