// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

internal static partial class ArrangementParser
{
    static void AddSlot(ParserContext context, SourceLine line, List<SlotSyntax> slots, List<RetiredForm> retired)
    {
        var match = SlotDeclarationRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(
                DiagnosticCodes.InvalidLayoutSlotName,
                $"Invalid slot declaration '{line.Content}' - expected an identifier, optionally followed by a role ('page', 'pane' or 'panel'), 'routed [by <param>]', 'primary' and 'optional', in that order",
                line.Location);
            context.SkipBlock(line.Indent);
            return;
        }

        var slot = new SlotSyntax(match.Groups[1].Value, line.Location)
        {
            Role = match.Groups[2].Success ? Enum.Parse<SlotRole>(match.Groups[2].Value, ignoreCase: true) : null,
            Routed = match.Groups[3].Success,
            RoutedBy = match.Groups[4].Success ? match.Groups[4].Value : null,
            Primary = match.Groups[5].Success,
            Optional = match.Groups[6].Success
        };
        if (context.TryPeekChild(line.Indent, out _))
        {
            context.Error(
                DiagnosticCodes.UnknownLayoutDirective,
                $"Unexpected block under '{line.Content}' - a slot declaration names a slot and nothing more; arrange slots in the 'arrangement' block",
                line.Location);
            retired.Add(ReadSlotItems(context, line, slot));
            return;
        }

        if (match.Groups[7].Success)
        {
            context.Error(
                DiagnosticCodes.RemovedSlotContribution,
                SlotsAndOutletsMigration.Replaced($"'contributes {match.Groups[7].Value}' on slot '{match.Groups[1].Value}'", $"outlet {match.Groups[7].Value} of navigation in {match.Groups[1].Value}"),
                line.Location);
            retired.Add(new RetiredSlotContribution(slot, match.Groups[7].Value, line.Location));
        }

        AddSlot(slots, slot);
    }

    // A slot holding items is not a slot declaration. The block is read quietly so a migration can turn the items into
    // an outlet: a toolbar line with its buttons and items, and bare buttons, count as items; anything else is left for review.
    static RetiredSlotItems ReadSlotItems(ParserContext context, SourceLine line, SlotSyntax slot)
    {
        var quiet = context.Quiet();
        ScreenToolbarSyntax? toolbar = null;
        var buttons = new List<ToolbarButtonSyntax>();
        var others = new List<SourceLocation>();
        while (quiet.TryPeekChild(line.Indent, out var child))
        {
            quiet.Reader.TakeSignificant();
            switch (LineText.FirstWord(child.Content))
            {
                case "toolbar" when toolbar is null:
                    toolbar = ScreenParser.ParseToolbar(quiet, child);
                    break;
                case "button" when ToolbarButtonParser.Parse(quiet, child) is { } button:
                    buttons.Add(button);
                    break;
                default:
                    others.Add(child.Location);
                    quiet.SkipBlock(child.Indent);
                    break;
            }
        }

        return new(slot, toolbar, buttons, others, line.Location);
    }

    static void AddSlot(List<SlotSyntax> slots, SlotSyntax slot)
    {
        if (!slots.Exists(existing => existing.Name == slot.Name))
        {
            slots.Add(slot);
        }
    }

    [GeneratedRegex(@"^([a-z_]\w*)(?:\s+(page|pane|panel))?(?:\s+(routed)(?:\s+by\s+([A-Za-z_]\w*))?)?(?:\s+(primary))?(?:\s+(optional))?(?:\s+contributes\s+([A-Za-z_]\w*))?$", RegexOptions.NonBacktracking)]
    private static partial Regex SlotDeclarationRegex();
}
