// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

internal static partial class ToolbarButtonParser
{
    /// <summary>
    /// Parses the condition of an <c>enabled when</c> line, in the guarded-action condition grammar.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="line">The consumed <c>enabled when</c> line.</param>
    /// <param name="text">The condition text.</param>
    /// <returns>The parsed <see cref="ConditionSyntax"/>, or <c>null</c> when it does not parse.</returns>
    internal static ConditionSyntax? ParseEnabledWhen(ParserContext context, SourceLine line, string text)
    {
        var condition = ConditionParser.Parse(context, text, line.Location, strict: true);
        if (condition is not null)
        {
            ScreenParser.ValidateGuardedCondition(context, condition);
        }

        return condition;
    }

    /// <summary>
    /// Gets whether a line is an <c>enabled when &lt;condition&gt;</c> line, and its condition text.
    /// </summary>
    /// <param name="content">The line content.</param>
    /// <param name="condition">The condition text, when it is.</param>
    /// <returns><c>true</c> when the line is an <c>enabled when</c> line.</returns>
    internal static bool IsEnabledWhen(string content, out string condition)
    {
        var match = EnabledWhenRegex().Match(content);
        condition = match.Success ? match.Groups[1].Value : string.Empty;
        return match.Success;
    }

    [GeneratedRegex(@"^enabled\s+when\s+(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex EnabledWhenRegex();

    [GeneratedRegex("^confirm\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\$strings\\.\\w+(?:\\.\\w+)*))$", RegexOptions.NonBacktracking)]
    private static partial Regex ConfirmRegex();

    private sealed partial class Button
    {
        readonly List<PropertyChoiceSyntax> _choices = [];
        AuthorizeSyntax? _authorize;
        string? _confirm;
        ConditionSyntax? _enabledWhen;
        OutletPositionSyntax? _placement;

        bool OpensCommand => (_slice, _runs, _opens) is (not null, null, not HookOpening.Runs);

        internal void ReadChildren(bool allowPosition)
        {
            while (context.TryPeekChild(line.Indent, out var child))
            {
                context.Reader.TakeSignificant();
                ReadChild(child, allowPosition);
            }

            if (!OpensCommand)
            {
                foreach (var choice in _choices)
                {
                    context.Error(DiagnosticCodes.InvalidToolbarButton, $"Toolbar button '{id}' must open a command slice to choose '{choice.Property}'", choice.Location);
                }

                _choices.Clear();
            }
        }

        void ReadChild(SourceLine child, bool allowPosition)
        {
            if (allowPosition && TryReadPosition(child)) return;
            if (TryReadAuthorization(child)) return;
            if (child.Content == "runs")
            {
                ReadRuns(child);
                return;
            }

            if (TryReadEnabledWhen(child)) return;
            if (TryReadConfirmation(child)) return;
            if (PropertyChoiceParser.Read(context, child, _choices, (DiagnosticCodes.InvalidToolbarButton, true))) return;

            context.Error(DiagnosticCodes.InvalidToolbarButton, $"Unexpected '{child.Content}' under toolbar button '{id}' - a button takes one 'runs', 'enabled when', 'confirm' and 'authorize' line, an outlet position and 'choose' lines, and nothing else", child.Location);
            context.SkipBlock(child.Indent);
        }

        bool TryReadPosition(SourceLine child)
        {
            if (!OutletParser.TryParsePosition(child, out var parsed)) return false;
            if (_placement is not null)
            {
                OutletParser.ReportRepeatedPosition(context, child, id);
            }

            _placement ??= parsed;
            return true;
        }

        bool TryReadAuthorization(SourceLine child)
        {
            if (LineText.FirstWord(child.Content) != "authorize" || _authorize is not null) return false;

            _authorize = AuthorizeParser.Parse(context, child);
            return true;
        }

        bool TryReadEnabledWhen(SourceLine child)
        {
            if (_enabledWhen is not null || !IsEnabledWhen(child.Content, out var enabled)) return false;

            _enabledWhen = ParseEnabledWhen(context, child, enabled);
            return true;
        }

        bool TryReadConfirmation(SourceLine child)
        {
            if (_confirm is not null || ConfirmRegex().Match(child.Content) is not { Success: true } match) return false;

            _confirm = match.Groups[1].Success ? StringLiteral.Unescape(match.Groups[1].Value) : match.Groups[2].Value;
            return true;
        }

        void ReadRuns(SourceLine child)
        {
            if (_runs is not null)
            {
                context.Error(DiagnosticCodes.InvalidToolbarButton, $"Toolbar button '{id}' runs the built-in '{_runs}' and its slice - a button runs one or the other", child.Location);
                return;
            }

            if (_opens is not null)
            {
                var stated = _opens == HookOpening.Runs ? "states 'runs' more than once" : "both runs and opens - a button that runs its slice opens nothing";
                context.Error(DiagnosticCodes.InvalidToolbarButton, $"Toolbar button '{id}' {stated}", child.Location);
                return;
            }

            _opens = HookOpening.Runs;
        }
    }
}
