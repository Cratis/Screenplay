// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Specifications;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses <c>specification</c> declarations - the Given/When/Then test scenario sub-language.
/// </summary>
internal static partial class SpecificationParser
{
    static readonly string[] _bodyDirectives = ["description", "file", "parameter", "case", "given", "when", "then"];

    /// <summary>
    /// The Then rules in the order they are tried. Unmatched lines fall through to the assertion parser.
    /// </summary>
    static readonly ThenRule[] _thenRules =
    [
        new(line => ThenNoEventsPrefixRegex().IsMatch(line.Content), ParseThenNoEvents),
        new(line => ThenReturnsPrefixRegex().IsMatch(line.Content), ParseThenReturn),
        new(line => line.Content.StartsWith("then events", StringComparison.Ordinal), (context, line, body) => ParseThenMarker(context, line, body.Then, isEventOrder: true)),
        new(line => KeywordRegex("then", "result").IsMatch(line.Content), (context, line, body) => AddParsed(body.Then.Results, ParseResult(context, line))),
        new(line => NoResultRegex().IsMatch(line.Content), (context, line, body) => ParseThenMarker(context, line, body.Then, isEventOrder: false)),
        new(line => IsGraphStep(line.Content, "then"), (context, line, body) => AddParsed(body.Then.Graphs, ParseGraph(context, line, "then"))),
        new(line => ThenInvokesPrefixRegex().IsMatch(line.Content), (context, line, body) => AddParsed(body.Then.Invocations, ParseThenInvokes(context, line))),
        new(line => line.Content.StartsWith("then denied", StringComparison.Ordinal), ParseThenDenial)
    ];

    /// <summary>
    /// Parses the specifications of a standalone specification document.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <returns>The parsed <see cref="SpecificationSyntax">specifications</see>.</returns>
    public static IReadOnlyList<SpecificationSyntax> ParseDocument(ParserContext context)
    {
        var specifications = new List<SpecificationSyntax>();
        var examples = new List<SpecificationExampleSyntax>();
        while (context.Reader.PeekSignificant() is { } line)
        {
            ParseDocumentLine(context, line, specifications, examples);
        }

        if (specifications.Count == 0 && context.Diagnostics.Count == 0)
        {
            context.Error(DiagnosticCodes.SpecificationDocumentWithoutSpecification, "Document must contain at least one specification", SourceLocation.Start);
        }

        foreach (var specification in specifications)
        {
            ValidateDocumentCaseNames(context, specifications, specification);
        }

        return [.. specifications.Select(specification => specification with { Examples = examples })];
    }

    /// <summary>
    /// Parses a specification from its already consumed header line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="header">The consumed <see cref="SourceLine"/> holding the <c>specification</c> header.</param>
    /// <returns>The parsed <see cref="SpecificationSyntax"/>.</returns>
    public static SpecificationSyntax Parse(ParserContext context, SourceLine header)
    {
        var body = new SpecificationBodyState(ParseName(context, header));
        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            ParseBodyLine(context, line, body);
        }

