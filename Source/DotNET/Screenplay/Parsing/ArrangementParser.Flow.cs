// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

internal static partial class ArrangementParser
{
    static ArrangementSyntax ParseFlow(ParserContext context, SourceLine header, StructureName structure, List<SlotSyntax> slots)
    {
        var children = new List<ArrangementNodeSyntax>();
        var overrides = new List<ArrangementOverrideSyntax>();
        var seenOverrides = new HashSet<(string? Width, string? Height)>();

        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            switch (LineText.FirstWord(line.Content))
            {
                case "when":
                    ReadOverride(context, line, overrides, seenOverrides);
                    break;
                case "variant":
                    context.Error(
                        DiagnosticCodes.ArrangementDirectiveMismatch,
                        $"The {structure.Keyword} '{structure.Name}' arranges by 'flow' but declares a 'variant' - variants belong to 'arrangement freeform'",
                        line.Location);
                    context.SkipBlock(line.Indent);
                    break;
                default:
                    AddFlowNode(context, line, children);
                    break;
            }
        }

        var root = new ArrangementContainerSyntax(ArrangementContainerKind.Flat, children, header.Location);
        CollectSlots(root, slots);
        return new(ArrangementMode.Flow, header.Location, root, overrides);
    }

    static void ReadOverride(ParserContext context, SourceLine line, List<ArrangementOverrideSyntax> overrides, HashSet<(string? Width, string? Height)> seenOverrides)
    {
        var parsed = ParseOverride(context, line);
        if (!seenOverrides.Add((parsed.Width, parsed.Height)))
        {
            context.Error(DiagnosticCodes.DuplicateArrangementOverride, "This arrangement already declares a 'when' override for this width/height combination", line.Location);
            return;
        }

        overrides.Add(parsed);
    }

    static List<ArrangementNodeSyntax> ParseFlowChildren(ParserContext context, SourceLine parent)
    {
        var children = new List<ArrangementNodeSyntax>();
        while (context.TryPeekChild(parent.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            AddFlowNode(context, line, children);
        }

        return children;
    }

    static void AddFlowNode(ParserContext context, SourceLine line, List<ArrangementNodeSyntax> children)
    {
        if (ParseNode(context, line) is { } node)
        {
            children.Add(node);
        }
    }

    static ArrangementOverrideSyntax ParseOverride(ParserContext context, SourceLine header)
    {
        var match = OverrideRegex().Match(header.Content);
        if (!match.Success)
        {
            context.Error(
                DiagnosticCodes.InvalidArrangementOverride,
                $"Invalid 'when' declaration '{header.Content}' - expected 'when width <compact|regular>[, height <compact|regular>]' or 'when height <compact|regular>'",
                header.Location);
            context.SkipBlock(header.Indent);
            return new(null, null, new ArrangementContainerSyntax(ArrangementContainerKind.Flat, [], header.Location), header.Location);
        }

        var width = match.Groups[1].Success ? match.Groups[1].Value : null;
        var height = match.Groups[2].Success ? match.Groups[2].Value : null;
        height ??= match.Groups[3].Success ? match.Groups[3].Value : null;

        var root = new ArrangementContainerSyntax(ArrangementContainerKind.Flat, ParseFlowChildren(context, header), header.Location);
        return new(width, height, root, header.Location);
    }

    static ArrangementNodeSyntax? ParseNode(ParserContext context, SourceLine line)
    {
        var firstWord = LineText.FirstWord(line.Content);
        return firstWord == "row" || firstWord == "column" || firstWord == "grid"
            ? ParseContainer(context, line, firstWord)
            : ParseSlotLeaf(context, line);
    }

    static double? ContainerGrow(Match match)
    {
        if (!match.Groups[5].Success)
        {
            return null;
        }

        return match.Groups[6].Success ? double.Parse(match.Groups[6].Value, CultureInfo.InvariantCulture) : 1d;
    }

    static ArrangementContainerSyntax? ParseContainer(ParserContext context, SourceLine line, string keyword)
    {
        var match = ContainerRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidArrangementContainer, $"Invalid '{keyword}' declaration '{line.Content}' - expected '{keyword}', optionally followed by 'gap <number>', 'columns <n>', 'rows <n>', 'grow [<number>]' and 'span <n>'", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var gap = OptionalInteger(match.Groups[2]);
        var kind = keyword switch
        {
            "row" => ArrangementContainerKind.Row,
            "column" => ArrangementContainerKind.Column,
            _ => ArrangementContainerKind.Grid,
        };

        var isGrid = kind == ArrangementContainerKind.Grid;
        if (!isGrid && HasGridDimensions(match))
        {
            context.Error(DiagnosticCodes.InvalidArrangementContainer, $"Invalid '{keyword}' declaration '{line.Content}' - 'columns' and 'rows' apply to a 'grid' only", line.Location);
        }

        return new(kind, ParseFlowChildren(context, line), line.Location, gap)
        {
            Columns = isGrid ? OptionalInteger(match.Groups[3]) : null,
            Rows = isGrid ? OptionalInteger(match.Groups[4]) : null,
            Grow = ContainerGrow(match),
            Span = OptionalInteger(match.Groups[7])
        };
    }

    static bool HasGridDimensions(Match match) => match.Groups[3].Success || match.Groups[4].Success;

    static ArrangementSlotSyntax? ParseSlotLeaf(ParserContext context, SourceLine line)
    {
        var match = SlotLeafRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(
                DiagnosticCodes.InvalidArrangementSlotAttributes,
                $"Invalid slot '{line.Content}' - expected an identifier, optionally followed by 'width <n>', 'height <n>', 'grow [<number>]' or 'span <n>'",
                line.Location);
            return null;
        }

        return new(
            match.Groups[1].Value,
            line.Location,
            OptionalInteger(match.Groups[2]),
            OptionalInteger(match.Groups[3]),
            match.Groups[4].Success,
            OptionalInteger(match.Groups[6]))
        {
            GrowFactor = match.Groups[5].Success ? double.Parse(match.Groups[5].Value, CultureInfo.InvariantCulture) : null
        };
    }

    static int? OptionalInteger(Group group) => group.Success ? int.Parse(group.Value, CultureInfo.InvariantCulture) : null;

    /// <summary>
    /// Adds every slot the tree positions that the body did not already declare.
    /// </summary>
    /// <param name="node">The <see cref="ArrangementNodeSyntax"/> to walk.</param>
    /// <param name="slots">The slots declared so far, added to in place.</param>
    /// <remarks>
    /// The flat list is deliberately kept separate from the tree: it is what a slot <em>is</em>, while the
    /// tree is where it sits. Positioning a slot the body never named still declares it, so an arrangement
    /// on its own remains a complete declaration.
    /// </remarks>
    static void CollectSlots(ArrangementNodeSyntax node, List<SlotSyntax> slots)
    {
        switch (node)
        {
            case ArrangementSlotSyntax slot:
                AddSlot(slots, new(slot.Name, slot.Location));
                break;
            case ArrangementContainerSyntax container:
                foreach (var child in container.Children)
                {
                    CollectSlots(child, slots);
                }

                break;
        }
    }

    [GeneratedRegex(@"^(row|column|grid)(?:\s+gap\s+(\d+))?(?:\s+columns\s+(\d+))?(?:\s+rows\s+(\d+))?(?:\s+(grow)(?:\s+(\d+(?:\.\d+)?))?)?(?:\s+span\s+(\d+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex ContainerRegex();

    [GeneratedRegex(@"^([a-z_]\w*)(?:\s+width\s+(\d+))?(?:\s+height\s+(\d+))?(?:\s+(grow)(?:\s+(\d+(?:\.\d+)?))?)?(?:\s+span\s+(\d+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex SlotLeafRegex();

    [GeneratedRegex(@"^when\s+(?:width\s+(compact|regular)(?:\s*,\s*height\s+(compact|regular))?|height\s+(compact|regular))$", RegexOptions.NonBacktracking)]
    private static partial Regex OverrideRegex();
}
