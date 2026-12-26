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
        var reference = (node, member);
        return WorkspaceProvideSpans.Supports(node, member, line)
            ?? SupportsLineShape(reference, keyword, line)
            ?? (keyword == (NameKeyword(reference) ?? ReferenceKeyword(reference)));
    }

    internal static IEnumerable<(int Offset, int Length)> Find(SyntaxNode node, string member, string line, string expected, int? identifierOffset = null)
    {
        if (identifierOffset is { } offset)
        {
            var candidates = IsRehearsalName(node, member) ? FindRehearsalName(new ReferenceSearch(member, line, expected)) : Find(line, expected);
            return candidates.Where(span => span.Offset == offset);
        }

        return WorkspaceProvideSpans.Find(node, member, line, expected)
            ?? FindSpecialReference(node, new ReferenceSearch(member, line, expected))
            ?? Find(line, expected);
    }

    internal static IEnumerable<(int Offset, int Length)> FindMatchingArguments(string line, string expected) =>
        MatchingArgumentRegex().Matches(line).Select(match => match.Groups["argument"])
            .Where(group => group.Value == expected).Select(group => (group.Index, group.Length));

    internal static IEnumerable<(int Offset, int Length)> Find(string line, string expected)
    {
        line = WithoutComment(line);

        for (var position = 0; position < line.Length;)
        {
            var character = line[position];
            if (character is '\'' or '"' or '`')
            {
                position = SkipQuotedText(line, position + 1, character);
                continue;
            }

            if (!IsIdentifierStart(character))
            {
                position++;
                continue;
            }

            var start = position;
            position = SkipIdentifier(line, start + 1);

            if (line.AsSpan(start, position - start).SequenceEqual(expected))
            {
                yield return (start, position - start);
            }
        }
    }

    static bool? SupportsLineShape((SyntaxNode Node, string Member) reference, string keyword, string line) => reference switch
    {
        (PropertyChoiceSyntax, "property" or "query" or "show") => keyword == "choose",
        (CaseValueExpressionSyntax, "parameter") => line.Contains("case.", StringComparison.Ordinal),
        (PropertyMappingSyntax, "property") => line.Contains('='),
        (SpecificationCallerPersonaSyntax, "name") => line.StartsWith("given caller as ", StringComparison.Ordinal),
        (AudienceAvailabilityRequirementSyntax, "audience") => string.Equals(keyword, "available", StringComparison.Ordinal) || string.Equals(keyword, "for", StringComparison.Ordinal) || string.Equals(keyword, "overrides", StringComparison.Ordinal),
        (AvailabilityReferenceSyntax, "availability") => string.Equals(keyword, "available", StringComparison.Ordinal) || string.Equals(keyword, "with", StringComparison.Ordinal),
        (SystemSettingSyntax, "secret") => keyword == "setting" && line.Contains(" from secret ", StringComparison.Ordinal),
        (SystemSettingSyntax, "rehearsal") => keyword == "setting" && line.Contains(" in ", StringComparison.Ordinal),
        (StorylineStepSyntax, "target") => StorylineParser.StepKeywords.ContainsKey(keyword),
        (EventSyntax, "name") => keyword == "event" || keyword == "public" || (keyword == "produces" && line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(1) == "event"),
        (EventStreamIdPartSyntax, "name") => line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).Length >= 2,
        (TypeRefSyntax, "name") => line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).Length >= 2,
        (PropertySyntax, "name") => line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).Length >= 2,
        (SeedEventSyntax, "event") => keyword == "event" || keyword == "append",
        (SpecificationEventSyntax, "eventType") => keyword == "given" || keyword == "then" || keyword == "and" || keyword == "when",
        (SpecificationReadModelSyntax or SpecificationAbsentReadModelSyntax, "name") => keyword == "given" || keyword == "then" || keyword == "and",
        (SpecificationQuerySyntax, "query") => keyword == "then" || keyword == "and",
        (ScreenNavigateSyntax, "screen") => keyword == "navigate" || keyword == "on",
        (QueryComputedFieldSyntax, "from" or "to") => keyword == "compute",
        (ScreenProvisionMappingSyntax, "path") => ProvisionMappingRegex().IsMatch(line),
        _ => null
    };

    static string? NameKeyword((SyntaxNode Node, string Member) reference) => reference switch
    {
        (SpecificationSyntax, "name") => "specification",
        (SpecificationParameterSyntax, "name") => "parameter",
        (SpecificationCaseSyntax, "name") => "case",
        (PersonaSyntax, "name") => "persona",
        (AudienceSyntax, "name") => "audience",
        (AvailabilitySyntax, "name") => "availability",
        (SinkSyntax, "name") => "sink",
        (SecretSyntax, "name") => "secret",
        (RehearsalSyntax, "name") => "rehearsal",
        (ConceptSyntax, "name") => "concept",
        (TypeSyntax, "name") => "type",
        (ModuleSyntax, "name") => "module",
        (FeatureSyntax, "name") => "feature",
        (SliceSyntax, "name") => "slice",
        (SlicePlacementSyntax, "name") => "shows",
        (CommandSyntax, "name") => "command",
        (ReadModelSyntax, "name") => "readmodel",
        (QuerySyntax, "name") => "query",
        (QueryParameterSyntax { Matching: not null }, "name") => "filter",
        (ReactionSyntax, "name") => "reaction",
        (EventSourceSyntax, "name") => "eventsource",
        (EventStreamSyntax, "name") => "stream",
        (ConstraintSyntax, "name") => "constraint",
        (SystemSyntax, "name") => "system",
        (AbilitySyntax, "name") => "ability",
        (DialogTemplateSyntax, "name") => "dialog",
        (ScreenSyntax, "name") => "screen",
        (NamedTriggerSourceSyntax, "name") => "when",
        _ => null
    };

    static string? ReferenceKeyword((SyntaxNode Node, string Member) reference) => reference switch
    {
        (ApproveSyntax, "by") => "approve",
        (SpecificationExampleSyntax, "name" or "type") => "example",
        (PersonaSyntax, var member) when member.StartsWith("audiences/", StringComparison.Ordinal) => "audience",
        (RehearsalGrantSyntax, "audience") => "grants",
        (ReadModelSyntax or GraphSyntax, "sink") => "sink",
        (DependsOnSyntax, "target") => "depends",
        (QueryToneSyntax, "field") => "tone",
        (QueryComputedFieldSyntax, "field") => "compute",
        (ScreenColumnSyntax, "property") => "column",
        (ScreenFieldSyntax, "property") => "field",
        (ScreenTableSearchSyntax, "query" or "parameter") => "search",
        (ScreenDataFilterSyntax, "argument") => "filter",
        (CommandStreamSyntax or SpecificationStreamSyntax, "eventSource" or "stream") => "stream",
        (ObserverFilterSyntax, "eventSource" or "stream") => "from",
        (InvocationRefusalSyntax, "constraint") => "on",
        (SpecificationRedeliverySyntax, "eventType" or "reaction") => "when",
        (CompositeKeySyntax, "type") => "key",
        (ProducesSyntax, "event") => "produces",
        (CaptureAppendSyntax, "event") => "append",
        (CaptureSourceSettingSyntax, "value") => "from",
        (EventSpecSyntax, "event") => "from",
        (JoinEventSyntax, "event") => "with",
        (ClearWithSyntax, "event") => "clear",
        (RemoveWithSyntax or RemoveViaJoinSyntax, "event") => "remove",
        (ProjectionEntersOnSyntax, "event") => "enters",
        (ReducerRuleSyntax, "event") => "on",
        (EventInteractionTriggerSyntax, "eventName") => "on",
        (IntervalConstraintSyntax, "event" or "start" or "end" or "lengthProperty") => "no",
        (IntervalConstraintSyntax, var member) when member.StartsWith("scope/", StringComparison.Ordinal) => "no",
        (UniquePropertyConstraintSyntax or UniqueEventConstraintSyntax, "event") => "unique",
        (ConstraintSyntax, var member) when member.StartsWith("releasedBy/", StringComparison.Ordinal) => "released",
        (SpecificationCommandSyntax, "commandType") => "when",
        (InvokesSyntax, "command") => "invokes",
        (SpecificationInvocationSyntax, "command") => "invokes",
        (ExecuteCommandActionSyntax, "command") => "execute",
        (NavigateActionSyntax, "screen") => "navigate",
        (UsesScreenSyntax, "screen") => "uses",
        (OpenDialogActionSyntax or OpenScreenDialogActionSyntax, "dialogTemplate" or "screen") => "open",
        (ToolbarItemSyntax { Kind: ToolbarItemKind.ScreenDialog or ToolbarItemKind.Navigate }, "target") => "item",
        (RefreshQueryActionSyntax, "query") => "refresh",
        (RaiseTriggerActionSyntax, "trigger") => "raise",
        (ScreenActionSyntax, "command") => "action",
        (ScreenActionAlternativeSyntax, "command") => "when",
        (ScreenActionOtherwiseSyntax, "command") => "otherwise",
        (FormSyntax, "for") => "form",
        (ReadsSyntax, "readModel") => "reads",
        (ProjectionSyntax, "readModel") => "projection",
        (ReducerSyntax, "readModel") => "reducer",
        (ScreenDataSyntax, "query") => "data",
        (FormPopulateViaQuerySyntax, "query") => "populate",
        _ => null
    };

    static IEnumerable<(int Offset, int Length)>? FindSpecialReference(SyntaxNode node, ReferenceSearch search) => (node, search.Member) switch
    {
        (IntervalConstraintSyntax, not "name") when !search.Member.StartsWith("releasedBy/", StringComparison.Ordinal) => FindIntervalReference(search),
        (EventStreamIdPartSyntax, "name") => FindStreamPart(search),
        (RehearsalSyntax or SystemSettingSyntax, "name" or "rehearsal") when IsRehearsalName(node, search.Member) => FindRehearsalName(search),
        (CaseValueExpressionSyntax, "parameter") => Find(search.Line, $"case.{search.Expected}").Select(span => (span.Offset + 5, span.Length - 5)),
        _ => FindHeaderReference(node, search)
    };

    // A rehearsal name may contain hyphens, which no other identifier does, so it is read by its own shape rather than by Find.
    static bool IsRehearsalName(SyntaxNode node, string member) => (node, member) is (RehearsalSyntax, "name") or (SystemSettingSyntax, "rehearsal");

    static IEnumerable<(int Offset, int Length)> FindRehearsalName(ReferenceSearch search)
    {
        var line = WithoutComment(search.Line);
        var group = (search.Member == "name" ? RehearsalDeclarationRegex().Match(line) : RehearsalSettingRegex().Match(line)).Groups["name"];
        return group.Success && group.Value == search.Expected ? [(group.Index, group.Length)] : [];
    }

    [GeneratedRegex(@"^rehearsal\s+(?<name>[A-Za-z][A-Za-z0-9-]*)\s*$", RegexOptions.NonBacktracking)]
    private static partial Regex RehearsalDeclarationRegex();

    [GeneratedRegex(@"^setting\s+[A-Za-z_]\w*\s+in\s+(?<name>[A-Za-z][A-Za-z0-9-]*)", RegexOptions.NonBacktracking)]
    private static partial Regex RehearsalSettingRegex();

    static IEnumerable<(int Offset, int Length)> FindStreamPart(ReferenceSearch search)
    {
        var name = search.Line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries)[0];
        return name == search.Expected ? [(0, name.Length)] : [];
    }

    static IEnumerable<(int Offset, int Length)>? FindHeaderReference(SyntaxNode node, ReferenceSearch search)
    {
        var header = (node, search.Member) switch
        {
            (ApproveSyntax, "by") => CommandApproverRegex(),
            (EventSyntax, "name") => EventHeaderRegex(),
            (ScreenSyntax, "name") => ScreenDeclarationRegex(),
            (UsesScreenSyntax, "screen") => ScreenAdoptionRegex(),
            (ScreenProvisionMappingSyntax, "path") => ProvisionMappingRegex(),
            (OpenScreenDialogActionSyntax, "screen") => ScreenDialogActionReferenceRegex(),
            (ToolbarItemSyntax { Kind: ToolbarItemKind.ScreenDialog or ToolbarItemKind.Navigate }, "target") => ToolbarScreenReferenceRegex(),
            (PropertyChoiceSyntax, "property" or "query" or "show") => PropertyChoiceRegex(),
            (SpecificationRedeliverySyntax, "eventType" or "reaction") => RedeliveryRegex(),
            (ObserverFilterSyntax, "eventSource" or "stream") => ObserverFilterRegex(),
            (CommandStreamSyntax or SpecificationStreamSyntax, "eventSource" or "stream") => StreamRouteRegex(),
            _ => null
        };
        return header is null ? FindFilterReference(node, search) : FindHeaderGroup(header, search);
    }

    [GeneratedRegex(@"^approve\s+by\s+(?<by>[A-Za-z_]\w*)(?:\s|$)", RegexOptions.NonBacktracking)]
    private static partial Regex CommandApproverRegex();

    [GeneratedRegex(@"^screen\s+(?<name>[A-Za-z_]\w*)", RegexOptions.NonBacktracking)]
    private static partial Regex ScreenDeclarationRegex();

    [GeneratedRegex(@"^uses\s+screen\s+(?<screen>[A-Za-z_]\w*(?:\.\w+)*)", RegexOptions.NonBacktracking)]
    private static partial Regex ScreenAdoptionRegex();

    [GeneratedRegex(@"^[A-Za-z_]\w*\s+from\s+(?<path>[A-Za-z_]\w*(?:\.\w+)*)", RegexOptions.NonBacktracking)]
    private static partial Regex ProvisionMappingRegex();

    [GeneratedRegex(@"^open\s+dialog\s+screen\s+(?<screen>[A-Za-z_]\w*(?:\.\w+)*)", RegexOptions.NonBacktracking)]
    private static partial Regex ScreenDialogActionReferenceRegex();

    [GeneratedRegex(@"^item\s+[A-Za-z_]\w*\s+(?:dialog\s+screen|navigate)\s+(?:to\s+)?(?<target>[A-Za-z_]\w*(?:\.\w+)*)", RegexOptions.NonBacktracking)]
    private static partial Regex ToolbarScreenReferenceRegex();

    static IEnumerable<(int Offset, int Length)> FindHeaderGroup(Regex header, ReferenceSearch search)
    {
        var match = header.Match(search.Line);
        var group = match.Groups[search.Member];
        return match.Success && group.Value == search.Expected ? [(group.Index, group.Length)] : [];
    }

    static IEnumerable<(int Offset, int Length)>? FindFilterReference(SyntaxNode node, ReferenceSearch search)
    {
        var header = node switch
        {
            ScreenTableSearchSyntax => TableSearchReferenceRegex(),
            ScreenDataFilterSyntax => ScreenDataFilterReferenceRegex(),
            QueryParameterSyntax { Matching: not null } => MatchingFilterNameRegex(),
            _ => null
        };
        if (header is null) return null;
        var group = header.Match(search.Line).Groups[search.Member];
        return group.Success && group.Value == search.Expected ? [(group.Index, group.Length)] : [];
    }

    static int SkipQuotedText(string line, int position, char quote)
    {
        while (position < line.Length)
        {
            var character = line[position++];
            if (character == quote) break;
            if (character == '\\') position = Math.Min(position + 1, line.Length);
        }

        return position;
    }

    static bool IsIdentifierStart(char character) => char.IsLetter(character) || character == '_';

    static int SkipIdentifier(string line, int position)
    {
        while (position < line.Length && IsIdentifierPart(line[position]))
        {
            position++;
        }

        return position;
    }

    static bool IsIdentifierPart(char character) => char.IsLetterOrDigit(character) || character is '_' or '.';

    static string WithoutComment(string line)
    {
        var comment = SourceLineSplitter.CommentStart(line);
        return comment >= 0 ? line[..comment] : line;
    }

    static IEnumerable<(int Offset, int Length)> FindIntervalReference(ReferenceSearch search)
    {
        var rule = ConstraintParser.IntervalRegex().Match(WithoutComment(search.Line).TrimEnd());
        var name = search.Member == "lengthProperty" ? "length" : search.Member;
        if (search.Member.StartsWith("scope/", StringComparison.Ordinal)) name = "scope";
        var group = rule.Groups[name];
        return group.Success ? Find(group.Value, search.Expected).Select(span => (group.Index + span.Offset, span.Length)) : [];
    }

    [GeneratedRegex(@"^choose\s+(?<property>[A-Za-z_]\w*)\s+from\s+query\s+(?<query>[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)\s+show\s+(?<show>[A-Za-z_]\w*)", RegexOptions.NonBacktracking)]
    private static partial Regex PropertyChoiceRegex();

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

    readonly record struct ReferenceSearch(string Member, string Line, string Expected);
}
