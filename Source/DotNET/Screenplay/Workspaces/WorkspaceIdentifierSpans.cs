// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Workspaces;

internal static partial class WorkspaceIdentifierSpans
{
    internal static bool Supports(SyntaxNode node, string member, string line)
    {
        var keyword = line.Split(' ', '\t')[0];
        return WorkspaceProvideSpans.Supports(node, member, line) ?? (node, member) switch
        {
            (SpecificationExampleSyntax, "name" or "type") => keyword == "example",
            (SpecificationSyntax, "name") => keyword == "specification",
            (SpecificationParameterSyntax, "name") => keyword == "parameter",
            (SpecificationCaseSyntax, "name") => keyword == "case",
            (CaseValueExpressionSyntax, "parameter") => line.Contains("case.", StringComparison.Ordinal),
            (PropertyMappingSyntax, "property") => line.Contains('='),
            (SpecificationCallerPersonaSyntax, "name") => line.StartsWith("given caller as ", StringComparison.Ordinal),
            (PersonaSyntax, "name") => keyword == "persona",
            (PersonaSyntax, var reference) when reference.StartsWith("audiences/", StringComparison.Ordinal) => keyword == "audience",
            (AudienceSyntax, "name") => keyword == "audience",
            (AvailabilitySyntax, "name") => keyword == "availability",
            (AudienceAvailabilityRequirementSyntax, "audience") => string.Equals(keyword, "available", StringComparison.Ordinal) || string.Equals(keyword, "for", StringComparison.Ordinal),
            (AvailabilityReferenceSyntax, "availability") => string.Equals(keyword, "available", StringComparison.Ordinal) || string.Equals(keyword, "with", StringComparison.Ordinal),
            (SinkSyntax, "name") => keyword == "sink",
            (SecretSyntax, "name") => keyword == "secret",
            (SystemSettingSyntax, "secret") => keyword == "setting" && line.Contains(" from secret ", StringComparison.Ordinal),
            (SystemSettingSyntax, "rehearsal") => keyword == "setting" && line.Contains(" in ", StringComparison.Ordinal),
            (RehearsalSyntax, "name") => keyword == "rehearsal",
            (RehearsalGrantSyntax, "audience") => keyword == "grants",
            (ReadModelSyntax or GraphSyntax, "sink") => keyword == "sink",
            (ConceptSyntax, "name") => keyword == "concept",
            (TypeSyntax, "name") => keyword == "type",
            (ModuleSyntax, "name") => keyword == "module",
            (FeatureSyntax, "name") => keyword == "feature",
            (DependsOnSyntax, "target") => keyword == "depends",
            (StorylineStepSyntax, "target") => StorylineParser.StepKeywords.ContainsKey(keyword),
            (SliceSyntax, "name") => keyword == "slice",
            (SlicePlacementSyntax, "name") => keyword == "shows",
            (CommandSyntax, "name") => keyword == "command",
            (EventSyntax, "name") => keyword == "event" || keyword == "public" || (keyword == "produces" && line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(1) == "event"),
            (ReadModelSyntax, "name") => keyword == "readmodel",
            (QuerySyntax, "name") => keyword == "query",
            (QueryToneSyntax, "field") => keyword == "tone",
            (ScreenColumnSyntax, "property") => keyword == "column",
            (QueryParameterSyntax { Matching: not null }, "name") => keyword == "filter",
            (ScreenTableSearchSyntax, "query" or "parameter") => keyword == "search",
            (ScreenDataFilterSyntax, "argument") => keyword == "filter",
            (ReactionSyntax, "name") => keyword == "reaction",
            (EventSourceSyntax, "name") => keyword == "eventsource",
            (EventStreamSyntax, "name") => keyword == "stream",
            (EventStreamIdPartSyntax, "name") => line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).Length >= 2,
            (CommandStreamSyntax or SpecificationStreamSyntax, "eventSource" or "stream") => keyword == "stream",
            (ObserverFilterSyntax, "eventSource" or "stream") => keyword == "from",
            (ConstraintSyntax, "name") => keyword == "constraint",
            (InvocationRefusalSyntax, "constraint") => keyword == "on",
            (SpecificationRedeliverySyntax, "eventType" or "reaction") => keyword == "when",
            (TypeRefSyntax, "name") => line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).Length >= 2,
            (PropertySyntax, "name") => line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).Length >= 2,
            (CompositeKeySyntax, "type") => keyword == "key",
            (ProducesSyntax, "event") => keyword == "produces",
            (SeedEventSyntax, "event") => keyword == "event" || keyword == "append",
            (CaptureAppendSyntax, "event") => keyword == "append",
            (CaptureSourceSettingSyntax, "value") => keyword == "from",
            (EventSpecSyntax, "event") => keyword == "from",
            (JoinEventSyntax, "event") => keyword == "with",
            (ClearWithSyntax, "event") => keyword == "clear",
            (RemoveWithSyntax or RemoveViaJoinSyntax, "event") => keyword == "remove",
            (ProjectionEntersOnSyntax, "event") => keyword == "enters",
            (ReducerRuleSyntax, "event") => keyword == "on",
            (EventInteractionTriggerSyntax, "eventName") => keyword == "on",
            (IntervalConstraintSyntax, "event" or "start" or "end" or "lengthProperty") => keyword == "no",
            (IntervalConstraintSyntax, var reference) when reference.StartsWith("scope/", StringComparison.Ordinal) => keyword == "no",

            (UniquePropertyConstraintSyntax or UniqueEventConstraintSyntax, "event") => keyword == "unique",
            (ConstraintSyntax, var reference) when reference.StartsWith("releasedBy/", StringComparison.Ordinal) => keyword == "released",
            (SpecificationEventSyntax, "eventType") => keyword == "given" || keyword == "then" || keyword == "and" || keyword == "when",
            (SpecificationCommandSyntax, "commandType") => keyword == "when",
            (SpecificationReadModelSyntax or SpecificationAbsentReadModelSyntax, "name") => keyword == "given" || keyword == "then" || keyword == "and",
            (SpecificationQuerySyntax, "query") => keyword == "then" || keyword == "and",
            (InvokesSyntax, "command") => keyword == "invokes",
            (SpecificationInvocationSyntax, "command") => keyword == "invokes",
            (ExecuteCommandActionSyntax, "command") => keyword == "execute",
            (NavigateActionSyntax, "screen") => keyword == "navigate",
            (OpenDialogActionSyntax, "dialogTemplate") => keyword == "open",
            (RefreshQueryActionSyntax, "query") => keyword == "refresh",
            (RaiseTriggerActionSyntax, "trigger") => keyword == "raise",
            (DialogTemplateSyntax, "name") => keyword == "dialog",
            (ScreenActionSyntax, "command") => keyword == "action",
            (ScreenActionAlternativeSyntax, "command") => keyword == "when",
            (ScreenActionOtherwiseSyntax, "command") => keyword == "otherwise",
            (FormSyntax, "for") => keyword == "form",
            (ReadsSyntax, "readModel") => keyword == "reads",
            (ProjectionSyntax, "readModel") => keyword == "projection",
            (ReducerSyntax, "readModel") => keyword == "reducer",
            (ScreenDataSyntax, "query") => keyword == "data",
            (FormPopulateViaQuerySyntax, "query") => keyword == "populate",
            (ScreenNavigateSyntax, "screen") => keyword == "navigate" || keyword == "on",
            (NamedTriggerSourceSyntax, "name") => keyword == "when",
            _ => false
        };
    }

    internal static IEnumerable<(int Offset, int Length)> Find(SyntaxNode node, string member, string line, string expected, int? identifierOffset = null)
    {
        if (identifierOffset is { } offset)
        {
            return Find(line, expected).Where(span => span.Offset == offset);
        }

        if (WorkspaceProvideSpans.Find(node, member, line, expected) is { } provided)
        {
            return provided;
        }

        if (node is IntervalConstraintSyntax && member != "name" && !member.StartsWith("releasedBy/", StringComparison.Ordinal))
        {
            return FindIntervalReference(member, line, expected);
        }

        if (node is EventSyntax && member == "name")
        {
            var match = EventHeaderRegex().Match(line);
            var group = match.Groups["name"];
            return match.Success && group.Value == expected ? [(group.Index, group.Length)] : [];
        }

        if (node is EventStreamIdPartSyntax && member == "name")
        {
            var name = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries)[0];
            return name == expected ? [(0, name.Length)] : [];
        }

        if (node is CaseValueExpressionSyntax && member == "parameter")
        {
            return Find(line, $"case.{expected}").Select(span => (span.Offset + 5, span.Length - 5));
        }

        if (node is SpecificationRedeliverySyntax && (member == "eventType" || member == "reaction"))
        {
            var match = RedeliveryRegex().Match(line);
            var group = match.Groups[member];
            return match.Success && group.Value == expected ? [(group.Index, group.Length)] : [];
        }

        if (node is ObserverFilterSyntax && (member == "eventSource" || member == "stream"))
        {
            var match = ObserverFilterRegex().Match(line);
            var group = match.Groups[member];
            return match.Success && group.Value == expected ? [(group.Index, group.Length)] : [];
        }

        if (node is CommandStreamSyntax or SpecificationStreamSyntax && (member == "eventSource" || member == "stream"))
        {
            var match = StreamRouteRegex().Match(line);
            var group = match.Groups[member];
            return match.Success && group.Value == expected ? [(group.Index, group.Length)] : [];
        }

        var searchHeader = node switch
        {
            ScreenTableSearchSyntax => TableSearchReferenceRegex().Match(line),
            ScreenDataFilterSyntax => ScreenDataFilterReferenceRegex().Match(line),
            QueryParameterSyntax { Matching: not null } => MatchingFilterNameRegex().Match(line),
            _ => null
        };
        if (searchHeader is not null)
        {
            var group = searchHeader.Groups[member];
            return group.Success && group.Value == expected ? [(group.Index, group.Length)] : [];
        }

        return Find(line, expected);
    }

    internal static IEnumerable<(int Offset, int Length)> FindMatchingArguments(string line, string expected) =>
        MatchingArgumentRegex().Matches(line).Select(match => match.Groups["argument"])
            .Where(group => group.Value == expected).Select(group => (group.Index, group.Length));

    internal static IEnumerable<(int Offset, int Length)> Find(string line, string expected)
    {
        var comment = SourceLineSplitter.CommentStart(line);
        if (comment >= 0) line = line[..comment];

        for (var position = 0; position < line.Length;)
        {
            var character = line[position];
            if (character is '\'' or '"' or '`')
            {
                var quote = character;
                position++;
                while (position < line.Length)
                {
                    if (line[position++] == '\\')
                    {
                        position = Math.Min(position + 1, line.Length);
                    }
                    else if (line[position - 1] == quote)
                    {
                        break;
                    }
                }

                continue;
            }

            if (!char.IsLetter(character) && character != '_')
            {
                position++;
                continue;
            }

            var start = position++;
            while (position < line.Length && (char.IsLetterOrDigit(line[position]) || line[position] is '_' or '.'))
            {
                position++;
            }

            if (line.AsSpan(start, position - start).SequenceEqual(expected))
            {
                yield return (start, position - start);
            }
        }
    }

    static IEnumerable<(int Offset, int Length)> FindIntervalReference(string member, string line, string expected)
    {
        var comment = SourceLineSplitter.CommentStart(line);
        var rule = ConstraintParser.IntervalRegex().Match((comment >= 0 ? line[..comment] : line).TrimEnd());
        var name = member == "lengthProperty" ? "length" : member;
        if (member.StartsWith("scope/", StringComparison.Ordinal)) name = "scope";
        var group = rule.Groups[name];
        return group.Success ? Find(group.Value, expected).Select(span => (group.Index + span.Offset, span.Length)) : [];
    }

    [GeneratedRegex(@"^search\s+sets\s+(?<query>[A-Za-z_]\w*(?:\.\w+)*)\.(?<parameter>[a-z_]\w*)", RegexOptions.NonBacktracking)]
    private static partial Regex TableSearchReferenceRegex();

    [GeneratedRegex(@"^filter\s+(?<argument>[a-z_]\w*)\s*=", RegexOptions.NonBacktracking)]
    private static partial Regex ScreenDataFilterReferenceRegex();

    [GeneratedRegex(@"^filter\s+(?<name>[a-z_]\w*)", RegexOptions.NonBacktracking)]
    private static partial Regex MatchingFilterNameRegex();

    [GeneratedRegex("""
        "(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'|`(?:\\.|[^`\\])*`|//.*|\b(?:contains|starts\s+with)\s+(?<argument>[a-z_]\w*)
        """, RegexOptions.NonBacktracking)]
    private static partial Regex MatchingArgumentRegex();

    [GeneratedRegex(@"^(?:(?:public\s+)?event|produces\s+event)\s+(?<name>[A-Za-z_]\w*)", RegexOptions.NonBacktracking)]
    private static partial Regex EventHeaderRegex();

    [GeneratedRegex(@"^when\s+redelivered\s+(?<eventType>[A-Za-z_]\w*(?:\.\w+)*)\s+to\s+(?<reaction>[A-Za-z_]\w*(?:\.\w+)*)$", RegexOptions.NonBacktracking)]
    private static partial Regex RedeliveryRegex();

    [GeneratedRegex(@"^\s*from\s+(?<eventSource>[A-Za-z_]\w*)(?:\.(?<stream>[A-Za-z_]\w*))?(?:\s|$)", RegexOptions.NonBacktracking)]
    private static partial Regex ObserverFilterRegex();

    [GeneratedRegex(@"^stream\s+(?<eventSource>[A-Za-z_]\w*)\.(?<stream>[A-Za-z_]\w*)", RegexOptions.NonBacktracking)]
    private static partial Regex StreamRouteRegex();
}
