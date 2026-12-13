// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class ReactionParser
{
    // Two triggers are the same when they name the same occurrence, wherever in the file they were written -
    // the records carry their source location, so plain equality would call two identical clauses different.
    static bool SameSource(TriggerSourceSyntax left, TriggerSourceSyntax right) => (left, right) switch
    {
        (NamedTriggerSourceSyntax first, NamedTriggerSourceSyntax second) => first.Name == second.Name,
        (IntervalTriggerSourceSyntax first, IntervalTriggerSourceSyntax second) => first.Amount == second.Amount && first.Unit == second.Unit,
        (ScheduleTriggerSourceSyntax first, ScheduleTriggerSourceSyntax second) =>
            first.Time == second.Time && first.DayOfWeek == second.DayOfWeek && first.DayOfMonth == second.DayOfMonth,
        _ => false
    };

    static ConditionSyntax? ParseWhere(ParserContext context, SourceLine line, ConditionSyntax? existing, string name)
    {
        var match = WhereRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.ExpectedCondition, $"Invalid condition '{line.Content}' - expected 'where <condition>'", line.Location);
            return existing;
        }

        if (existing is not null)
        {
            context.Error(
                DiagnosticCodes.DuplicateReactionCondition,
                $"Reaction '{name}' already declares a condition - write one condition, using 'and' or 'or' to combine",
                line.Location);
            return existing;
        }

        return ConditionParser.Parse(context, match.Groups[1].Value, line.Location) ?? existing;
    }

    [GeneratedRegex(@"^where\s+(\S.*)$", RegexOptions.NonBacktracking)]
    private static partial Regex WhereRegex();

    sealed class ReactionBody(ParserContext context, string name)
    {
        readonly List<ReactionTriggerSyntax> _triggers = [];
        readonly Dictionary<string, SourceLocation> _directiveLocations = [];
        string? _description;
        string? _documentation;
        ConditionSyntax? _where;
        ObserverFilterSyntax? _from;
        ReactionIdentitySyntax? _runsAs;
        bool _identityDeclared;

        // Whether the body already told the author something is wrong. A reaction whose only trigger is
        // misspelled has no trigger, but saying so as well turns one mistake into two diagnostics and points
        // the second at the header rather than at the line to fix.
        bool _reported;

        public ReactionSyntax Parse(SourceLine header)
        {
            while (context.TryPeekChild(header.Indent, out var line))
            {
                context.Reader.TakeSignificant();
                var keyword = LineText.FirstWord(line.Content);
                if (!ParseDirective(line, keyword))
                {
                    ParseTriggerLine(line, keyword);
                }
            }

            if (_triggers.Count == 0 && !_reported)
            {
                context.Error(DiagnosticCodes.ReactionWithoutTrigger, $"Reaction '{name}' must declare at least one trigger - nothing sets it off", header.Location);
            }

            return new(name, _triggers, header.Location, _description, _where)
            {
                Documentation = _documentation,
                From = _from,
                RunsAs = _runsAs,
                DirectiveLocations = _directiveLocations
            };
        }

        bool ParseDirective(SourceLine line, string keyword)
        {
            switch (keyword)
            {
                case "description":
                    _description = RecordFirstDirective("description", line, _description, DescriptionParser.Parse(context, line, _description, $"Reaction '{name}'"));
                    return true;
                case "documentation":
                    _documentation = DocumentationParser.Parse(context, line, _documentation, $"Reaction '{name}'", _directiveLocations);
                    return true;
                case "from":
                    _from = ObserverFilterParser.Parse(context, line, _from);
                    return true;
                case "runs":
                    _runsAs = ReactionIdentityParser.Parse(context, line, _identityDeclared) ?? _runsAs;
                    _identityDeclared = true;
                    return true;
                case "where":
                    _where = RecordFirstDirective("where", line, _where, ParseWhere(context, line, _where, name));
                    return true;
                default:
                    return false;
            }
        }

        T? RecordFirstDirective<T>(string keyword, SourceLine line, T? previous, T? parsed)
            where T : class
        {
            if (previous is null && parsed is not null)
            {
                _directiveLocations[keyword] = line.Location;
            }

            return parsed;
        }

        void ParseTriggerLine(SourceLine line, string keyword)
        {
            if (RefusalPrefixRegex().IsMatch(line.Content))
            {
                RejectMisplacedRefusal(context, line);
                _reported = true;
                return;
            }

            if (!TriggerParser.ClauseKeywords.Contains(keyword))
            {
                context.Error(
                    DiagnosticCodes.InvalidReactionTrigger,
                    $"Expected a trigger in reaction body, got '{line.Content}' - a reaction is set off by 'when <Name>', 'every <n> <unit>' or 'at <HH:mm>'",
                    line.Location);
                context.SkipBlock(line.Indent);
                _reported = true;
                return;
            }

            if (TriggerParser.ParseSource(context, line) is not { } source)
            {
                _reported = true;
                return;
            }

            if (_triggers.Exists(existing => SameSource(existing.Source, source)))
            {
                context.Error(
                    DiagnosticCodes.DuplicateReactionTrigger,
                    $"Reaction '{name}' already declares '{line.Content}' - a second says nothing the first did not",
                    line.Location);
                context.SkipBlock(line.Indent);
                return;
            }

            _triggers.Add(new TriggerBody(context).Parse(line, source));
        }
    }
}
