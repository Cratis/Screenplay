// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses <c>screen</c> declarations - intent level directives, the template whose slots they fill, and inline code.
/// </summary>
internal static partial class ScreenParser
{
    static readonly string[] _directives = ["data", "action", "template", "section", "title", "table", "summary", "component", "toolbar", "navigate", "show", "on", "uses"];
    static readonly string[] _bodyDirectives = ["description", "sketch", "mockup", "image", "available", "fits", "contribute", "outlet", "file", .. _directives];

    static readonly Dictionary<string, Action<ParserContext, SourceLine, ComponentBody>> _componentChildren = new(StringComparer.Ordinal)
    {
        ["context"] = (context, child, body) => body.Context = UiBindingParser.Parse(context, child.Content["context".Length..].Trim(), child.Location),
        ["id"] = (context, child, body) => body.StableId = ParseStableId(context, child),
        ["property"] = (context, child, body) =>
        {
            if (ParseComponentProperty(context, child) is { } property) body.Properties.Add(property);
        },
        ["icon"] = (_, child, body) => body.Icon = child.Content["icon".Length..].Trim(),
        ["presentation"] = (context, child, body) =>
        {
            if (ParsePresentation(context, child) is { } value) body.Presentation.Add(value);
        },
        ["exposes"] = (context, child, body) =>
        {
            if (ParseComponentExposes(context, child) is { } exposed) body.Exposes.Add(exposed);
        },
        ["slot"] = (context, child, body) => body.Slots.Add(ParseComponentSlot(context, child, "slot")),
        ["outlet"] = ParseComponentOutlet,
        ["on"] = ParseComponentAttachment,
        ["uses"] = ParseComponentAttachment
    };

    /// <summary>
    /// Parses a screen from its already consumed header line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="header">The consumed <see cref="SourceLine"/> holding the <c>screen</c> header.</param>
    /// <returns>The parsed <see cref="ScreenSyntax"/>.</returns>
    public static ScreenSyntax Parse(ParserContext context, SourceLine header)
    {
        var name = HeaderRegex().Match(header.Content);
        if (!name.Success)
        {
            context.Error(DiagnosticCodes.InvalidScreenDeclaration, $"Invalid screen declaration '{header.Content}' - expected 'screen <Name>'", header.Location);
        }

        FileReferenceSyntax? file = null;
        string? description = null;
        var directiveLocations = new Dictionary<string, SourceLocation>();
        var directives = new List<ScreenDirectiveSyntax>();
        var contributions = new List<ScreenContributionSyntax>();
        var outlets = new List<OutletSyntax>();
        List<ScreenFit>? fits = null;
        var visuals = new List<ScreenVisualSyntax>();
        var available = new List<AvailableSyntax>();

        while (context.TryPeekChild(header.Indent, out var line))
        {
            context.Reader.TakeSignificant();
            if (DescriptionParser.TryParse(context, line, ref description, $"Screen '{name.Groups[1].Value}'", directiveLocations)) continue;
            if (ScreenVisualParser.TryParse(context, line, visuals)) continue;
            if (LineText.FirstWord(line.Content) == "available" && AvailabilityParser.IsGate(line.Content))
            {
                AvailabilityParser.AddGate(context, line, available);
            }
            else if (LineText.FirstWord(line.Content) == "fits")
            {
                fits = ScreenFitsParser.Parse(context, line, name.Groups[1].Value, fits, directiveLocations);
            }
            else if (LineText.FirstWord(line.Content) == "contribute")
            {
                if (ParseContribution(context, line) is { } contribution) contributions.Add(contribution);
            }
            else if (LineText.FirstWord(line.Content) == "outlet")
            {
                OutletParser.AddOverride(context, line, "screen", outlets);
            }
            else if (FileReferenceParser.IsDirective(line))
            {
                file = FileReferenceParser.ParseReplacing(context, line, file, directiveLocations);
            }
            else if (ParseDirective(context, line, screenBody: true) is { } directive)
            {
                directives.Add(directive);
            }
        }

        return new(name.Groups[1].Value, file, directives, header.Location) { Description = description, DirectiveLocations = directiveLocations, Contributions = contributions, Outlets = outlets, Visuals = visuals, Fits = fits ?? [], Available = available };
    }

