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
    static ArrangementSyntax ParseFreeform(ParserContext context, SourceLine header, StructureName structure, List<SlotSyntax> slots)
    {
        var variants = new List<VariantSyntax>();
        var seenVariants = new HashSet<(string Width, string Height)>();

        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            if (LineText.FirstWord(line.Content) != "variant")
            {
                context.Error(
                    DiagnosticCodes.ArrangementDirectiveMismatch,
                    $"Unexpected '{line.Content}' - the {structure.Keyword} '{structure.Name}' arranges by 'freeform', whose body is made of 'variant' blocks",
                    line.Location);
                context.SkipBlock(line.Indent);
                continue;
            }

            var variant = ParseVariant(context, line, slots);
            if (!seenVariants.Add((variant.Width, variant.Height)))
            {
                context.Error(DiagnosticCodes.DuplicateVariant, $"This arrangement already declares a 'variant' for width {variant.Width}, height {variant.Height}", line.Location);
                continue;
            }

            variants.Add(variant);
        }

        return new(ArrangementMode.Freeform, header.Location, Variants: variants);
    }

    static VariantSyntax ParseVariant(ParserContext context, SourceLine header, List<SlotSyntax> slots)
    {
        var match = VariantRegex().Match(header.Content);
        if (!match.Success)
        {
            context.Error(
                DiagnosticCodes.InvalidVariantDeclaration,
                $"Invalid variant declaration '{header.Content}' - expected 'variant width <compact|regular>, height <compact|regular>'",
                header.Location);
            context.SkipBlock(header.Indent);
            return new(string.Empty, string.Empty, [], header.Location);
        }

        var width = match.Groups[1].Value;
        var height = match.Groups[2].Value;
        var places = new List<PlaceSyntax>();
        var seenSlots = new HashSet<string>();

        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            var place = ParsePlace(context, line);
            if (place is null)
            {
                continue;
            }

            if (!seenSlots.Add(place.SlotName))
            {
                context.Error(DiagnosticCodes.DuplicatePlaceInVariant, $"Slot '{place.SlotName}' is already placed in this variant", line.Location);
                continue;
            }

            places.Add(place);
            AddSlot(slots, new(place.SlotName, place.Location));
        }

        return new(width, height, places, header.Location);
    }

    static PlaceSyntax? ParsePlace(ParserContext context, SourceLine line)
    {
        var match = PlaceRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(
                DiagnosticCodes.InvalidPlaceDeclaration,
                $"Invalid place declaration '{line.Content}' - expected 'place <Slot> hidden' or 'place <Slot> at <x>,<y> size <w>,<h>'",
                line.Location);
            return null;
        }

        var slotName = match.Groups[1].Value;
        if (match.Groups[2].Success)
        {
            return new(slotName, line.Location, Hidden: true);
        }

        return new(
            slotName,
            line.Location,
            false,
            int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture),
            int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture),
            match.Groups[5].Value,
            match.Groups[6].Value);
    }

    [GeneratedRegex(@"^variant\s+width\s+(compact|regular)\s*,\s*height\s+(compact|regular)$", RegexOptions.NonBacktracking)]
    private static partial Regex VariantRegex();

    [GeneratedRegex(@"^place\s+([a-z_]\w*)\s+(?:(hidden)|at\s+(\d+)\s*,\s*(\d+)\s+size\s+(fill|\d+)\s*,\s*(fill|\d+))$", RegexOptions.NonBacktracking)]
    private static partial Regex PlaceRegex();
}
