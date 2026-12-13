// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses the <c>button</c> lines of a <c>toolbar</c> - buttons that invoke State Change slices.
/// </summary>
/// <remarks>
/// A button is <c>button &lt;id&gt; title "..." [slice &lt;Slice&gt;] [emphasis primary|secondary|quiet] [icon X]</c>, optionally followed by an indented <c>authorize</c> line. The parser reads
/// the grammar only; whether the slice exists and is a State Change slice is checked by <see cref="ToolbarButtonValidator"/>.
/// </remarks>
internal static partial class ToolbarButtonParser
{
    /// <summary>
    /// What a toolbar button line may hold, as it reads in a diagnostic.
    /// </summary>
    public const string Expected = "button <id> title \"<text>\" [slice <Module>.<Feature>.<Slice>] [emphasis primary|secondary|quiet] [icon <name>] [runs close|submit|refresh] [for item|for screen] [opens dialog|drawer|in slot <name>]";

    /// <summary>
    /// Parses a toolbar button from its already consumed line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="line">The consumed <see cref="SourceLine"/> holding the <c>button</c> line.</param>
    /// <param name="allowPosition">Whether the button may say <c>before &lt;id&gt;</c> or <c>after &lt;id&gt;</c> - in an outlet a lower level changes.</param>
    /// <returns>The parsed <see cref="ToolbarButtonSyntax"/>, or <c>null</c> when the line has no usable id.</returns>
    public static ToolbarButtonSyntax? Parse(ParserContext context, SourceLine line, bool allowPosition = false)
    {
        var head = ButtonRegex().Match(line.Content);
        if (!head.Success)
        {
            context.Error(DiagnosticCodes.InvalidToolbarButton, $"Invalid toolbar button '{line.Content}' - expected {Expected}", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var id = head.Groups[1].Success ? StringLiteral.Unescape(head.Groups[1].Value) : head.Groups[2].Value;
        var button = new Button(context, line, id);
        button.ReadHeader(head.Groups[3].Value);
        button.ReadChildren(allowPosition);
        return button.ToSyntax();
    }

    [GeneratedRegex("^button\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|([A-Za-z_][\\w-]*))(?:\\s+(.*))?$", RegexOptions.NonBacktracking)]
    private static partial Regex ButtonRegex();

    private sealed partial class Button(ParserContext context, SourceLine line, string id)
    {
        internal ToolbarButtonSyntax ToSyntax() => new(id, _title ?? string.Empty, line.Location)
        {
            Slice = _slice,
            Emphasis = _emphasis,
            Icon = _icon,
            Runs = _runs,
            Position = _placement,
            Authorize = _authorize,
            Confirm = _confirm,
            Subject = _subject,
            Opens = _opens,
            OpensSlot = _opensSlot,
            EnabledWhen = _enabledWhen,
            Choices = _choices
        };
    }
}
