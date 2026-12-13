// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

internal static partial class ArrangementParser
{
    static TemplateExposedValueSyntax? ParseTemplateExposes(ParserContext context, SourceLine line)
    {
        var match = TemplateExposesRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.UnknownLayoutDirective, $"Invalid exposed template value '{line.Content}' - expected 'exposes <name> [<Type>]'", line.Location);
            return null;
        }

        var type = match.Groups[2].Success ? PropertyLineParser.ParseTypeRef(match.Groups[2].Value, line.Location) : null;
        return new(match.Groups[1].Value, type, line.Location);
    }

    [GeneratedRegex(@"^fits\s+slot\s+([a-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex FitsSlotRegex();

    [GeneratedRegex(@"^exposes\s+([A-Za-z_]\w*)(?:\s+([\w.]+(?:\[\])?))?$", RegexOptions.NonBacktracking)]
    private static partial Regex TemplateExposesRegex();

    sealed class StructureBody(ParserContext context, StructureName structure, bool allowsFitsSlot)
    {
        readonly List<SlotSyntax> _slots = [];
        readonly List<BehaviorSyntax> _behaviors = [];
        readonly List<UsesBehaviorSyntax> _usedBehaviors = [];
        readonly Dictionary<string, SourceLocation> _directiveLocations = [];
        readonly List<TemplateExposedValueSyntax> _exposes = [];
        readonly List<TemplateSlotSyntax> _recursiveSlots = [];
        readonly TemplateMetadata _metadata = new();
        readonly List<OutletSyntax> _outlets = [];
        readonly List<RetiredForm> _retired = [];
        ArrangementSyntax? _arrangement;
        string? _fitsSlot;
        SourceLocation? _fitsSlotLocation;
        string? _category;
        string? _templateType;

        public Body Parse(SourceLine header)
        {
            while (context.TryPeekChild(header.Indent, out var child))
            {
                context.Reader.TakeSignificant();
                ReadDirective(child);
            }

            ValidateContentSlots(context, structure.Keyword, structure.Name, _slots, _metadata.Content);
            return new(_slots, _arrangement, _fitsSlot, _fitsSlotLocation, _behaviors, _usedBehaviors, _category, _templateType, _exposes, _recursiveSlots)
            {
                DirectiveLocations = _directiveLocations,
                RestrictsScopes = _metadata.Scopes is not null,
                Scopes = _metadata.Scopes ?? [],
                SliceKinds = _metadata.SliceKinds,
                DisplayName = _metadata.DisplayName,
                Description = _metadata.Description,
                Content = _metadata.Content,
                Outlets = _outlets,
                RetiredForms = _retired.Count == 0 ? [] : [.. _retired]
            };
        }

        void ReadDirective(SourceLine line)
        {
            switch (LineText.FirstWord(line.Content))
            {
                case "arrangement":
                    ReadArrangement(line);
                    break;
                case "fits":
                    ReadFitsSlot(line);
                    break;
                case "category":
                    _category = line.Content["category".Length..].Trim();
                    _directiveLocations["category"] = line.Location;
                    break;
                case "type":
                    _templateType = line.Content["type".Length..].Trim();
                    break;
                case "exposes":
                    ReadExposes(line);
                    break;
                case "slot" when line.Content.Length > "slot".Length:
                    _recursiveSlots.Add(new TemplateSlotSyntax(line.Content["slot".Length..].Trim(), line.Location));
                    break;
                case "outlet" when OutletParser.IsDeclaration(line.Content) || OutletParser.IsOverride(line.Content):
                    ReadOutlet(line);
                    break;
                case "outlet":
                    ReadRetiredOutlet(line);
                    break;
                case "scopes" or "display" or "description" or "content" when !SlotDeclarationRegex().IsMatch(line.Content):
                    // A bare word is a slot declaration, so a slot may still be named 'content' or 'display'.
                    ParseMetadata(context, line, structure.Keyword, _metadata);
                    break;
                case "navigation" when NavigationParser.IsRegionHeader(line.Content):
                    _retired.Add(NavigationParser.ReportRegion(context, line, structure.Keyword));
                    break;
                case "on":
                case "uses":
                    // A behavior here applies to every screen using this structure, which is how a template
                    // says 'always refresh on enter' once instead of on each of its screens.
                    InteractionParser.ParseAttachment(context, line, _behaviors, _usedBehaviors);
                    break;
                default:
                    AddSlot(context, line, _slots, _retired);
                    break;
            }
        }

        void ReadArrangement(SourceLine line)
        {
            var keyword = structure.Keyword;
            if (_arrangement is not null)
            {
                context.Error(DiagnosticCodes.DuplicateArrangement, $"This {keyword} already declares 'arrangement' - a {keyword} can have at most one", line.Location);
                context.SkipBlock(line.Indent);
                return;
            }

            _arrangement = ParseArrangement(context, line, structure, _slots);
        }

        void ReadExposes(SourceLine line)
        {
            if (ParseTemplateExposes(context, line) is { } exposed)
            {
                _exposes.Add(exposed);
            }
        }

        void ReadOutlet(SourceLine line)
        {
            var keyword = structure.Keyword;
            if (OutletParser.ParseDeclaration(context, line, keyword) is not { } outlet)
            {
                return;
            }

            if (_outlets.Exists(existing => existing.Name == outlet.Name))
            {
                context.Error(DiagnosticCodes.DuplicateOutlet, $"The {keyword} '{structure.Name}' already declares outlet '{outlet.Name}' - an outlet is declared once", line.Location);
                return;
            }

            _outlets.Add(outlet);
        }

        void ReadRetiredOutlet(SourceLine line)
        {
            var renamed = new TemplateSlotSyntax(line.Content["outlet".Length..].Trim(), line.Location);
            context.Error(DiagnosticCodes.RemovedTemplateOutlet, SlotsAndOutletsMigration.Renamed($"'outlet {renamed.Name}' in a {structure.Keyword}", $"slot {renamed.Name}"), line.Location);
            context.Retire(new RetiredOutlet(RetiredOutletPlace.Template, renamed.Name, renamed, line.Location));
            _recursiveSlots.Add(renamed);
        }

        void ReadFitsSlot(SourceLine line)
        {
            var keyword = structure.Keyword;
            if (!allowsFitsSlot)
            {
                context.Error(
                    DiagnosticCodes.FitsSlotNotAllowed,
                    $"A {keyword} cannot declare 'fits slot' - it occupies no slot of the structure it opens over",
                    line.Location);
                return;
            }

            var match = FitsSlotRegex().Match(line.Content);
            if (!match.Success)
            {
                context.Error(DiagnosticCodes.InvalidFitsSlotDeclaration, $"Invalid 'fits slot' declaration '{line.Content}' - expected 'fits slot <name>'", line.Location);
                return;
            }

            if (_fitsSlot is not null)
            {
                context.Error(DiagnosticCodes.DuplicateFitsSlot, $"This {keyword} already declares 'fits slot' - a {keyword} fills at most one slot of its parent", line.Location);
                return;
            }

            _fitsSlot = match.Groups[1].Value;
            _fitsSlotLocation = line.Location;
        }
    }
}