    /// <summary>
    /// Parses the screen directives nested under a line - the content of a template slot or a contribution.
    /// </summary>
    /// <returns>The parsed <see cref="ScreenDirectiveSyntax">directives</see>.</returns>
    /// <summary>
    /// Gets whether a module-level line declares a screen template (<c>screen template &lt;Name&gt;</c>) rather than a screen.
    /// </summary>
    /// <param name="content">The trimmed line content.</param>
    /// <returns><c>true</c> when the line starts <c>screen template</c>.</returns>
    internal static bool IsTemplateHeader(string content) => TemplateHeaderRegex().IsMatch(content);

    internal static IReadOnlyList<ScreenDirectiveSyntax> ParseDirectiveBlock(ParserContext context, SourceLine line, bool screenBody = false)
    {
        var directives = new List<ScreenDirectiveSyntax>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (ParseDirective(context, child, screenBody) is { } directive) directives.Add(directive);
        }

        return directives;
    }

    /// <summary>
    /// Parses a <c>navigate to &lt;Screen&gt; [by &lt;param&gt;]</c> line and its <c>route</c>, <c>slot</c> and <c>parameter</c> children.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="text">The navigation text.</param>
    /// <param name="line">The consumed line the navigation is on.</param>
    /// <returns>The parsed <see cref="ScreenNavigateSyntax"/>, or <c>null</c> when it is malformed.</returns>
    internal static ScreenNavigateSyntax? ParseNavigate(ParserContext context, string text, SourceLine line)
    {
        var match = NavigateRegex().Match(text);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidNavigation, $"Invalid navigation '{text}' - expected 'navigate to <Screen> [by <param>]'", line.Location);
            return null;
        }

        var parameters = new List<ScreenNavigationParameterSyntax>();
        string? route = null;
        string? slot = null;
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            var parameter = ParameterRegex().Match(child.Content);
            if (parameter.Success)
            {
                parameters.Add(new(parameter.Groups[1].Value, UiBindingParser.ParseFromClause(context, parameter.Groups[2].Value, child), child.Location));
                continue;
            }

            var routeMatch = RouteRegex().Match(child.Content);
            if (routeMatch.Success)
            {
                route = OperandText(routeMatch, 1);
                continue;
            }

            var slotMatch = NavigationSlotRegex().Match(child.Content);
            if (slotMatch.Success)
            {
                slot = slotMatch.Groups[1].Value;
                continue;
            }

            var outletMatch = OutletRegex().Match(child.Content);
            if (outletMatch.Success)
            {
                context.Error(DiagnosticCodes.RemovedNavigationOutlet, SlotsAndOutletsMigration.Renamed($"'outlet {outletMatch.Groups[1].Value}' in a navigation", $"slot {outletMatch.Groups[1].Value}"), child.Location);
                slot = outletMatch.Groups[1].Value;
                context.Retire(new RetiredOutlet(RetiredOutletPlace.Navigation, slot, new TemplateSlotSyntax(slot, child.Location), child.Location));
                continue;
            }

            context.Error(DiagnosticCodes.InvalidNavigation, $"Unexpected '{child.Content}' in navigation - expected 'route \"...\"', 'slot <name>' or 'parameter <name> from <binding>'", child.Location);
        }

        return new(match.Groups[1].Value, match.Groups[2].Success ? match.Groups[2].Value : null, line.Location) { Route = route, Slot = slot, Parameters = parameters };
    }

    internal static ScreenToolbarSyntax ParseToolbar(ParserContext context, SourceLine line)
    {
        var name = line.Content["toolbar".Length..].Trim();
        var items = new List<ToolbarItemSyntax>();
        var buttons = new List<ToolbarButtonSyntax>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (LineText.FirstWord(child.Content) == "button")
            {
                if (ToolbarButtonParser.Parse(context, child) is { } button) buttons.Add(button);
                continue;
            }

            if (ParseToolbarItem(context, child) is { } item) items.Add(item);
        }

        return new(name, items, line.Location) { Buttons = buttons };
    }

    /// <summary>
    /// Reports a Screenplay 5 feature or module toolbar, which Screenplay 6 writes as an extending outlet, and reads its
    /// block so a migration can rewrite it.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to report to.</param>
    /// <param name="line">The consumed <c>toolbar</c> line.</param>
    /// <param name="owner">What declares it - <c>feature</c> or <c>module</c>.</param>
    /// <returns>The <see cref="RetiredToolbar"/> read.</returns>
    internal static RetiredToolbar ReportFeatureToolbar(ParserContext context, SourceLine line, string owner)
    {
        var name = line.Content["toolbar".Length..].Trim();
        var outlet = name.Length == 0 ? "<name>" : name;
        context.Error(DiagnosticCodes.RemovedFeatureToolbar, SlotsAndOutletsMigration.Replaced($"'{line.Content}' in a {owner}", $"outlet {outlet} extends"), line.Location);

        // The block is read on a throwaway context: the form is already an error, and what it holds is the
        // migration's to judge - one error per retired form, not one per line beneath it.
        return new(ParseToolbar(context.Quiet(), line), line.Location);
    }

    static ScreenContributionSyntax? ParseContribution(ParserContext context, SourceLine line)
    {
        var match = ContributionRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.UnknownScreenDirective, $"Invalid screen contribution '{line.Content}' - expected 'contribute to <Point> [order <n>]'", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var order = match.Groups[2].Success ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : (int?)null;
        return new(match.Groups[1].Value, order, ParseDirectiveBlock(context, line), line.Location);
    }

    static ScreenDirectiveSyntax? ParseDirective(ParserContext context, SourceLine line, bool screenBody = false)
    {
        ValidateNonActionSubjectClause(context, line);

        switch (LineText.FirstWord(line.Content))
        {
            case "data":
                return ParseData(context, line);
            case "action":
                return ParseAction(context, line);
            case "template":
                return ParseTemplateReference(context, line, screenBody);
            case "section":
                return ParseSection(context, line, screenBody);
            case "title":
                return ParseTitle(context, line, screenBody);
            case "table":
                return ParseTable(context, line);
            case "summary":
                return ParseSummary(context, line);
            case "component":
                return ParseComponent(context, line);
            case "toolbar":
                return ParseToolbar(context, line);
            case "navigate":
                return ParseNavigate(context, line.Content, line);
            case "show":
                return ParseShow(context, line);
            case "on":
                return InteractionParser.ParseInlineBehavior(context, line) is { } behavior
                    ? new ScreenBehaviorSyntax(behavior, line.Location)
                    : null;
            case "uses":
                return InteractionParser.ParseUses(context, line) is { } uses
                    ? new ScreenUsesBehaviorSyntax(uses, line.Location)
                    : null;
            default:
                if (CodeBlockParser.IsCodeLine(context, line))
                {
                    var code = CodeBlockParser.Parse(context, line);
                    return code is null ? null : new ScreenCodeSyntax(code, line.Location);
                }

                var expected = screenBody ? _bodyDirectives : _directives;
                context.Error(DiagnosticCodes.UnknownScreenDirective, $"Unexpected '{line.Content}' in screen body - expected {string.Join(", ", expected)}{NameSuggestions.Suffix(LineText.FirstWord(line.Content), expected)}", line.Location);
                context.SkipBlock(line.Indent);
                return null;
        }
    }

    static ScreenDirectiveSyntax? ParseData(ParserContext context, SourceLine line)
    {
        var need = NeedRegex().Match(line.Content);
        if (need.Success)
        {
            return new ScreenNeedSyntax(PropertyLineParser.ParseTypeRef(need.Groups[1].Value, line.Location), need.Groups[2].Success ? need.Groups[2].Value : null, line.Location);
        }

        var match = DataRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidDataDirective, $"Invalid data directive '{line.Content}' - expected 'data <ReadModel> via query <Query> [by <param>]' or, for data a slice provides, 'data <Shape>[] [as <alias>]'", line.Location);
            return null;
        }

        var type = PropertyLineParser.ParseTypeRef(match.Groups[1].Value, line.Location);
        var available = new List<AvailableSyntax>();
        var filters = new List<ScreenDataFilterSyntax>();
        while (context.TryPeekChild(line.Indent, out var child))
        {
            var keyword = LineText.FirstWord(child.Content);
            if (keyword == "available" && AvailabilityParser.IsGate(child.Content))
            {
                context.Reader.TakeSignificant();
                AvailabilityParser.AddGate(context, child, available);
            }
            else if (keyword == "filter")
            {
                context.Reader.TakeSignificant();
                var filter = DataFilterRegex().Match(child.Content);
                if (filter.Success)
                {
                    var value = filter.Groups[2];
                    var location = child.LocationAt(value.Index);
                    var text = value.Value;
                    var expression = IsSingleDataFilterValue(text) ? ExpressionParser.ParseLiteral(context, text, location) : null;
                    filters.Add(new(filter.Groups[1].Value, expression ?? new RawExpressionSyntax(text, location), child.Location));
                }
                else
                {
                    context.Error(DiagnosticCodes.InvalidDataDirective, $"Invalid data filter '{child.Content}' - expected 'filter <argument> = <value>'", child.Location);
                }
            }
            else
            {
                break;
            }
        }

        return new ScreenDataSyntax(type, match.Groups[2].Value, match.Groups[3].Success ? match.Groups[3].Value : null, line.Location) { Available = available, Filters = filters };
    }

    static ScreenDirectiveSyntax? ParseAction(ParserContext context, SourceLine line)
    {
        var subject = ParseSubjectClause(new(context, line, SubjectClauseKind.Action, IsActionHeader), out var header, out var inlineLabel);
        var guarded = GuardedActionRegex().Match(header);
        if (guarded.Success)
        {
            return ParseGuardedAction(context, line, OperandText(guarded, 1), subject);
        }

        return ParsePlainAction(context, line, (header, inlineLabel, subject));
    }

    static ScreenTemplateReferenceSyntax ParseTemplateReference(ParserContext context, SourceLine line, bool screenBody)
    {
        var (blueprint, name, version) = ParseTemplateName(context, line);
        var slots = new List<ScreenSlotSyntax>();

        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (!SlotRegex().IsMatch(child.Content))
            {
                context.Error(DiagnosticCodes.InvalidScreenLayoutSlot, $"Expected a slot name in template '{name}', got '{child.Content}'", child.Location);
                context.SkipBlock(child.Indent);
                continue;
            }

            slots.Add(new(child.Content, ParseDirectiveBlock(context, child, screenBody), child.Location));
        }

        return new(name, slots, line.Location) { Blueprint = blueprint, Version = version };
    }

    static (string? Blueprint, string Name, string? Version) ParseTemplateName(ParserContext context, SourceLine line)
    {
        var name = line.Content["template".Length..].Trim();

        if (!TemplateReferenceText.StartsBlueprint(name))
        {
            return (null, name, null);
        }

        if (!TemplateReferenceText.TryParseBlueprint(name, out var reference))
        {
            context.Error(
                DiagnosticCodes.UnknownLayoutDirective,
                $"Invalid template reference '{line.Content}' - expected 'template <Name>' or 'template blueprint <Blueprint> <Name> [version \"<range>\"]'",
                line.Location);
            return (null, name, null);
        }

        if (reference.Version is { } version && !TemplateVersionRange.IsValid(version))
        {
            context.Error(
                DiagnosticCodes.InvalidTemplateVersionRange,
                $"The template version range '{version}' is not one Scene understands - use '*', an exact version or a ^, ~, >=, >, <= or < range such as \"^1.2\"",
                line.Location);
        }

        return reference;
    }

    static ScreenSectionSyntax ParseSection(ParserContext context, SourceLine line, bool screenBody)
    {
        var name = line.Content["section".Length..].Trim();
        var directives = new List<ScreenDirectiveSyntax>();

        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (ParseDirective(context, child, screenBody) is { } directive)
            {
                directives.Add(directive);
            }
        }

        return new ScreenSectionSyntax(name, directives, line.Location);
    }

    static ScreenTitleSyntax ParseTitle(ParserContext context, SourceLine line, bool screenBody)
    {
        var match = TitleRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidTitleDirective, $"Invalid title directive '{line.Content}' - expected 'title \"...\"'", line.Location);
            return new(string.Empty, line.Location);
        }

        var title = new ScreenTitleSyntax(OperandText(match, 1), line.Location);
        if (!match.Groups[3].Success) return title;
        var clause = match.Groups[3].Value;
        if (!screenBody)
        {
            context.Error(DiagnosticCodes.TitleBindingSourceNotScreenData, "A title binding must name a data source declared on its enclosing screen", line.Location);
            return title;
        }

        if (OtherTitleSourceRegex().IsMatch(clause))
        {
            context.Error(DiagnosticCodes.TitleBindingNeedsSingleItem, "A title binding must read one item with 'from data <ReadModel>.<property>'", line.Location);
            return title;
        }

        if (!TitleDataPathRegex().IsMatch(clause))
        {
            context.Error(DiagnosticCodes.InvalidTitleDirective, $"Invalid title directive '{line.Content}' - expected 'title \"...\"'", line.Location);
            return title;
        }

        return title with { Binding = UiBindingParser.ParseFromClause(context, clause, line.Location) };
    }

    static ScreenTableSyntax ParseTable(ParserContext context, SourceLine line)
    {
        var target = line.Content["table".Length..].Trim();
        var columns = new List<ScreenColumnSyntax>();
        var behaviors = new List<BehaviorSyntax>();
        var usedBehaviors = new List<UsesBehaviorSyntax>();
        ScreenNavigateSyntax? rowClick = null;
        ScreenTableSearchSyntax? search = null;

        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (LineText.FirstWord(child.Content) == "search")
            {
                var binding = TableSearchRegex().Match(child.Content);
                if (search is not null)
                {
                    context.Error(DiagnosticCodes.DuplicateTableSearch, "A table declares at most one 'search' binding", child.Location);
                }
                else if (!binding.Success)
                {
                    context.Error(DiagnosticCodes.UnknownTableDirective, "Expected 'search sets <Query>.<filter> [label \"<text>\" or $strings.<key>]'", child.Location);
                }
                else
                {
                    var labelled = binding.Groups[3].Success || binding.Groups[4].Success;
                    search = new(binding.Groups[1].Value, binding.Groups[2].Value, labelled ? OperandText(binding, 3) : null, child.Location);
                }
                continue;
            }

            var column = ColumnRegex().Match(child.Content);
            if (column.Success)
            {
                columns.Add(new(column.Groups[1].Value, column.Groups[2].Success || column.Groups[3].Success ? OperandText(column, 2) : null, child.Location));
                continue;
            }

            var click = RowClickRegex().Match(child.Content);
            if (click.Success)
            {
                rowClick = ParseNavigate(context, click.Groups[1].Value, child);
                continue;
            }

            // A table is the element interaction is most often attached to - a row opening a dialog, a
            // selection driving a detail pane. 'on row-click' above stays what it was; anything else starting
            // with 'on', plus 'uses', is a behavior attached to the table.
            if (InteractionParser.IsInteractionDirective(child))
            {
                InteractionParser.ParseAttachment(context, child, behaviors, usedBehaviors);
                continue;
            }

            context.Error(DiagnosticCodes.UnknownTableDirective, $"Unexpected '{child.Content}' in table - expected 'search sets ...', 'column ...', 'on row-click navigate to ...', 'on <trigger>' or 'uses <Behavior>'", child.Location);
        }

        return new(target, columns, rowClick, line.Location) { Search = search, Behaviors = behaviors, UsedBehaviors = usedBehaviors };
    }

    static ScreenSummarySyntax ParseSummary(ParserContext context, SourceLine line)
    {
        var target = line.Content["summary".Length..].Trim();
        var fields = new List<ScreenFieldSyntax>();

        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            var field = FieldRegex().Match(child.Content);
            if (!field.Success)
            {
                context.Error(DiagnosticCodes.UnknownSummaryDirective, $"Unexpected '{child.Content}' in summary - expected 'field <property> label \"...\"'", child.Location);
                continue;
            }

            fields.Add(new(field.Groups[1].Value, OperandText(field, 2), child.Location));
        }

        return new(target, fields, line.Location);
    }

    static ScreenComponentSyntax? ParseComponent(ParserContext context, SourceLine line)
    {
        var match = ComponentRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.UnknownScreenDirective, $"Invalid component directive '{line.Content}' - expected 'component <Package.Component> <name>'", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var body = new ComponentBody(match.Groups[1].Value.Count(character => character == '.') == 1);

        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (_componentChildren.TryGetValue(LineText.FirstWord(child.Content), out var parseChild))
            {
                parseChild(context, child, body);
                continue;
            }

            context.Error(DiagnosticCodes.UnknownScreenDirective, $"Unexpected '{child.Content}' in component - expected context, id, property, icon, presentation, exposes, slot, on or uses", child.Location);
            context.SkipBlock(child.Indent);
        }

        return new(match.Groups[1].Value, match.Groups[2].Value, line.Location)
        {
            StableId = body.StableId,
            Context = body.Context,
            Properties = body.Properties,
            Exposes = body.Exposes,
            Presentation = body.Presentation,
            Icon = string.IsNullOrWhiteSpace(body.Icon) ? null : body.Icon,
            Slots = body.Slots,
            Behaviors = body.Behaviors,
            UsedBehaviors = body.UsedBehaviors
        };
    }

    static void ParseComponentOutlet(ParserContext context, SourceLine child, ComponentBody body)
    {
        var renamed = child.Content["outlet".Length..].Trim();
        context.Error(DiagnosticCodes.RemovedComponentOutlet, SlotsAndOutletsMigration.Renamed($"'outlet {renamed}' in a component", $"slot {renamed}"), child.Location);
        var componentSlot = ParseComponentSlot(context, child, "outlet");
        context.Retire(new RetiredOutlet(RetiredOutletPlace.Component, componentSlot.Name, componentSlot, child.Location));
        body.Slots.Add(componentSlot);
    }

    static void ParseComponentAttachment(ParserContext context, SourceLine child, ComponentBody body)
    {
        // <System>.<Component> comes from an extension, whose contract names the signals an 'on' line may handle.
        context.AcceptsSignalTriggers = body.AcceptsSignals;
        InteractionParser.ParseAttachment(context, child, body.Behaviors, body.UsedBehaviors);
        context.AcceptsSignalTriggers = false;
    }

    static ComponentPropertySyntax? ParseComponentProperty(ParserContext context, SourceLine line)
    {
        var bound = ComponentPropertyBindingRegex().Match(line.Content);
        if (bound.Success) return new(bound.Groups[1].Value, UiBindingParser.ParseFromClause(context, bound.Groups[2].Value, line), null, line.Location);

        var literal = ComponentPropertyLiteralRegex().Match(line.Content);
        if (literal.Success) return new(literal.Groups[1].Value, null, ExpressionParser.ParseMappingSource(context, literal.Groups[2].Value, line.Location), line.Location);

        var structured = ComponentPropertyBlockRegex().Match(line.Content);
        if (structured.Success) return new(structured.Groups[1].Value, null, StructuredBlockParser.ParseValue(context, line, structured.Groups[2].Success ? structured.Groups[2].Value : null), line.Location);

        context.Error(DiagnosticCodes.UnknownScreenDirective, $"Invalid component property '{line.Content}' - expected 'property <path> from <binding>', 'property <path> = <literal>', or 'property <path>' with the object or list as an indented block", line.Location);
        return null;
    }

    static string? ParseStableId(ParserContext context, SourceLine line)
    {
        var match = StableIdRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.UnknownScreenDirective, $"Invalid component id '{line.Content}' - expected 'id \"stable-id\"'", line.Location);
            return null;
        }

        return OperandText(match, 1);
    }

    static ComponentExposedValueSyntax? ParseComponentExposes(ParserContext context, SourceLine line)
    {
        var match = ExposesRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.UnknownScreenDirective, $"Invalid exposed value '{line.Content}' - expected 'exposes <name> from <binding>'", line.Location);
            return null;
        }

        return new(match.Groups[1].Value, UiBindingParser.ParseFromClause(context, match.Groups[2].Value, line), line.Location);
    }

    static ComponentSlotSyntax ParseComponentSlot(ParserContext context, SourceLine line, string keyword)
    {
        var name = line.Content[keyword.Length..].Trim();
        return new(name, ParseDirectiveBlock(context, line), line.Location);
    }

    static ToolbarItemSyntax? ParseToolbarItem(ParserContext context, SourceLine line)
    {
        var subjectKind = ToolbarActionHeaderRegex().IsMatch(line.Content) ? SubjectClauseKind.Action : SubjectClauseKind.Selection;
        var subject = ParseSubjectClause(new(context, line, subjectKind, ToolbarItemRegex().IsMatch), out var header, out var inlineLabel);
        var match = ToolbarItemRegex().Match(header);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.UnknownScreenDirective, $"Invalid toolbar item '{line.Content}' - expected 'item <name> action <Command>', 'item <name> navigate to <Screen>', 'item <name> dialog <DialogTemplate>', 'item <name> dialog screen <Screen>' or 'button <id> title \"<text>\" slice <Slice>'", line.Location);
            context.SkipBlock(line.Indent);
            return null;
        }

        var parameters = new List<ScreenNavigationParameterSyntax>();
        var presentation = new List<PresentationValueSyntax>();
        var choices = new List<PropertyChoiceSyntax>();
        var item = new ToolbarItemSyntax(match.Groups[1].Value, ToolbarItemKindOf(match.Groups[2].Value), match.Groups[3].Value, line.Location)
        {
            Subject = subject,
            Label = inlineLabel,
            Parameters = parameters,
            Presentation = presentation,
            Choices = choices
        };

        while (context.TryPeekChild(line.Indent, out var child))
        {
            context.Reader.TakeSignificant();
            if (ReadToolbarItemValue(context, child, item) is { } updated)
            {
                item = updated;
                continue;
            }

            if (PropertyChoiceParser.Read(context, child, choices, (DiagnosticCodes.UnknownScreenDirective, item.Kind == ToolbarItemKind.Action))) continue;
            ReadToolbarItemEntry(context, child, parameters, presentation);
        }

        return item;
    }

    static ToolbarItemKind ToolbarItemKindOf(string keyword) => string.Join(' ', keyword.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) switch
    {
        "action" => ToolbarItemKind.Action,
        "navigate" => ToolbarItemKind.Navigate,
        "dialog screen" => ToolbarItemKind.ScreenDialog,
        _ => ToolbarItemKind.Dialog
    };

    static ToolbarItemSyntax? ReadToolbarItemValue(ParserContext context, SourceLine child, ToolbarItemSyntax item)
    {
        if (LabelRegex().Match(child.Content) is { Success: true } label)
        {
            return item with { Label = OperandText(label, 1) };
        }

        if (ConfirmRegex().Match(child.Content) is { Success: true } confirm)
        {
            return item with { Confirm = OperandText(confirm, 1) };
        }

        if (item.EnabledWhen is null && ToolbarButtonParser.IsEnabledWhen(child.Content, out var enabled))
        {
            return item with { EnabledWhen = ToolbarButtonParser.ParseEnabledWhen(context, child, enabled) };
        }

        return LineText.FirstWord(child.Content) == "icon" ? item with { Icon = child.Content["icon".Length..].Trim() } : null;
    }

    static void ReadToolbarItemEntry(ParserContext context, SourceLine child, List<ScreenNavigationParameterSyntax> parameters, List<PresentationValueSyntax> presentation)
    {
        var parameter = ParameterRegex().Match(child.Content);
        if (parameter.Success)
        {
            parameters.Add(new(parameter.Groups[1].Value, UiBindingParser.ParseFromClause(context, parameter.Groups[2].Value, child), child.Location));
            return;
        }

        if (ParsePresentation(context, child) is { } value)
        {
            presentation.Add(value);
            return;
        }

        context.Error(DiagnosticCodes.UnknownScreenDirective, $"Unexpected '{child.Content}' in toolbar item - expected label, icon, confirm, enabled when, parameter or presentation", child.Location);
    }

    static PresentationValueSyntax? ParsePresentation(ParserContext context, SourceLine line)
    {
        var match = PresentationRegex().Match(line.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.UnknownScreenDirective, $"Invalid presentation value '{line.Content}' - expected 'presentation <key> \"value\"'", line.Location);
            return null;
        }

        return new(match.Groups[1].Value, OperandText(match, 2), line.Location);
    }

    static string OperandText(Match match, int quotedGroup) =>
        match.Groups[quotedGroup].Success ? StringLiteral.Unescape(match.Groups[quotedGroup].Value) : match.Groups[quotedGroup + 1].Value;

    [GeneratedRegex(@"^screen\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^screen\s+template(\s|$)", RegexOptions.NonBacktracking)]
    private static partial Regex TemplateHeaderRegex();

    [GeneratedRegex(@"^data\s+([A-Za-z_]\w*(?:\[\])?)(?:\s+as\s+([A-Za-z_]\w*))?$", RegexOptions.NonBacktracking)]
    private static partial Regex NeedRegex();

    [GeneratedRegex(@"^data\s+([\w.]+(?:\[\])?)\s+via\s+query\s+(\w+(?:\.\w+)*)(?:\s+by\s+(\w+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex DataRegex();

    [GeneratedRegex(@"^filter\s+([a-z_]\w*)\s*=\s*(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex DataFilterRegex();

    static bool IsSingleDataFilterValue(string text) => text[0] is not ('"' or '\'') || DataFilterStringRegex().IsMatch(text);

    [GeneratedRegex("^(?:\"(?:[^\"\\\\]|\\\\.)*\"|'(?:[^'\\\\]|\\\\.)*')$", RegexOptions.NonBacktracking)]
    private static partial Regex DataFilterStringRegex();

    [GeneratedRegex(@"^action\s+([A-Za-z_]\w*(?:\.\w+)*)$", RegexOptions.NonBacktracking)]
    private static partial Regex ActionRegex();

    [GeneratedRegex("^label\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\$strings\\.\\w+(?:\\.\\w+)*))$", RegexOptions.NonBacktracking)]
    private static partial Regex LabelRegex();

    [GeneratedRegex("^confirm\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\$strings\\.\\w+(?:\\.\\w+)*))$", RegexOptions.NonBacktracking)]
    private static partial Regex ConfirmRegex();

    [GeneratedRegex(@"^navigate\s+to\s+(\w+(?:\.\w+)*)(?:\s+by\s+(\w+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex NavigateRegex();

    [GeneratedRegex("^route\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\S+))$", RegexOptions.NonBacktracking)]
    private static partial Regex RouteRegex();

    [GeneratedRegex(@"^parameter\s+([A-Za-z_]\w*)\s+from\s+(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex ParameterRegex();

    [GeneratedRegex(@"^outlet\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex OutletRegex();

    [GeneratedRegex(@"^slot\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex NavigationSlotRegex();

    [GeneratedRegex(@"^contribute\s+to\s+([A-Za-z_]\w*)(?:\s+order\s+(-?\d+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex ContributionRegex();

    [GeneratedRegex(@"^component\s+([A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex ComponentRegex();

    [GeneratedRegex(@"^property\s+([\w.]+)\s+from\s+(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex ComponentPropertyBindingRegex();

    [GeneratedRegex("^property\\s+([\\w.]+)\\s*=\\s*(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex ComponentPropertyLiteralRegex();

    [GeneratedRegex(@"^property\s+([\w.]+)(?:\s+(none|empty))?$", RegexOptions.NonBacktracking)]
    private static partial Regex ComponentPropertyBlockRegex();

    [GeneratedRegex("^id\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\S+))$", RegexOptions.NonBacktracking)]
    private static partial Regex StableIdRegex();

    [GeneratedRegex(@"^exposes\s+([A-Za-z_]\w*)\s+from\s+(.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex ExposesRegex();

    [GeneratedRegex("^presentation\\s+([A-Za-z_]\\w*)\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\S+))$", RegexOptions.NonBacktracking)]
    private static partial Regex PresentationRegex();

    [GeneratedRegex(@"^item\s+([A-Za-z_]\w*)\s+(action|navigate|dialog\s+screen|dialog)(?:\s+to)?\s+([A-Za-z_]\w*(?:\.\w+)*)$", RegexOptions.NonBacktracking)]
    private static partial Regex ToolbarItemRegex();

    [GeneratedRegex(@"^[a-z_]\w*$", RegexOptions.NonBacktracking)]
    private static partial Regex SlotRegex();

    [GeneratedRegex("^title\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\$strings\\.\\w+(?:\\.\\w+)*))(?:\\s+from\\s+(.+))?$", RegexOptions.NonBacktracking)]
    private static partial Regex TitleRegex();

    [GeneratedRegex("^data +[A-Za-z_][\\w]*(?:\\.[A-Za-z_][\\w]*)+$", RegexOptions.NonBacktracking)]
    private static partial Regex TitleDataPathRegex();

    [GeneratedRegex("^(?:query|component|literal) +\\S", RegexOptions.NonBacktracking)]
    private static partial Regex OtherTitleSourceRegex();

    [GeneratedRegex("^column\\s+([\\w.]+)(?:\\s+label\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\$strings\\.\\w+(?:\\.\\w+)*)))?$", RegexOptions.NonBacktracking)]
    private static partial Regex ColumnRegex();

    [GeneratedRegex("^search\\s+sets\\s+([A-Za-z_]\\w*(?:\\.\\w+)*)\\.([a-z_]\\w*)(?:\\s+label\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\$strings\\.\\w+(?:\\.\\w+)*)))?$", RegexOptions.NonBacktracking)]
    private static partial Regex TableSearchRegex();

    [GeneratedRegex(@"^on\s+row-click\s+(navigate\s+to\s+.+)$", RegexOptions.NonBacktracking)]
    private static partial Regex RowClickRegex();

    [GeneratedRegex("^field\\s+([\\w.]+)\\s+label\\s+(?:\"(" + StringLiteral.BodyPattern + ")\"|(\\$strings\\.\\w+(?:\\.\\w+)*))$", RegexOptions.NonBacktracking)]
    private static partial Regex FieldRegex();

    /// <summary>
    /// Collects what the children of one <c>component</c> directive declare.
    /// </summary>
    /// <param name="acceptsSignals">Whether the component comes from an extension, whose <c>on</c> lines may handle signals.</param>
    sealed class ComponentBody(bool acceptsSignals)
    {
        public bool AcceptsSignals { get; } = acceptsSignals;

        public UiBindingSyntax? Context { get; set; }

        public string? StableId { get; set; }

        public string? Icon { get; set; }

        public List<ComponentPropertySyntax> Properties { get; } = [];

        public List<ComponentExposedValueSyntax> Exposes { get; } = [];

        public List<PresentationValueSyntax> Presentation { get; } = [];

        public List<ComponentSlotSyntax> Slots { get; } = [];

        public List<BehaviorSyntax> Behaviors { get; } = [];

        public List<UsesBehaviorSyntax> UsedBehaviors { get; } = [];
    }
}