        ValidateEventExpectations(context, body);
        var specification = BuildSpecification(context, header, body);
        ValidateTable(specification, context);
        return specification;
    }

    static void ParseDocumentLine(ParserContext context, SourceLine line, List<SpecificationSyntax> specifications, List<SpecificationExampleSyntax> examples)
    {
        if (line.Content.StartsWith("specification", StringComparison.Ordinal))
        {
            context.Reader.TakeSignificant();
            specifications.Add(Parse(context, line));
        }
        else if (LineText.FirstWord(line.Content) == "example")
        {
            context.Reader.TakeSignificant();
            examples.Add(ParseExample(context, line));
        }
        else
        {
            context.Error(DiagnosticCodes.ExpectedSpecification, $"Expected 'specification', got '{LineText.FirstWord(line.Content)}'", line.Location);
            context.Reader.TakeSignificant();
            SkipBody(context, line.Indent);
        }
    }

    static void ValidateDocumentCaseNames(ParserContext context, List<SpecificationSyntax> specifications, SpecificationSyntax specification)
    {
        foreach (var row in specification.Cases)
        {
            var effectiveName = $"{specification.Name}_{row.Name}";
            if (HasCaseNameCollision(specifications, specification, effectiveName))
            {
                context.Error(DiagnosticCodes.SpecificationCaseNameCollision, $"Case '{row.Name}' derives specification '{effectiveName}', which collides in this document.", row.Location);
            }
        }
    }

    static bool HasCaseNameCollision(List<SpecificationSyntax> specifications, SpecificationSyntax specification, string effectiveName) =>
        specifications.Exists(other => !ReferenceEquals(other, specification) && other.Name == effectiveName) ||
        specifications.SelectMany(other => other.Cases.Select(row => $"{other.Name}_{row.Name}")).Count(name => name == effectiveName) > 1;

    static string ParseName(ParserContext context, SourceLine header)
    {
        var match = HeaderRegex().Match(header.Content);
        if (match.Success)
        {
            return match.Groups[1].Value;
        }

        context.Error(DiagnosticCodes.InvalidSpecificationDeclaration, $"Invalid specification declaration '{header.Content}' - expected 'specification <Name>'", header.Location);
        return string.Empty;
    }

    static void ParseBodyLine(ParserContext context, SourceLine line, SpecificationBodyState body)
    {
        if (FileReferenceParser.IsDirective(line))
        {
            body.File = FileReferenceParser.ParseReplacing(context, line, body.File, body.DirectiveLocations);
            return;
        }

        if (TryParseOperationStep(context, line, body.OperationFailures, body.Then.Operations, body.Then.Compensated)) return;

        DispatchBodyDirective(context, line, body);
    }

    static void DispatchBodyDirective(ParserContext context, SourceLine line, SpecificationBodyState body)
    {
        // Absence assertions admit any whitespace after 'then'; every other directive keeps its space-separated first word.
        switch (ThenNoPrefixRegex().IsMatch(line.Content) ? "then" : LineText.FirstWord(line.Content))
        {
            case "parameter":
                AddParsed(body.Parameters, ParseParameter(context, line));
                break;
            case "case":
                AddParsed(body.Cases, ParseCase(context, line));
                break;
            case "description":
                ParseDescription(context, line, body);
                break;
            case "given":
                DispatchGiven(context, line, body.Given);
                break;
            case "when":
                ParseWhenStep(context, line, body);
                break;
            case "then":
                DispatchThen(context, line, body);
                break;
            default:
                var keyword = LineText.FirstWord(line.Content);
                context.Error(DiagnosticCodes.UnknownSpecificationDirective, $"Unexpected '{keyword}' in specification body - expected {string.Join(", ", _bodyDirectives)}{NameSuggestions.Suffix(keyword, _bodyDirectives)}", line.Location);
                SkipBody(context, line.Indent);
                break;
        }
    }

    static void AddParsed<T>(List<T> steps, T? step)
        where T : class
    {
        if (step is not null)
        {
            steps.Add(step);
        }
    }

    static void ParseDescription(ParserContext context, SourceLine line, SpecificationBodyState body)
    {
        var previousDescription = body.Description;
        body.Description = DescriptionParser.Parse(context, line, previousDescription, $"Specification '{body.Name}'");
        if (previousDescription is null && body.Description is not null)
        {
            body.DirectiveLocations["description"] = line.Location;
        }
    }

    static void ParseWhenStep(ParserContext context, SourceLine line, SpecificationBodyState body)
    {
        var state = body.When;
        if (state.Declared)
        {
            context.Error(
                state.Appended is not null || line.Content.StartsWith("when append", StringComparison.Ordinal)
                    ? DiagnosticCodes.ConflictingSpecificationActions : DiagnosticCodes.DuplicateSpecificationWhen,
                $"Specification '{body.Name}' already declares a 'when' - a specification can have at most one",
                line.Location);
            SkipBody(context, line.Indent);
            return;
        }

        state.Declared = true;
        DispatchWhen(context, line, state);
    }

    static void DispatchWhen(ParserContext context, SourceLine line, WhenBodyState state)
    {
        if (line.Content.StartsWith("when append", StringComparison.Ordinal))
        {
            state.Appended = ParseEventReference(context, line, WhenAppendRegex(), "when append");
        }
        else if (WhenRedeliveredPrefixRegex().IsMatch(line.Content))
        {
            state.Redelivered = ParseRedelivery(context, line);
        }
        else if (KeywordRegex("when", "clock").IsMatch(line.Content))
        {
            state.Clock = ParseClock(context, line, "when");
        }
        else if (KeywordRegex("when", "trigger").IsMatch(line.Content))
        {
            state.Trigger = ParseTrigger(context, line);
        }
        else if (KeywordRegex("when", "capture").IsMatch(line.Content))
        {
            state.Capture = ParseCapture(context, line, "when");
        }
        else if (KeywordRegex("when", "query").IsMatch(line.Content))
        {
            state.Query = ParseWhenQuery(context, line);
        }
        else
        {
            state.Command = ParseWhen(context, line);
        }
    }

    static void DispatchThen(ParserContext context, SourceLine line, SpecificationBodyState body)
    {
        foreach (var rule in _thenRules)
        {
            if (rule.Matches(line))
            {
                rule.Parse(context, line, body);
                return;
            }
        }

        ParseThen(context, line, body.Then);
    }

    static void ParseThenNoEvents(ParserContext context, SourceLine line, SpecificationBodyState body)
    {
        if (line.Content != "then no events" || body.Then.NoEvents)
        {
            context.Error(DiagnosticCodes.InvalidNoEventsExpectation, "Expected one 'then no events' directive.", line.Location);
        }
        else
        {
            body.Then.NoEvents = true;
            body.DirectiveLocations["then no events"] = line.Location;
        }

        if (context.TryPeekChild(line.Indent, out var child))
        {
            context.Error(DiagnosticCodes.InvalidNoEventsExpectation, "'then no events' cannot have child mappings.", child.Location);
        }

        SkipBody(context, line.Indent);
    }

    static void ParseThenReturn(ParserContext context, SourceLine line, SpecificationBodyState body)
    {
        var expectation = ParseReturn(context, line);
        if (body.Then.Returns is not null)
        {
            context.Error(DiagnosticCodes.InvalidReturnExpectation, "A specification declares at most one return expectation.", line.Location);
        }
        else
        {
            body.Then.Returns = expectation;
        }
    }

    static void ParseThenMarker(ParserContext context, SourceLine line, ThenBodyState then, bool isEventOrder)
    {
        var (expected, alreadyDeclared) = isEventOrder
            ? ("then events in any order", then.EventOrderLocation is not null)
            : ("then no result", then.NoResult is not null);
        if (line.Content != expected || alreadyDeclared)
        {
            var message = $"Expected one '{expected}' directive.";
            if (isEventOrder)
            {
                context.Error(DiagnosticCodes.InvalidSpecificationEventOrder, message, line.Location);
            }
            else
            {
                context.Error(DiagnosticCodes.InvalidSpecificationQueryAction, message, line.Location);
            }
        }
        else if (isEventOrder)
        {
            then.EventOrderLocation = line.Location;
        }
        else
        {
            then.NoResult = new(line.Location);
        }

        SkipBody(context, line.Indent);
    }

    static void ParseThenDenial(ParserContext context, SourceLine line, SpecificationBodyState body)
    {
        if (line.Content != "then denied")
        {
            context.Error(DiagnosticCodes.InvalidSpecificationDenied, "Expected exactly 'then denied'.", line.Location);
            SkipBody(context, line.Indent);
        }
        else if (body.Then.Denied is not null)
        {
            context.Error(DiagnosticCodes.DuplicateSpecificationCallerOrDenied, "A specification has at most one 'then denied' outcome.", line.Location);
        }
        else
        {
            body.Then.Denied = new(line.Location);
        }
    }

    static void ValidateEventExpectations(ParserContext context, SpecificationBodyState body)
    {
        var then = body.Then;
        if (then.NoEvents && HasEventExpectation(then))
        {
            context.Error(
                DiagnosticCodes.InvalidNoEventsExpectation,
                "'then no events' cannot accompany event, event-order, error or denial expectations.",
                body.DirectiveLocations["then no events"]);
        }
    }

    static bool HasEventExpectation(ThenBodyState then) =>
        then.Events.Count > 0 || then.EventOrderLocation is not null || then.Errors.Count > 0 || then.Denied is not null;

    static SpecificationSyntax BuildSpecification(ParserContext context, SourceLine header, SpecificationBodyState body)
    {
        var given = body.Given;
        var when = body.When;
        var then = body.Then;
        return new SpecificationSyntax(body.Name, given.Events, when.Command, then.Events, then.Errors, header.Location, given.ReadModels, then.ReadModels)
        {
            Parameters = body.Parameters,
            Cases = body.Cases,
            Description = body.Description,
            SourceOptions = context.SourceOptions,
            File = body.File,
            ThenQueries = then.Queries,
            ThenAbsentReadModels = then.AbsentReadModels,
            GivenCaller = given.Caller,
            GivenCallerPersona = given.CallerPersona,
            GivenIdentity = given.Identity,
            ThenDenied = then.Denied,
            ThenReturns = then.Returns,
            GivenOperationFailures = body.OperationFailures,
            ThenOperations = then.Operations,
            ThenCompensated = then.Compensated,
            ThenInvocations = then.Invocations,
            GivenGraphs = given.Graphs,
            ThenGraphs = then.Graphs,
            WhenAppended = when.Appended,
            WhenRedelivered = when.Redelivered,
            ThenEventsInAnyOrder = then.EventOrderLocation is not null,
            ThenNoEvents = then.NoEvents,
            GivenClock = given.Clock,
            GivenTimeZone = given.TimeZone,
            GivenCaptures = given.Captures,
            GivenAbilityAnswers = given.AbilityAnswers,
            GivenGenerated = given.Generated,
            WhenClock = when.Clock,
            WhenTrigger = when.Trigger,
            WhenCapture = when.Capture,
            WhenQuery = when.Query,
            ThenResults = then.Results,
            ThenNoResult = then.NoResult,
            DirectiveLocations = WithEventOrderLocation(body.DirectiveLocations, then.EventOrderLocation)
        };
    }

    [GeneratedRegex(@"^then\s+no\s+events\b", RegexOptions.NonBacktracking)]
    private static partial Regex ThenNoEventsPrefixRegex();

    static Dictionary<string, SourceLocation> WithEventOrderLocation(Dictionary<string, SourceLocation> locations, SourceLocation? location)
    {
        if (location is not null)
        {
            locations["then events in any order"] = location;
        }

        return locations;
    }

    // Skipped bodies are not modeled; an Exact document steps over fenced code whole.
    static void SkipBody(ParserContext context, int parentIndent)
    {
        if (context.SourceOptions.NumericMode != NumericMode.Exact)
        {
            context.SkipBlock(parentIndent);
            return;
        }

        while (context.TryPeekChild(parentIndent, out var child))
        {
            context.Reader.TakeSignificant();
            if (child.Content.StartsWith("```", StringComparison.Ordinal))
            {
                while (context.Reader.TakeRaw() is { } raw && !CodeBlockParser.IsClosingFence(raw))
                {
                }
            }
        }
    }

    static SpecificationClockSyntax? ParseClock(ParserContext context, SourceLine line, string keyword)
    {
        var match = ClockRegex().Match(line.Content);
        SkipBody(context, line.Indent);
        if (!match.Success || match.Groups[1].Value != keyword)
        {
            context.Error(
                ContainsCaseReference(line.Content) ? DiagnosticCodes.InvalidSpecificationCaseReference : DiagnosticCodes.InvalidSpecificationClock,
                $"Invalid '{keyword} clock' - expected '{keyword} clock \"<ISO 8601 instant>\"', such as '{keyword} clock \"2026-10-05T08:00:00Z\"'",
                line.Location);
            return null;
        }

        return new(match.Groups[2].Value, line.Location);
    }

    static SpecificationTimeZoneSyntax? ParseTimeZone(ParserContext context, SourceLine line)
    {
        var match = GivenTimeZoneRegex().Match(line.Content);
        SkipBody(context, line.Indent);
        return match.Success ? new(StringLiteral.Unescape(match.Groups[1].Value), line.Location) : null;
    }

    static SpecificationRedeliverySyntax? ParseRedelivery(ParserContext context, SourceLine line)
    {
        var match = WhenRedeliveredRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.UnmatchedRedeliveredOccurrence, "Expected 'when redelivered <Event> to <Reaction>'.", line.Location);
            SkipBody(context, line.Indent);
            return null;
        }

        var body = ParseValuesWithEventSource(context, line, eventKeyword: "when redelivered");
        return new(match.Groups[1].Value, match.Groups[2].Value, body.Values, line.Location) { For = body.For, Stream = body.Stream, NoStream = body.NoStream };
    }

    [GeneratedRegex(@"^when\s+redelivered\b", RegexOptions.NonBacktracking)]
    private static partial Regex WhenRedeliveredPrefixRegex();

    [GeneratedRegex(@"^when\s+redelivered\s+([A-Za-z_]\w*(?:\.\w+)*)\s+to\s+([A-Za-z_]\w*(?:\.\w+)*)$", RegexOptions.NonBacktracking)]
    private static partial Regex WhenRedeliveredRegex();

    static SpecificationTriggerSyntax? ParseTrigger(ParserContext context, SourceLine line)
    {
        var match = WhenTriggerRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidSpecificationTrigger, $"Invalid 'when trigger' declaration '{line.Content}' - expected 'when trigger <Trigger>'", line.Location);
            SkipBody(context, line.Indent);
            return null;
        }

        return new(match.Groups[1].Value, ParseValues(context, line), line.Location);
    }

    static SpecificationCaptureSyntax? ParseCapture(ParserContext context, SourceLine line, string keyword)
    {
        var match = CaptureRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidSpecificationCapture, $"Invalid '{keyword} capture' declaration '{line.Content}' - expected '{keyword} capture <Capture>'", line.Location);
            SkipBody(context, line.Indent);
            return null;
        }

        return new(match.Groups[1].Value, ParseValues(context, line), line.Location);
    }

    static SpecificationWhenQuerySyntax? ParseWhenQuery(ParserContext context, SourceLine line)
    {
        var match = WhenQueryRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidSpecificationQueryAction, $"Invalid 'when query' declaration '{line.Content}' - expected 'when query <Query>'", line.Location);
            SkipBody(context, line.Indent);
            return null;
        }

        return new(match.Groups[1].Value, ParseValues(context, line, queryArguments: true), line.Location);
    }

    static SpecificationQueryResultSyntax? ParseResult(ParserContext context, SourceLine line)
    {
        var match = ThenResultRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidSpecificationQueryAction, $"Invalid 'then result' declaration '{line.Content}' - expected 'then result [exactly]'", line.Location);
            SkipBody(context, line.Indent);
            return null;
        }

        return new(ParseValues(context, line), line.Location) { Exactly = match.Groups[1].Success };
    }

    static Regex KeywordRegex(string verb, string keyword) => verb switch
    {
        "given" => keyword == "clock" ? GivenClockPrefixRegex() : GivenCapturePrefixRegex(),
        "when" => keyword switch
        {
            "clock" => WhenClockPrefixRegex(),
            "trigger" => WhenTriggerPrefixRegex(),
            "capture" => WhenCapturePrefixRegex(),
            _ => WhenQueryPrefixRegex()
        },
        _ => ThenResultPrefixRegex()
    };

    static SpecificationCallerPersonaSyntax? ParseCallerPersona(ParserContext context, SourceLine line)
    {
        var match = CallerPersonaRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidSpecificationCallerPersona, "Expected 'given caller as <Persona>'.", line.Location);
        }
        if (context.TryPeekChild(line.Indent, out var child))
        {
            context.Error(DiagnosticCodes.InvalidSpecificationCallerPersona, "'given caller as <Persona>' has no body; use an explicit 'given caller' for refinements.", child.Location);
        }
        SkipBody(context, line.Indent);
        return match.Success ? new(match.Groups[1].Value, line.Location) : null;
    }

    [GeneratedRegex(@"^given caller as ([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex CallerPersonaRegex();

    static SpecificationCallerSyntax? ParseCaller(ParserContext context, SourceLine line)
    {
        if (line.Content != "given caller")
        {
            context.Error(DiagnosticCodes.InvalidSpecificationCaller, "Expected exactly 'given caller'.", line.Location);
            SkipBody(context, line.Indent);
            return null;
        }

        var authenticated = false;
        string? id = null;
        string? userName = null;
        var roles = new List<string>();
        var claims = new List<SpecificationCallerClaimSyntax>();
        var directiveLocations = new Dictionary<string, SourceLocation>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (child.Content == "authenticated" && !authenticated)
            {
                authenticated = true;
                directiveLocations["authenticated"] = child.Location;
                continue;
            }

            var identifier = CallerIdRegex().Match(child.Content);
            if (identifier.Success && id is null)
            {
                id = StringLiteral.Unescape(identifier.Groups[1].Value);
                directiveLocations["id"] = child.Location;
                continue;
            }

            var userNameMatch = CallerUserNameRegex().Match(child.Content);
            if (userNameMatch.Success && userName is null)
            {
                userName = StringLiteral.Unescape(userNameMatch.Groups[1].Value);
                directiveLocations["userName"] = child.Location;
                continue;
            }

            if (!TryParseCallerAccess(child, roles, claims, directiveLocations))
            {
                ReportInvalidCallerFixture(context, child);
            }
        }

        return new(authenticated, roles, claims, line.Location) { DirectiveLocations = directiveLocations, Id = id, UserName = userName };
    }

    static bool TryParseCallerAccess(SourceLine line, List<string> roles, List<SpecificationCallerClaimSyntax> claims, Dictionary<string, SourceLocation> directiveLocations)
    {
        var role = CallerRoleRegex().Match(line.Content);
        if (role.Success)
        {
            roles.Add(StringLiteral.Unescape(role.Groups[1].Value));
            directiveLocations[DirectiveLocationKeys.ForValue("role", roles, roles.Count - 1)] = line.Location;
            return true;
        }

        var claim = CallerClaimRegex().Match(line.Content);
        if (!claim.Success) return false;

        claims.Add(new(StringLiteral.Unescape(claim.Groups[1].Value), StringLiteral.Unescape(claim.Groups[2].Value), line.Location));
        return true;
    }

    static void ReportInvalidCallerFixture(ParserContext context, SourceLine line) =>
        context.Error(ContainsCaseReference(line.Content) ? DiagnosticCodes.InvalidSpecificationCaseReference : DiagnosticCodes.InvalidSpecificationCaller, $"Invalid caller fixture '{line.Content}' - expected authenticated, role \"...\", or claim \"...\" = \"...\".", line.Location);

    static SpecificationCommandSyntax? ParseWhen(ParserContext context, SourceLine line)
    {
        var match = WhenRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidSpecificationWhen, $"Invalid 'when' declaration '{line.Content}' - expected 'when <CommandType>' or 'when append <EventType>'", line.Location);
            SkipBody(context, line.Indent);
            return null;
        }

        var generated = new List<PropertyMappingSyntax>();
        var body = ParseValuesWithEventSource(context, line, generated, match);
        return new SpecificationCommandSyntax(match.Groups[1].Value, body.Values, line.Location)
        {
            For = body.For,
            GeneratedValues = generated,
            InlineProperty = match.Groups["property"].Success ? match.Groups["property"].Value : null
        };
    }

    static void ParseThen(ParserContext context, SourceLine line, ThenBodyState state)
    {
        if (TryParseThenError(context, line, state.Errors)) return;

        if (ThenNoPrefixRegex().IsMatch(line.Content))
        {
            AddParsed(state.AbsentReadModels, ParseAbsentReadModel(context, line));
        }
        else if (ThenQueryPrefixRegex().IsMatch(line.Content))
        {
            AddParsed(state.Queries, ParseQuery(context, line));
        }
        else if (ReadModelPrefixRegex().IsMatch(line.Content))
        {
            AddParsed(state.ReadModels, ParseReadModel(context, line, ThenReadModelRegex(), "then"));
        }
        else
        {
            AddParsed(state.Events, ParseEventReference(context, line, ThenEventRegex(), "then"));
        }
    }

    static bool TryParseThenError(ParserContext context, SourceLine line, List<SpecificationErrorSyntax> thenErrors)
    {
        // A bare 'then error' states the operation is rejected without naming a reason - the reason a
        // recovered specification usually carries in its name rather than in an assertion.
        if (line.Content == "then error")
        {
            thenErrors.Add(new(null, line.Location));
            return true;
        }

        if (line.Content.StartsWith("then error case.", StringComparison.Ordinal))
        {
            thenErrors.Add(new(null, line.Location) { CaseValue = (CaseValueExpressionSyntax)ParseSpecificationValue(context, line.Content[11..], line.LocationAt(11)) });
            return true;
        }

        var errorMatch = ThenErrorRegex().Match(line.Content);
        if (errorMatch.Success)
        {
            thenErrors.Add(new(StringLiteral.Unescape(errorMatch.Groups[1].Value), line.Location));
            return true;
        }

        if (LineText.FirstWord(line.Content["then".Length..].Trim()) != "error") return false;

        context.Error(DiagnosticCodes.InvalidThenError, $"Invalid 'then error' declaration '{line.Content}' - expected 'then error' or 'then error \"<reason>\"'", line.Location);
        SkipBody(context, line.Indent);
        return true;
    }

    static SpecificationAbsentReadModelSyntax? ParseAbsentReadModel(ParserContext context, SourceLine line)
    {
        var match = ThenAbsentReadModelRegex().Match(line.Content);
        var block = IsAbsenceKeyBlock(context, line, match);
        if (!block && !HasInlineAbsenceKey(match))
        {
            context.Error(DiagnosticCodes.InvalidAbsentReadModelStep, $"Invalid absence assertion '{line.Content}' - expected 'then no readmodel <ReadModelType> for <key>'", line.Location);
            SkipBody(context, line.Indent);
            return null;
        }

        if (block)
        {
            // 'for' ending the line opens the key's members as an indented block.
            return new(match.Groups[1].Value, StructuredBlockParser.ParseValue(context, line, marker: null), line.Location);
        }

        var key = ParseInlineAbsenceKey(context, line, match.Groups[2]);
        var hasChildren = RejectInlineAbsenceChildren(context, line);
        return hasChildren || key is null ? null : new(match.Groups[1].Value, key, line.Location);
    }

    static bool IsAbsenceKeyBlock(ParserContext context, SourceLine line, Match match) =>
        match.Success && !match.Groups[2].Success && context.TryPeekChild(line.Indent, out _);

    static bool HasInlineAbsenceKey(Match match) =>
        match.Success && match.Groups[2].Success && !match.Groups[2].Value.EndsWith(" exactly", StringComparison.Ordinal);

    static ExpressionSyntax? ParseInlineAbsenceKey(ParserContext context, SourceLine line, Group keyGroup)
    {
        var keyText = keyGroup.Value.Trim();
        var keyStart = line.LocationAt(keyGroup.Index + (keyGroup.Value.Length - keyGroup.Value.TrimStart().Length));
        var key = IsValidAbsenceKeyText(keyText)
            ? ParseSpecificationValue(context, keyText, NeedsAbsenceKeyLocation(keyText) ? keyStart : line.Location)
            : null;
        if (key is LiteralExpressionSyntax literal)
        {
            return literal with { RawLocation = keyStart, RawLength = keyText.Length };
        }

        if (key is ObjectExpressionSyntax or CaseValueExpressionSyntax) return key;

        context.Error(DiagnosticCodes.InvalidAbsentReadModelStep, $"Invalid absence key '{keyText}' - expected exactly one concrete value.", line.Location);
        return null;
    }

    static bool IsValidAbsenceKeyText(string text) =>
        !(text.StartsWith('"') || text.StartsWith('\'')) || AbsentKeyStringRegex().IsMatch(text);

    static bool NeedsAbsenceKeyLocation(string text) =>
        text.StartsWith('{') || text.StartsWith('[') || text.StartsWith("case.", StringComparison.Ordinal);

    static bool RejectInlineAbsenceChildren(ParserContext context, SourceLine line)
    {
        var hasChildren = false;
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            context.Error(DiagnosticCodes.InvalidAbsentReadModelStep, "An absent read model assertion cannot have child mappings.", child.Location);
            hasChildren = true;
        }

        return hasChildren;
    }

    static SpecificationQuerySyntax? ParseQuery(ParserContext context, SourceLine line)
    {
        var match = ThenQueryRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidSpecificationQuery, $"Invalid 'then query' declaration '{line.Content}' - expected 'then query <Query> [exactly]'", line.Location);
            SkipBody(context, line.Indent);
            return null;
        }

        var arguments = new List<PropertyMappingSyntax>();
        var results = new List<SpecificationQueryResultSyntax>();
        SourceLocation? argumentsLocation = null;
        var hasArguments = false;
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            switch (child.Content)
            {
                case "arguments":
                    if (hasArguments)
                    {
                        context.Error(DiagnosticCodes.DuplicateSpecificationQueryArguments, $"Query assertion '{match.Groups[1].Value}' already declares arguments", child.Location);
                        context.SkipBlock(child.Indent);
                        break;
                    }

                    hasArguments = true;
                    argumentsLocation = child.Location;
                    arguments.AddRange(ParseValues(context, child, queryArguments: true));
                    break;
                case "result":
                    results.Add(new(ParseValues(context, child), child.Location));
                    break;
                default:
                    context.Error(
                        DiagnosticCodes.UnknownSpecificationQueryDirective,
                        $"Unexpected '{LineText.FirstWord(child.Content)}' in 'then query' body - expected arguments or result",
                        child.Location);
                    context.SkipBlock(child.Indent);
                    break;
            }
        }

        return new(match.Groups[1].Value, arguments, results, line.Location)
        {
            Exactly = match.Groups[2].Success,
            DirectiveLocations = argumentsLocation is null ? [] : new Dictionary<string, SourceLocation> { ["arguments"] = argumentsLocation }
        };
    }

    static SpecificationReadModelSyntax? ParseReadModel(ParserContext context, SourceLine line, Regex regex, string keyword)
    {
        var match = regex.Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidReadModelStep, $"Invalid '{keyword} readmodel' declaration '{line.Content}' - expected '{keyword} readmodel <ReadModelType>'", line.Location);
            SkipBody(context, line.Indent);
            return null;
        }

        return new(match.Groups[1].Value, ParseValues(context, line, match), line.Location)
        {
            Exactly = keyword == "then" && match.Groups["exactly"].Success,
            InlineProperty = match.Groups["property"].Success ? match.Groups["property"].Value : null
        };
    }

    static SpecificationEventSyntax? ParseEventReference(ParserContext context, SourceLine line, Regex regex, string keyword)
    {
        var match = regex.Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidEventStep, $"Invalid '{keyword}' declaration '{line.Content}' - expected '{keyword} <EventType>'", line.Location);
            SkipBody(context, line.Indent);
            return null;
        }

        var body = ParseValuesWithEventSource(context, line, inline: match, eventKeyword: keyword);
        return new SpecificationEventSyntax(match.Groups[1].Value, body.Values, line.Location)
        {
            For = body.For,
            Stream = body.Stream,
            NoStream = body.NoStream,
            Tags = body.Tags,
            NoTags = body.NoTags,
            InlineProperty = match.Groups["property"].Success ? match.Groups["property"].Value : null
        };
    }

    static (List<PropertyMappingSyntax> Values, ExpressionSyntax? For, SpecificationStreamSyntax? Stream, SpecificationNoStreamSyntax? NoStream, List<TagSyntax> Tags, SpecificationNoTagsSyntax? NoTags) ParseValuesWithEventSource(
        ParserContext context,
        SourceLine parent,
        List<PropertyMappingSyntax>? generated = null,
        Match? inline = null,
        string? eventKeyword = null)
    {
        var values = new List<PropertyMappingSyntax>();
        AddInlineValue(context, parent, inline, values);
        ExpressionSyntax? eventSource = null;
        (SpecificationStreamSyntax? Stream, SpecificationNoStreamSyntax? NoStream) route = default;
        var tagExpectations = new TagExpectations(context, eventKeyword);
        while (context.TryPeekChild(parent.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (TryParseGeneratedFixture(context, child, generated)) continue;

            var mapping = MappingRegex().Match(child.Content);
            if (tagExpectations.TryParseValue(child, mapping, values)) continue;

            if (IsRouteDirective(child))
            {
                route = ParseOccurrenceRoute(context, child, eventKeyword, route);
            }
            else if (LineText.FirstWord(child.Content) == "for")
            {
                eventSource = ParseEventSourceAssertion(context, child, eventSource);
            }
            else if (StructuredBlockParser.TryParseMapping(context, child, out var structured))
            {
                AddFixtureValue(context, values, structured);
            }
            else
            {
                ReportInvalidPropertyMapping(context, child);
            }
        }

        return (values, eventSource, route.Stream, route.NoStream, tagExpectations.Tags, tagExpectations.NoTags);
    }

    static bool TryParseGeneratedFixture(ParserContext context, SourceLine line, List<PropertyMappingSyntax>? generated)
    {
        if (generated is null || !GeneratedFixturePrefixRegex().IsMatch(line.Content)) return false;

        AddParsed(generated, ParseConcreteMapping(context, line, GeneratedFixtureRegex(), DiagnosticCodes.InvalidGeneratedFixture));
        return true;
    }

    static bool IsRouteDirective(SourceLine line) =>
        LineText.FirstWord(line.Content) == "stream" || line.Content.StartsWith("no stream", StringComparison.Ordinal);

    static (SpecificationStreamSyntax? Stream, SpecificationNoStreamSyntax? NoStream) ParseOccurrenceRoute(
        ParserContext context,
        SourceLine line,
        string? eventKeyword,
        (SpecificationStreamSyntax? Stream, SpecificationNoStreamSyntax? NoStream) existing)
    {
        if (eventKeyword is null)
        {
            context.Error(DiagnosticCodes.SpecificationStreamOnCommand, "A command occurrence cannot declare a route; assert it on a then event.", line.Location);
        }
        else if (existing.Stream is not null || existing.NoStream is not null)
        {
            context.Error(DiagnosticCodes.InvalidSpecificationStream, "An event occurrence declares at most one stream or no stream directive.", line.Location);
        }
        else if (line.Content == "no stream" && AllowsNoStream(eventKeyword))
        {
            var noStream = new SpecificationNoStreamSyntax(line.Location);
            RejectSpecificationRouteChildren(context, line);
            return (null, noStream);
        }
        else if (SpecificationStreamRegex().Match(line.Content) is { Success: true } route)
        {
            return (ParseSpecificationStream(context, line, route), null);
        }
        else
        {
            context.Error(DiagnosticCodes.InvalidSpecificationStream, "Expected 'stream Source.Stream', or 'no stream' on a then event.", line.Location);
        }

        context.SkipBlock(line.Indent);
        return existing;
    }

    static bool AllowsNoStream(string eventKeyword) => eventKeyword == "then" || eventKeyword == "when redelivered";

    static ExpressionSyntax? ParseEventSourceAssertion(ParserContext context, SourceLine line, ExpressionSyntax? existing)
    {
        var source = line.Content["for".Length..].Trim();
        if (source.Length == 0)
        {
            context.Error(DiagnosticCodes.InvalidSpecificationEventSource, "Invalid event-source assertion 'for' - expected 'for <value>'", line.Location);
            return existing;
        }

        if (existing is not null)
        {
            context.Error(DiagnosticCodes.DuplicateSpecificationEventSource, "A specification step can declare its event-source assertion only once", line.Location);
            return existing;
        }

        return ParseSpecificationValue(context, source, line.Location);
    }

    static SpecificationStreamSyntax ParseSpecificationStream(ParserContext context, SourceLine header, Match route)
    {
        PropertyMappingSyntax? streamId = null;
        var parts = new List<PropertyMappingSyntax>();
        var locations = new Dictionary<string, SourceLocation>();
        while (context.TryPeekChild(header.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (child.Content == "streamId")
            {
                if (streamId is not null || locations.ContainsKey("streamId"))
                {
                    context.Error(DiagnosticCodes.InvalidSpecificationStream, "Declare either one 'streamId = <literal>' mapping or one streamId part block.", child.Location);
                    context.SkipBlock(child.Indent);
                }
                else
                {
                    locations["streamId"] = child.Location;
                    parts = [.. EventSourceParser.ParseRouteParts(context, child, DiagnosticCodes.InvalidSpecificationStream).Select(part => part.Source is PathExpressionSyntax path && path.Path.StartsWith("case.", StringComparison.Ordinal)
                        ? part with { Source = ParseSpecificationValue(context, path.Path, path.Location) } : part)];
                }
                continue;
            }
            var mapping = SpecificationStreamIdRegex().Match(child.Content);
            if (!mapping.Success || streamId is not null || locations.ContainsKey("streamId"))
            {
                context.Error(DiagnosticCodes.InvalidSpecificationStream, "Declare either one 'streamId = <literal>' mapping or one streamId part block.", child.Location);
                context.SkipBlock(child.Indent);
                continue;
            }
            streamId = ParseSpecificationMapping(context, "streamId", mapping.Groups[1], child);
            RejectSpecificationRouteChildren(context, child);
        }

        return new(route.Groups[1].Value, route.Groups[2].Value, header.Location)
        {
            StreamId = streamId,
            StreamIdParts = parts,
            DirectiveLocations = locations,
            ReferenceLocation = header.LocationAt(route.Groups[1].Index),
            ReferenceLength = route.Groups[1].Length + 1 + route.Groups[2].Length
        };
    }

    static void RejectSpecificationRouteChildren(ParserContext context, SourceLine line)
    {
        if (context.TryPeekChild(line.Indent, out var child))
        {
            context.Error(DiagnosticCodes.InvalidSpecificationStream, "This directive cannot have children.", child.Location);
            context.SkipBlock(line.Indent);
        }
    }

    [GeneratedRegex(@"^stream\s+([A-Za-z_]\w*)\.([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex SpecificationStreamRegex();

    [GeneratedRegex(@"^streamId\s*=(?:\s+(?<1>.+)|(?<1>[^=>\n].*))$", RegexOptions.NonBacktracking)]
    private static partial Regex SpecificationStreamIdRegex();

    static List<PropertyMappingSyntax> ParseValues(ParserContext context, SourceLine parent, Match? inline = null, bool queryArguments = false)
    {
        var values = new List<PropertyMappingSyntax>();
        AddInlineValue(context, parent, inline, values);
        while (context.TryPeekChild(parent.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (ParseValueMapping(context, child) is { } value)
            {
                AddValueMapping(context, values, value, queryArguments);
            }
        }

        return values;
    }

    static PropertyMappingSyntax? ParseValueMapping(ParserContext context, SourceLine line)
    {
        var match = MappingRegex().Match(line.Content);
        if (match.Success)
        {
            return ParseSpecificationMapping(context, match.Groups[1].Value, match.Groups[2], line);
        }

        if (StructuredBlockParser.TryParseMapping(context, line, out var structured))
        {
            return structured;
        }

        ReportInvalidPropertyMapping(context, line);
        return null;
    }

    static void AddValueMapping(ParserContext context, List<PropertyMappingSyntax> values, PropertyMappingSyntax value, bool queryArguments)
    {
        if (!queryArguments)
        {
            AddFixtureValue(context, values, value);
            return;
        }

        if (values.Exists(existing => existing.Property == value.Property))
        {
            context.Error(DiagnosticCodes.UnknownSpecificationQueryArgument, $"Query argument '{value.Property}' is repeated.", value.Location, DiagnosticArguments.Empty.With("argument", DiagnosticArgument.Text(value.Property)));
        }

        values.Add(value);
    }

    static void ReportInvalidPropertyMapping(ParserContext context, SourceLine line) =>
        context.Error(DiagnosticCodes.InvalidSpecificationValue, $"Invalid property mapping '{line.Content}' - expected '<property> = <value>'", line.Location, DiagnosticArguments.Empty.With("text", DiagnosticArgument.Text(line.Content)));

    [GeneratedRegex("^id\\s+\"(" + StringLiteral.BodyPattern + ")\"$", RegexOptions.NonBacktracking)]
    private static partial Regex CallerIdRegex();

    [GeneratedRegex("^userName\\s+\"(" + StringLiteral.BodyPattern + ")\"$", RegexOptions.NonBacktracking)]
    private static partial Regex CallerUserNameRegex();

    [GeneratedRegex("^role\\s+\"(" + StringLiteral.BodyPattern + ")\"$", RegexOptions.NonBacktracking)]
    private static partial Regex CallerRoleRegex();

    [GeneratedRegex("^claim\\s+\"(" + StringLiteral.BodyPattern + ")\"\\s*=\\s*\"(" + StringLiteral.BodyPattern + ")\"$", RegexOptions.NonBacktracking)]
    private static partial Regex CallerClaimRegex();

    [GeneratedRegex(@"^given\s+clock\b", RegexOptions.NonBacktracking)]
    private static partial Regex GivenClockPrefixRegex();

    [GeneratedRegex(@"^given\s+time\s+zone\b", RegexOptions.NonBacktracking)]
    private static partial Regex GivenTimeZonePrefixRegex();

    [GeneratedRegex("^given\\s+time\\s+zone\\s+\"(" + StringLiteral.BodyPattern + ")\"$", RegexOptions.NonBacktracking)]
    private static partial Regex GivenTimeZoneRegex();

    [GeneratedRegex(@"^given\s+capture\b", RegexOptions.NonBacktracking)]
    private static partial Regex GivenCapturePrefixRegex();

    [GeneratedRegex(@"^when\s+clock\b", RegexOptions.NonBacktracking)]
    private static partial Regex WhenClockPrefixRegex();

    [GeneratedRegex(@"^when\s+trigger\b", RegexOptions.NonBacktracking)]
    private static partial Regex WhenTriggerPrefixRegex();

    [GeneratedRegex(@"^when\s+capture\b", RegexOptions.NonBacktracking)]
    private static partial Regex WhenCapturePrefixRegex();

    [GeneratedRegex(@"^when\s+query\b", RegexOptions.NonBacktracking)]
    private static partial Regex WhenQueryPrefixRegex();

    [GeneratedRegex(@"^then\s+result\b", RegexOptions.NonBacktracking)]
    private static partial Regex ThenResultPrefixRegex();

    [GeneratedRegex(@"^then\s+no\s+result\b", RegexOptions.NonBacktracking)]
    private static partial Regex NoResultRegex();

    // An instant in ISO 8601 - a date, a time to the minute or finer, and an explicit offset or Z - so the
    // same text means the same moment wherever the specification runs.
    [GeneratedRegex(@"^(given|when)\s+clock\s+""(\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(?::\d{2}(?:\.\d+)?)?(?:Z|[+-]\d{2}:\d{2}))""$", RegexOptions.NonBacktracking)]
    private static partial Regex ClockRegex();

    [GeneratedRegex(@"^when\s+trigger\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex WhenTriggerRegex();

    [GeneratedRegex(@"^(?:given|when)\s+capture\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex CaptureRegex();

    [GeneratedRegex(@"^when\s+query\s+([A-Za-z_]\w*(?:\.\w+)*)$", RegexOptions.NonBacktracking)]
    private static partial Regex WhenQueryRegex();

    [GeneratedRegex(@"^then\s+result(\s+exactly)?$", RegexOptions.NonBacktracking)]
    private static partial Regex ThenResultRegex();

    [GeneratedRegex(@"^specification\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^given\s+([A-Z]\w*(?:\.\w+)*)(?:\s+(?<property>[\w.]+)\s*=(?:\s+(?<value>.+)|(?<value>[^=>\n].*)))?$", RegexOptions.NonBacktracking)]
    private static partial Regex GivenRegex();

    [GeneratedRegex(@"^when\s+append\s+([A-Z]\w*(?:\.\w+)*)(?:\s+(?<property>[\w.]+)\s*=(?:\s+(?<value>.+)|(?<value>[^=>\n].*)))?$", RegexOptions.NonBacktracking)]
    private static partial Regex WhenAppendRegex();

    [GeneratedRegex(@"^when\s+([A-Z]\w*(?:\.\w+)*)(?:\s+(?<property>[\w.]+)\s*=(?:\s+(?<value>.+)|(?<value>[^=>\n].*)))?$", RegexOptions.NonBacktracking)]
    private static partial Regex WhenRegex();

    [GeneratedRegex(@"^then\s+([A-Z]\w*(?:\.\w+)*)(?:\s+(?<property>[\w.]+)\s*=(?:\s+(?<value>.+)|(?<value>[^=>\n].*)))?$", RegexOptions.NonBacktracking)]
    private static partial Regex ThenEventRegex();

    [GeneratedRegex(@"^then\s+query\b", RegexOptions.NonBacktracking)]
    private static partial Regex ThenQueryPrefixRegex();

    [GeneratedRegex(@"^then\s+query\s+([A-Za-z_]\w*(?:\.\w+)*)(\s+exactly)?$", RegexOptions.NonBacktracking)]
    private static partial Regex ThenQueryRegex();

    [GeneratedRegex(@"^(?:given|then)\s+readmodel\b", RegexOptions.NonBacktracking)]
    private static partial Regex ReadModelPrefixRegex();

    [GeneratedRegex(@"^given\s+readmodel\s+([A-Z]\w*(?:\.\w+)*)(?:\s+(?<property>[\w.]+)\s*=(?:\s+(?<value>.+)|(?<value>[^=>\n].*)))?$", RegexOptions.NonBacktracking)]
    private static partial Regex GivenReadModelRegex();

    [GeneratedRegex(@"^then\s+readmodel\s+([A-Z]\w*(?:\.\w+)*)(?<exactly>\s+exactly)?(?:\s+(?<property>[\w.]+)\s*=(?:\s+(?<value>.+)|(?<value>[^=>\n].*)))?$", RegexOptions.NonBacktracking)]
    private static partial Regex ThenReadModelRegex();

    [GeneratedRegex(@"^then\s+no\b", RegexOptions.NonBacktracking)]
    private static partial Regex ThenNoPrefixRegex();

    [GeneratedRegex(@"^then\s+no\s+readmodel\s+([A-Z]\w*)\s+for(?:\s+(.+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex ThenAbsentReadModelRegex();

    [GeneratedRegex("^(?:\"" + StringLiteral.BodyPattern + "\"|'(?:[^'\\\\]|\\\\.)*')$", RegexOptions.NonBacktracking)]
    private static partial Regex AbsentKeyStringRegex();

    [GeneratedRegex("^then\\s+error\\s+\"(" + StringLiteral.BodyPattern + ")\"$", RegexOptions.NonBacktracking)]
    private static partial Regex ThenErrorRegex();

    [GeneratedRegex(@"^([\w.]+)\s*=(?:\s+(?<2>.+)|(?<2>[^=>\n].*))$", RegexOptions.NonBacktracking)]
    private static partial Regex MappingRegex();

    sealed record ThenRule(Func<SourceLine, bool> Matches, Action<ParserContext, SourceLine, SpecificationBodyState> Parse);

    sealed class SpecificationBodyState(string name)
    {
        public string Name { get; } = name;

        public List<SpecificationParameterSyntax> Parameters { get; } = [];

        public List<SpecificationCaseSyntax> Cases { get; } = [];

        public GivenBodyState Given { get; } = new();

        public WhenBodyState When { get; } = new();

        public ThenBodyState Then { get; } = new();

        public List<SpecificationOperationFailureSyntax> OperationFailures { get; } = [];

        public FileReferenceSyntax? File { get; set; }

        public string? Description { get; set; }

        public Dictionary<string, SourceLocation> DirectiveLocations { get; } = [];
    }

    sealed class WhenBodyState
    {
        public bool Declared { get; set; }

        public SpecificationCommandSyntax? Command { get; set; }

        public SpecificationEventSyntax? Appended { get; set; }

        public SpecificationRedeliverySyntax? Redelivered { get; set; }

        public SpecificationClockSyntax? Clock { get; set; }

        public SpecificationTriggerSyntax? Trigger { get; set; }

        public SpecificationCaptureSyntax? Capture { get; set; }

        public SpecificationWhenQuerySyntax? Query { get; set; }
    }

    sealed class ThenBodyState
    {
        public SourceLocation? EventOrderLocation { get; set; }

        public bool NoEvents { get; set; }

        public List<SpecificationEventSyntax> Events { get; } = [];

        public List<SpecificationReadModelSyntax> ReadModels { get; } = [];

        public List<SpecificationAbsentReadModelSyntax> AbsentReadModels { get; } = [];

        public List<SpecificationQuerySyntax> Queries { get; } = [];

        public List<SpecificationQueryResultSyntax> Results { get; } = [];

        public List<SpecificationGraphSyntax> Graphs { get; } = [];

        public List<SpecificationErrorSyntax> Errors { get; } = [];

        public List<SpecificationOperationSyntax> Operations { get; } = [];

        public List<SpecificationCompensatedSyntax> Compensated { get; } = [];

        public List<SpecificationInvocationSyntax> Invocations { get; } = [];

        public SpecificationDeniedSyntax? Denied { get; set; }

        public SpecificationReturnSyntax? Returns { get; set; }

        public SpecificationNoResultSyntax? NoResult { get; set; }
    }
}
