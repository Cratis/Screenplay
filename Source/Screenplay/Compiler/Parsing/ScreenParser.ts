// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { parsePlainScreenAction } from './ScreenActionParser';
import {
    ComponentExposedValueSyntax, ComponentSlotSyntax, ComponentPropertySyntax, PresentationValueSyntax,
    ScreenActionSyntax, ScreenGuardedActionSyntax, ScreenCodeSyntax, ScreenColumnSyntax, ScreenComponentSyntax, ScreenDataFilterSyntax, ScreenDataSyntax, ScreenDirectiveSyntax, ScreenFieldSyntax, ScreenNeedSyntax,
    ScreenNavigateSyntax, ScreenNavigationParameterSyntax, ScreenSectionSyntax, ScreenSlotSyntax, ScreenSummarySyntax, ScreenSyntax, ScreenTableSearchSyntax, ScreenTableSyntax,
    ScreenTemplateReferenceSyntax, ScreenTitleSyntax, ScreenToolbarSyntax, ScreenFit, ScreenShowSyntax, HookOpening, ScreenActionSubjectKind, ToolbarButtonSyntax, ToolbarEmphasis, ToolbarItemKind, ToolbarItemSyntax,
} from '../Syntax/Screens';
import { AuthorizeSyntax } from '../Syntax/Authorization';
import { stringBodyPattern, unescapeString } from '../Text/StringLiteral';
import { pattern } from '../Text/patterns';
import { parseAuthorize } from './AuthorizeParser';
import { AvailableSyntax } from '../Syntax/Availability';
import { addAvailabilityGate, isAvailabilityGate } from './AvailabilityParser';
import { parseSubjectClause } from './ActionSubjectClause';
import { ScreenVisualSyntax } from '../Syntax/Screens';
import { parseScreenVisual } from './ScreenVisualParser';
import { parseFencedText } from './CodeBlockParser';
import { parseLiteral, parseMappingSource } from './ExpressionParser';
import { parseDescription } from './DescriptionParser';
import { isFileDirective } from './FileReferences';
import { parseGuardedAction, validateCondition } from './GuardedActionParser';
import { parseCondition } from './ConditionParser';
import { ConditionSyntax } from '../Syntax/Conditions';
import { ComponentSignalUse, componentSignalUses } from './ComponentSignalUses';
import { BehaviorSyntax, UsesBehaviorSyntax } from '../Syntax/Interactions';
import { interactionAttachments, parseInlineBehavior, parseUsesBehavior } from './InteractionParser';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { isValidTemplateVersionRange, parseBlueprintReference, startsBlueprintReference } from './TemplateReferenceText';
import { parseTypeRef } from './PropertyLineParser';
import { parseFromClause, parseFromClauseOn } from './UiBindingParser';
import { ScreenContributionSyntax } from '../Syntax/CompositionSyntax';
import { locationOf, SourceLine } from './SourceLine';
import { parseStructuredValue, StructuredMarker } from './StructuredBlockParser';
import { renamedForSlotsAndOutlets, replacedForSlotsAndOutlets } from './SlotsAndOutletsMigration';
import type { OutletPositionSyntax, OutletSyntax } from '../Syntax/Outlets';
import { addOutletOverride, parseOutletPosition, reportRepeatedPosition } from './OutletParser';

// Parses 'screen' declarations the way the C# ScreenParser does - intent level directives, the template
// whose slots they fill, and inline code. Interaction bodies remain opaque in the AST, but 'on' alternatives
// are checked for structure, condition operands and shadowing; 'uses' attachments are recognized.

const operand = `(?:"(${stringBodyPattern})"|(\\$strings\\.\\w+(?:\\.\\w+)*))`;
const header = pattern('^screen\\s+([A-Za-z_]\\w*)$');
const need = pattern('^data\\s+([A-Za-z_]\\w*(?:\\[\\])?)(?:\\s+as\\s+([A-Za-z_]\\w*))?$');
const templateHeader = pattern('^screen\\s+template(\\s|$)');
const dataFilter = /^filter\s+([a-z_]\w*)\s*=\s*(.+)$/d;
const dataFilterString = /^(?:"(?:[^"\\]|\\.)*"|'(?:[^'\\]|\\.)*')$/;
const data = pattern('^data\\s+([\\w.]+(?:\\[\\])?)\\s+via\\s+query\\s+(\\w+(?:\\.\\w+)*)(?:\\s+by\\s+(\\w+))?$');
const action = pattern('^action\\s+([A-Za-z_]\\w*(?:\\.\\w+)*)$');
const label = pattern(`^label\\s+${operand}$`);
const guardedAction = pattern(`^action\\s+${operand}$`);
const navigate = pattern('^navigate\\s+to\\s+(\\w+(?:\\.\\w+)*)(?:\\s+by\\s+(\\w+))?$');
const route = pattern(`^route\\s+${operand}$`);
const outletPattern = pattern('^outlet\\s+([A-Za-z_]\\w*)$');
const navigationSlotPattern = pattern('^slot\\s+([A-Za-z_]\\w*)$');
const contributionPattern = pattern('^contribute\\s+to\\s+([A-Za-z_]\\w*)(?:\\s+order\\s+(-?\\d+))?$');
const parameter = pattern('^parameter\\s+([A-Za-z_]\\w*)\\s+from\\s+(.+)$');
const component = pattern('^component\\s+([A-Za-z_]\\w*(?:\\.[A-Za-z_]\\w*)*)\\s+([A-Za-z_]\\w*)$');
const stableId = pattern(`^id\\s+(?:"(${stringBodyPattern})"|(\\S+))$`);
const componentPropertyBinding = pattern('^property\\s+([\\w.]+)\\s+from\\s+(.+)$');
const componentPropertyLiteral = pattern('^property\\s+([\\w.]+)\\s*=\\s+(.+)$');
const componentPropertyBlock = pattern('^property\\s+([\\w.]+)(?:\\s+(none|empty))?$');
const exposes = pattern('^exposes\\s+([A-Za-z_]\\w*)\\s+from\\s+(.+)$');
const presentation = pattern(`^presentation\\s+([A-Za-z_]\\w*)\\s+${operand}$`);
const confirmPattern = pattern(`^confirm\\s+${operand}$`);
const toolbarItem = pattern('^item\\s+([A-Za-z_]\\w*)\\s+(action|navigate|dialog)(?:\\s+to)?\\s+([A-Za-z_]\\w*(?:\\.\\w+)*)$');
const toolbarButton = pattern(`^button\\s+(?:"(${stringBodyPattern})"|([A-Za-z_][\\w-]*))(?:\\s+(.*))?$`);
const toolbarButtonPart = new RegExp(pattern(`\\s*(title|slice|emphasis|icon|runs|for|opens)\\s+(?:"(${stringBodyPattern})"|(\\$strings\\.\\w+(?:\\.\\w+)*)|([A-Za-z_][\\w.-]*))(?=\\s|$)`).source, 'uy');
const toolbarOpensSlot = new RegExp(pattern('\\s*opens\\s+in\\s+slot\\s+([A-Za-z_][\\w-]*)(?=\\s|$)').source, 'uy');
const enabledWhenPattern = pattern('^enabled\\s+when\\s+(.+)$');
const fitsPattern = pattern('^fits\\s+([A-Za-z_]\\w*(?:\\s*,\\s*[A-Za-z_]\\w*)*)$');
const showPattern = pattern('^show\\s+([A-Za-z_]\\w*(?:\\.[A-Za-z_]\\w*)*)\\s+by\\s+([A-Za-z_]\\w*)\\s+from\\s+([A-Za-z_][\\w-]*)\\.selection$');
const fitRoles: Record<string, ScreenFit> = { dialog: 'Dialog', drawer: 'Drawer', pane: 'Pane', panel: 'Panel', page: 'Page' };
const toolbarSlicePath = pattern('^[A-Za-z_]\\w*(?:\\.[A-Za-z_]\\w*)*$');
const slot = pattern('^[a-z_]\\w*$');
const title = pattern(`^title\\s+${operand}(?:\\s+from\\s+(.+))?$`);
const otherTitleSource = pattern('^(?:query|component|literal) +\\S');
const titleDataPath = pattern('^data +[A-Za-z_]\\w*(?:\\.[A-Za-z_]\\w*)+$');
const tableSearch = pattern(`^search\\s+sets\\s+([A-Za-z_]\\w*(?:\\.\\w+)*)\\.([a-z_]\\w*)(?:\\s+label\\s+${operand})?$`);
const column = pattern(`^column\\s+([\\w.]+)(?:\\s+label\\s+${operand})?$`);
const rowClick = pattern('^on\\s+row-click\\s+(navigate\\s+to\\s+.+)$');
const field = pattern(`^field\\s+([\\w.]+)\\s+label\\s+${operand}$`);

const operandText = (match: RegExpExecArray, quotedGroup: number): string =>
    match[quotedGroup] !== undefined ? unescapeString(match[quotedGroup]) : match[quotedGroup + 1];

const isInteraction = (line: SourceLine): boolean => ['on', 'uses'].includes(firstWord(line.content));

const isCodeLine = (context: ParserContext, line: SourceLine): boolean => line.content.startsWith('```') || context.languages.has(line.content);

export function parseScreen(context: ParserContext, line: SourceLine): ScreenSyntax {
    const match = header.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidScreenDeclaration, `Invalid screen declaration '${line.content}' - expected 'screen <Name>'`, locationOf(line));
    }
    const directives: ScreenDirectiveSyntax[] = [];
    const contributions: ScreenContributionSyntax[] = [];
    const outlets: OutletSyntax[] = [];
    let description: string | null = null;
    let fits: ScreenFit[] | undefined;
    const visuals: ScreenVisualSyntax[] = [];
    const available: AvailableSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        if (parseScreenVisual(context, child, visuals)) continue;
        if (firstWord(child.content) === 'available' && isAvailabilityGate(child.content)) {
            addAvailabilityGate(context, child, available);
        } else if (firstWord(child.content) === 'fits') {
            fits = parseFits(context, child, match?.[1] ?? '', fits);
        } else if (firstWord(child.content) === 'contribute') {
            const parsed = parseScreenContribution(context, child);
            if (parsed !== undefined) contributions.push(parsed);
        } else if (firstWord(child.content) === 'outlet') {
            addOutletOverride(context, child, 'screen', outlets);
        } else if (firstWord(child.content) === 'description') {
            description = parseDescription(context, child, description, `Screen '${match?.[1] ?? ''}'`);
        } else if (!isFileDirective(child)) {
            pushDirective(context, child, directives, true);
        }
    }
    return { kind: 'ScreenSyntax', name: match?.[1] ?? '', directives, description, ...(available.length > 0 ? { available } : {}), ...(contributions.length > 0 ? { contributions } : {}), ...(outlets.length > 0 ? { outlets } : {}), ...(fits !== undefined && fits.length > 0 ? { fits } : {}), ...(visuals.length > 0 ? { visuals } : {}), location: locationOf(line) };
}

// 'fits <role>, ...' - the places a slice's screen fits, in order of preference (PLAY0906).
function parseFits(context: ParserContext, line: SourceLine, screen: string, existing: ScreenFit[] | undefined): ScreenFit[] {
    context.skipBlock(line.indent);
    if (existing !== undefined) {
        context.error(DiagnosticCodes.InvalidScreenFits, `Screen '${screen}' states 'fits' more than once - list every place on one line, in order of preference`, locationOf(line));
        return existing;
    }
    const match = fitsPattern.exec(line.content);
    if (match === null) {
        const hint = line.content.startsWith('fits slot') ? " - 'fits slot <name>' belongs to a screen template; a screen lists roles" : '';
        context.error(DiagnosticCodes.InvalidScreenFits, `Invalid fits '${line.content}' on screen '${screen}' - expected fits <dialog|drawer|pane|panel|page>[, ...]${hint}`, locationOf(line));
        return [];
    }
    const fits: ScreenFit[] = [];
    for (const role of match[1].split(',').map(part => part.trim())) {
        const fit = Object.hasOwn(fitRoles, role) ? fitRoles[role] : undefined;
        if (fit === undefined) {
            context.error(DiagnosticCodes.InvalidScreenFits, `Screen '${screen}' fits '${role}', which is not a place - expected dialog, drawer, pane, panel or page`, locationOf(line));
        } else if (fits.includes(fit)) {
            context.error(DiagnosticCodes.InvalidScreenFits, `Screen '${screen}' fits '${role}' more than once`, locationOf(line));
        } else {
            fits.push(fit);
        }
    }
    return fits;
}

// 'show <Screen> by <param> from <element>.selection' - whether it stands in a template slot and what it names are C# checks.
function parseShow(context: ParserContext, line: SourceLine): ScreenShowSyntax | undefined {
    context.skipBlock(line.indent);
    const match = showPattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidScreenShow, `Invalid show '${line.content}' - expected 'show <Screen> by <param> from <element>.selection'`, locationOf(line));
        return undefined;
    }
    return { kind: 'ScreenShowSyntax', screen: match[1], by: match[2], element: match[3], location: locationOf(line) };
}

// 'enabled when <condition>' under a button or toolbar item, in the guarded-action condition grammar.
function parseEnabledWhen(context: ParserContext, line: SourceLine, text: string): ConditionSyntax | null {
    const condition = parseCondition(context, text, locationOf(line), true);
    if (condition !== null && condition !== undefined) validateCondition(context, condition);
    return condition ?? null;
}

function parseScreenContribution(context: ParserContext, line: SourceLine): ScreenContributionSyntax | undefined {
    const match = contributionPattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.UnknownScreenDirective, `Invalid screen contribution '${line.content}' - expected 'contribute to <Point> [order <n>]'`, locationOf(line));
        context.skipBlock(line.indent);
        return undefined;
    }
    return { kind: 'ScreenContributionSyntax', contributionPoint: match[1], order: match[2] === undefined ? null : Number(match[2]), directives: parseDirectives(context, line), location: locationOf(line) };
}

function pushDirective(context: ParserContext, line: SourceLine, directives: ScreenDirectiveSyntax[], screenBody = false): void {
    const directive = parseDirective(context, line, screenBody);
    if (directive !== undefined) {
        directives.push(directive);
    }
}

function parseDirectives(context: ParserContext, parent: SourceLine, screenBody = false): ScreenDirectiveSyntax[] {
    const directives: ScreenDirectiveSyntax[] = [];
    for (let child = context.peekChild(parent.indent); child !== undefined; child = context.peekChild(parent.indent)) {
        context.reader.takeSignificant();
        pushDirective(context, child, directives, screenBody);
    }
    return directives;
}

export function parseDirective(context: ParserContext, line: SourceLine, screenBody = false): ScreenDirectiveSyntax | undefined {
    validateNonActionSubjectClause(context, line);
    switch (firstWord(line.content)) {
        case 'data':
            return parseData(context, line);
        case 'action':
            return parseAction(context, line);
        case 'template':
            return parseTemplateReference(context, line, screenBody);
        case 'section':
            return parseSection(context, line, screenBody);
        case 'title':
            return parseTitle(context, line, screenBody);
        case 'table':
            return parseTable(context, line);
        case 'summary':
            return parseSummary(context, line);
        case 'component':
            return parseComponent(context, line);
        case 'toolbar':
            return parseToolbar(context, line);
        case 'navigate':
            return parseNavigate(context, line.content, line);
        case 'show':
            return parseShow(context, line);
        case 'on': {
            const parsed = parseInlineBehavior(context, line);
            return parsed === null ? undefined : { kind: 'ScreenBehaviorSyntax', behavior: parsed.behavior, location: locationOf(line) };
        }
        case 'uses': {
            const uses = parseUsesBehavior(context, line);
            return uses === null ? undefined : { kind: 'ScreenUsesBehaviorSyntax', uses, location: locationOf(line) };
        }
        default:
            if (isCodeLine(context, line)) {
                return parseCode(context, line);
            }
            context.error(DiagnosticCodes.UnknownScreenDirective, `Unexpected '${line.content}' in screen body`, locationOf(line));
            context.skipBlock(line.indent);
            return undefined;
    }
}

// Whether a module-level line declares a screen template ('screen template <Name>') rather than a screen.
export const isScreenTemplateHeader = (content: string): boolean => templateHeader.test(content);

function parseData(context: ParserContext, line: SourceLine): ScreenDataSyntax | ScreenNeedSyntax | undefined {
    const needMatch = need.exec(line.content);
    if (needMatch !== null) {
        return { kind: 'ScreenNeedSyntax', type: parseTypeRef(needMatch[1], locationOf(line)), alias: needMatch[2] ?? null, location: locationOf(line) };
    }
    const match = data.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidDataDirective, `Invalid data directive '${line.content}' - expected 'data <ReadModel> via query <Query> [by <param>]' or, for data a slice provides, 'data <Shape>[] [as <alias>]'`, locationOf(line));
        return undefined;
    }
    const available: AvailableSyntax[] = [];
    const filters: ScreenDataFilterSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        const keyword = firstWord(child.content);
        if (keyword === 'available' && isAvailabilityGate(child.content)) {
            context.reader.takeSignificant();
            addAvailabilityGate(context, child, available);
        } else if (keyword === 'filter') {
            context.reader.takeSignificant();
            const filter = dataFilter.exec(child.content);
            if (filter === null) {
                context.error(DiagnosticCodes.InvalidDataDirective, `Invalid data filter '${child.content}' - expected 'filter <argument> = <value>'`, locationOf(child));
                continue;
            }
            const text = filter[2];
            const location = locationOf(child);
            const valueLocation = { ...location, column: location.column + filter.indices![2]![0] };
            const value = text.startsWith('"') || text.startsWith("'")
                ? dataFilterString.test(text) ? parseLiteral(text, valueLocation, context) : undefined
                : parseLiteral(text, valueLocation, context);
            filters.push({ kind: 'ScreenDataFilterSyntax', argument: filter[1], value: value ?? { kind: 'RawExpressionSyntax', text, location: valueLocation }, location });
        } else break;
    }
    return { kind: 'ScreenDataSyntax', type: parseTypeRef(match[1], locationOf(line)), query: match[2], by: match[3] ?? null, ...(available.length > 0 ? { available } : {}), ...(filters.length > 0 ? { filters } : {}), location: locationOf(line) };
}

function validateNonActionSubjectClause(context: ParserContext, line: SourceLine): void {
    const grammar = new Map<string, { test(content: string): boolean }>([['data', { test: (content: string) => data.test(content) || need.test(content) }], ['navigate', navigate], ['component', component], ['title', title]]).get(firstWord(line.content));
    // Expressions, code and open-ended template references belong to their own parsers.
    if (grammar !== undefined) parseSubjectClause(context, line, false, content => grammar.test(content));
}

function parseAction(context: ParserContext, line: SourceLine): ScreenActionSyntax | ScreenGuardedActionSyntax | undefined {
    const parsed = parseSubjectClause(context, line, true, content => action.test(content) || guardedAction.test(content));
    const result = parseActionHeader(context, line, parsed);
    if (result === undefined || parsed.subject === undefined) return result;
    return { ...result, subject: parsed.subject };
}

function parseActionHeader(context: ParserContext, line: SourceLine, parsed: ReturnType<typeof parseSubjectClause>): ScreenActionSyntax | ScreenGuardedActionSyntax | undefined {
    const guarded = guardedAction.exec(parsed.header);
    if (guarded !== null) return parseGuardedAction(context, line, operandText(guarded, 1), parseNavigate);
    const match = action.exec(parsed.header);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidActionDirective, `Invalid action directive '${line.content}' - expected 'action <Command>'`, locationOf(line));
        context.skipBlock(line.indent);
        return undefined;
    }
    return parsePlainScreenAction(context, line, { ...parsed, command: match[1] }, { navigate: parseNavigate, presentation: parsePresentationValue });
}

export function parseNavigate(context: ParserContext, text: string, line: SourceLine): ScreenNavigateSyntax | undefined {
    const match = navigate.exec(text);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidNavigation, `Invalid navigation '${text}' - expected 'navigate to <Screen> [by <param>]'`, locationOf(line));
        return undefined;
    }
    const parameters: ScreenNavigationParameterSyntax[] = [];
    let routeValue: string | null = null;
    let slotValue: string | null = null;
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        const parameterMatch = parameter.exec(child.content);
        if (parameterMatch !== null) {
            parameters.push({ kind: 'ScreenNavigationParameterSyntax', name: parameterMatch[1], binding: parseFromClauseOn(context, parameterMatch[2], child), location: locationOf(child) });
            continue;
        }
        const routeMatch = route.exec(child.content);
        if (routeMatch !== null) {
            routeValue = operandText(routeMatch, 1);
            continue;
        }
        const slotMatch = navigationSlotPattern.exec(child.content);
        if (slotMatch !== null) {
            slotValue = slotMatch[1];
            continue;
        }
        const outletMatch = outletPattern.exec(child.content);
        if (outletMatch !== null) {
            context.error(DiagnosticCodes.RemovedNavigationOutlet, renamedForSlotsAndOutlets(`'outlet ${outletMatch[1]}' in a navigation`, `slot ${outletMatch[1]}`), locationOf(child));
            slotValue = outletMatch[1];
            continue;
        }
        context.error(DiagnosticCodes.InvalidNavigation, `Unexpected '${child.content}' in navigation - expected 'route "..."', 'slot <name>' or 'parameter <name> from <binding>'`, locationOf(child));
    }
    return { kind: 'ScreenNavigateSyntax', screen: match[1], by: match[2] ?? null, route: routeValue, ...(slotValue === null ? {} : { slot: slotValue }), parameters, location: locationOf(line) };
}

function parseTemplateReference(context: ParserContext, line: SourceLine, screenBody: boolean): ScreenTemplateReferenceSyntax {
    let name = line.content.substring('template'.length).trim();
    let blueprint: string | null = null;
    let version: string | null = null;
    if (startsBlueprintReference(name)) {
        const reference = parseBlueprintReference(name);
        if (reference === undefined) {
            context.error(DiagnosticCodes.UnknownLayoutDirective, `Invalid template reference '${line.content}' - expected 'template <Name>' or 'template blueprint <Blueprint> <Name> [version "<range>"]'`, locationOf(line));
        } else {
            ({ blueprint, name, version } = reference);
            if (version !== null && !isValidTemplateVersionRange(version)) {
                context.error(DiagnosticCodes.InvalidTemplateVersionRange, `The template version range '${version}' is not one Scene understands - use '*', an exact version or a ^, ~, >=, >, <= or < range such as "^1.2"`, locationOf(line));
            }
        }
    }
    const slots: ScreenSlotSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        if (!slot.test(child.content)) {
            context.error(DiagnosticCodes.InvalidScreenLayoutSlot, `Expected a slot name in template '${name}', got '${child.content}'`, locationOf(child));
            context.skipBlock(child.indent);
            continue;
        }
        slots.push({ kind: 'ScreenSlotSyntax', name: child.content, directives: parseDirectives(context, child, screenBody), location: locationOf(child) });
    }
    return { kind: 'ScreenTemplateReferenceSyntax', name, slots, ...(blueprint === null ? {} : { blueprint }), ...(version === null ? {} : { version }), location: locationOf(line) };
}

function parseSection(context: ParserContext, line: SourceLine, screenBody: boolean): ScreenSectionSyntax {
    const name = line.content.substring('section'.length).trim();
    return { kind: 'ScreenSectionSyntax', name, directives: parseDirectives(context, line, screenBody), location: locationOf(line) };
}

function parseTitle(context: ParserContext, line: SourceLine, screenBody: boolean): ScreenTitleSyntax {
    const location = locationOf(line);
    const match = title.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidTitleDirective, `Invalid title directive '${line.content}' - expected 'title "..."'`, location);
        return { kind: 'ScreenTitleSyntax', text: '', location };
    }
    const syntax = { kind: 'ScreenTitleSyntax' as const, text: operandText(match, 1), location };
    const clause = match[3];
    if (clause === undefined) return syntax;
    if (!screenBody) {
        context.error(DiagnosticCodes.TitleBindingSourceNotScreenData, 'A title binding must name a data source declared on its enclosing screen', location);
        return syntax;
    }
    if (otherTitleSource.test(clause)) {
        context.error(DiagnosticCodes.TitleBindingNeedsSingleItem, "A title binding must read one item with 'from data <ReadModel>.<property>'", location);
        return syntax;
    }
    if (!titleDataPath.test(clause)) {
        context.error(DiagnosticCodes.InvalidTitleDirective, `Invalid title directive '${line.content}' - expected 'title "..."'`, location);
        return syntax;
    }
    return { ...syntax, binding: parseFromClause(context, clause, location) };
}

function parseTable(context: ParserContext, line: SourceLine): ScreenTableSyntax {
    const target = line.content.substring('table'.length).trim();
    const columns: ScreenColumnSyntax[] = [];
    const behaviors: BehaviorSyntax[] = [];
    const usedBehaviors: UsesBehaviorSyntax[] = [];
    let click: ScreenNavigateSyntax | null = null;
    let search: ScreenTableSearchSyntax | undefined;
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        if (firstWord(child.content) === 'search') {
            const binding = tableSearch.exec(child.content);
            if (search !== undefined) {
                context.error(DiagnosticCodes.DuplicateTableSearch, "A table declares at most one 'search' binding", locationOf(child));
            } else if (binding === null) {
                context.error(DiagnosticCodes.UnknownTableDirective, 'Expected \'search sets <Query>.<filter> [label "<text>" or $strings.<key>]\'', locationOf(child));
            } else {
                const labelled = binding[3] !== undefined || binding[4] !== undefined;
                search = { kind: 'ScreenTableSearchSyntax', query: binding[1], parameter: binding[2], label: labelled ? operandText(binding, 3) : null, location: locationOf(child) };
            }
            continue;
        }
        const columnMatch = column.exec(child.content);
        const clickMatch = rowClick.exec(child.content);
        if (columnMatch !== null) {
            const labelled = columnMatch[2] !== undefined || columnMatch[3] !== undefined;
            columns.push({ kind: 'ScreenColumnSyntax', property: columnMatch[1], label: labelled ? operandText(columnMatch, 2) : null, location: locationOf(child) });
        } else if (clickMatch !== null) {
            click = parseNavigate(context, clickMatch[1], child) ?? null;
        } else if (firstWord(child.content) === 'on') {
            const parsed = parseInlineBehavior(context, child);
            if (parsed !== null) behaviors.push(parsed.behavior);
        } else if (isInteraction(child)) {
            const uses = parseUsesBehavior(context, child);
            if (uses !== null) usedBehaviors.push(uses);
        } else {
            context.error(DiagnosticCodes.UnknownTableDirective, `Unexpected '${child.content}' in table - expected 'search sets ...', 'column ...', 'on row-click navigate to ...', 'on <trigger>' or 'uses <Behavior>'`, locationOf(child));
        }
    }
    return { kind: 'ScreenTableSyntax', target, columns, rowClick: click, ...(search === undefined ? {} : { search }), ...interactionAttachments(behaviors, usedBehaviors), location: locationOf(line) };
}

function parseSummary(context: ParserContext, line: SourceLine): ScreenSummarySyntax {
    const target = line.content.substring('summary'.length).trim();
    const fields: ScreenFieldSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        const match = field.exec(child.content);
        if (match === null) {
            context.error(DiagnosticCodes.UnknownSummaryDirective, `Unexpected '${child.content}' in summary - expected 'field <property> label "..."'`, locationOf(child));
            continue;
        }
        fields.push({ kind: 'ScreenFieldSyntax', property: match[1], label: operandText(match, 2), location: locationOf(child) });
    }
    return { kind: 'ScreenSummarySyntax', target, fields, location: locationOf(line) };
}


const componentsWithInteractions = new WeakSet<ScreenComponentSyntax>();
export const hasComponentInteractions = (component: ScreenComponentSyntax): boolean => componentsWithInteractions.has(component);

function parseComponent(context: ParserContext, line: SourceLine): ScreenComponentSyntax | undefined {
    const match = component.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.UnknownScreenDirective, `Invalid component directive '${line.content}' - expected 'component <Package.Component> <name>'`, locationOf(line));
        context.skipBlock(line.indent);
        return undefined;
    }

    let dataContext = null;
    let componentStableId = null;
    let icon = null;
    const properties: ComponentPropertySyntax[] = [];
    const exposedValues: ComponentExposedValueSyntax[] = [];
    const presentationValues: PresentationValueSyntax[] = [];
    const slots: ComponentSlotSyntax[] = [];
    const signalUses: ComponentSignalUse[] = [];
    let hasInteractions = false;
    const behaviors: BehaviorSyntax[] = [];
    const usedBehaviors: UsesBehaviorSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        switch (firstWord(child.content)) {
            case 'context':
                dataContext = parseUiContext(context, child);
                break;
            case 'id':
                componentStableId = parseStableId(context, child);
                break;
            case 'property':
                parseComponentProperty(context, child, properties);
                break;
            case 'icon':
                icon = child.content.substring('icon'.length).trim();
                break;
            case 'presentation':
                parsePresentationValue(context, child, presentationValues);
                break;
            case 'exposes':
                parseExposedValue(context, child, exposedValues);
                break;
            case 'slot':
                slots.push({ kind: 'ComponentSlotSyntax', name: child.content.substring('slot'.length).trim(), directives: parseDirectives(context, child), location: locationOf(child) });
                break;
            case 'outlet': {
                const renamed = child.content.substring('outlet'.length).trim();
                context.error(DiagnosticCodes.RemovedComponentOutlet, renamedForSlotsAndOutlets(`'outlet ${renamed}' in a component`, `slot ${renamed}`), locationOf(child));
                slots.push({ kind: 'ComponentSlotSyntax', name: renamed, directives: parseDirectives(context, child), location: locationOf(child) });
                break;
            }
            case 'on': {
                const parsed = parseInlineBehavior(context, child, match[1].split('.').length === 2);
                if (parsed !== null) {
                    hasInteractions = true;
                    signalUses.push(signalUseOf(parsed.lines));
                    behaviors.push(parsed.behavior);
                }
                break;
            }
            case 'uses': {
                const uses = parseUsesBehavior(context, child);
                if (uses !== null) {
                    hasInteractions = true;
                    usedBehaviors.push(uses);
                }
                break;
            }
            default:
                context.error(DiagnosticCodes.UnknownScreenDirective, `Unexpected '${child.content}' in component - expected context, id, property, icon, presentation, exposes, slot, on or uses`, locationOf(child));
                context.skipBlock(child.indent);
                break;
        }
    }

    const placed: ScreenComponentSyntax = { kind: 'ScreenComponentSyntax', component: match[1], name: match[2], stableId: componentStableId, context: dataContext, properties, exposes: exposedValues, presentation: presentationValues, icon, slots, ...interactionAttachments(behaviors, usedBehaviors), location: locationOf(line) };
    if (signalUses.length > 0) componentSignalUses.set(placed, signalUses);
    if (hasInteractions) componentsWithInteractions.add(placed);
    return placed;
}

// The trigger an 'on' line names and the 'signal.<value>' reads of the actions below it.
function signalUseOf(lines: readonly SourceLine[]): ComponentSignalUse {
    const [header, ...body] = lines;
    const reads = body.flatMap(line => [...line.content.matchAll(/\bfrom\s+signal\.([A-Za-z_]\w*)/g)].map(read => ({ value: read[1], location: locationOf(line) })));
    return { trigger: header.content.replace(/^on\s+/, '').trim(), location: locationOf(header), reads };
}

function parseUiContext(context: ParserContext, line: SourceLine) {
    return parseUiBindingValue(context, line.content.substring('context'.length).trim(), line);
}

function parseComponentProperty(context: ParserContext, line: SourceLine, properties: ComponentPropertySyntax[]): void {
    const bound = componentPropertyBinding.exec(line.content);
    if (bound !== null) {
        properties.push({ kind: 'ComponentPropertySyntax', property: bound[1], binding: parseFromClauseOn(context, bound[2], line), value: null, location: locationOf(line) });
        return;
    }
    const literal = componentPropertyLiteral.exec(line.content);
    if (literal !== null) {
        properties.push({ kind: 'ComponentPropertySyntax', property: literal[1], binding: null, value: parseMappingSource(literal[2], locationOf(line), context), location: locationOf(line) });
        return;
    }
    const structured = componentPropertyBlock.exec(line.content);
    if (structured !== null) {
        properties.push({ kind: 'ComponentPropertySyntax', property: structured[1], binding: null, value: parseStructuredValue(context, line, structured[2] as StructuredMarker), location: locationOf(line) });
        return;
    }
    context.error(DiagnosticCodes.UnknownScreenDirective, `Invalid component property '${line.content}' - expected 'property <path> from <binding>', 'property <path> = <literal>', or 'property <path>' with the object or list as an indented block`, locationOf(line));
}

function parseStableId(context: ParserContext, line: SourceLine): string | null {
    const match = stableId.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.UnknownScreenDirective, `Invalid component id '${line.content}' - expected 'id "stable-id"'`, locationOf(line));
        return null;
    }
    return operandText(match, 1);
}

function parseExposedValue(context: ParserContext, line: SourceLine, values: ComponentExposedValueSyntax[]): void {
    const match = exposes.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.UnknownScreenDirective, `Invalid exposed value '${line.content}' - expected 'exposes <name> from <binding>'`, locationOf(line));
        return;
    }
    values.push({ kind: 'ComponentExposedValueSyntax', name: match[1], binding: parseFromClauseOn(context, match[2], line), location: locationOf(line) });
}

function parsePresentationValue(context: ParserContext, line: SourceLine, values: PresentationValueSyntax[]): void {
    const match = presentation.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.UnknownScreenDirective, `Invalid presentation value '${line.content}' - expected 'presentation <key> "value"'`, locationOf(line));
        return;
    }
    values.push({ kind: 'PresentationValueSyntax', name: match[1], value: operandText(match, 2), location: locationOf(line) });
}

// A feature or module 'toolbar <name>' is an extending outlet since Screenplay 6.
export function reportFeatureToolbar(context: ParserContext, line: SourceLine, owner: string): void {
    const name = line.content.substring('toolbar'.length).trim();
    context.error(DiagnosticCodes.RemovedFeatureToolbar, replacedForSlotsAndOutlets(`'${line.content}' in a ${owner}`, `outlet ${name.length === 0 ? '<name>' : name} extends`), locationOf(line));
    context.skipBlock(line.indent);
}

export function parseToolbar(context: ParserContext, line: SourceLine): ScreenToolbarSyntax {
    const name = line.content.substring('toolbar'.length).trim();
    const items: ToolbarItemSyntax[] = [];
    const buttons: ToolbarButtonSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        if (firstWord(child.content) === 'button') {
            const button = parseToolbarButton(context, child);
            if (button !== undefined) buttons.push(button);
            continue;
        }
        const item = parseToolbarItem(context, child);
        if (item !== undefined) items.push(item);
    }
    return { kind: 'ScreenToolbarSyntax', name, items, ...(buttons.length > 0 ? { buttons } : {}), location: locationOf(line) };
}

const toolbarButtonExpected = 'button <id> title "<text>" [slice <Module>.<Feature>.<Slice>] [emphasis primary|secondary|quiet] [icon <name>] [runs close|submit|refresh] [for item|for screen] [opens dialog|drawer|in slot <name>]';
const builtInRuns = new Set(['close', 'submit', 'refresh']);

// A button is one line; the C# compiler checks what it names (PLAY0761-PLAY0765), this one reads its grammar.
export function parseToolbarButton(context: ParserContext, line: SourceLine, allowPosition = false): ToolbarButtonSyntax | undefined {
    const head = toolbarButton.exec(line.content);
    if (head === null) {
        context.error(DiagnosticCodes.InvalidToolbarButton, `Invalid toolbar button '${line.content}' - expected ${toolbarButtonExpected}`, locationOf(line));
        context.skipBlock(line.indent);
        return undefined;
    }
    const id = head[1] !== undefined ? unescapeString(head[1]) : head[2];
    const rest = head[3] ?? '';
    let buttonTitle: string | undefined;
    let slice: string | undefined;
    let icon: string | undefined;
    let emphasis: ToolbarEmphasis | undefined;
    let runs: string | undefined;
    let subject: ScreenActionSubjectKind | undefined;
    let opens: HookOpening | undefined;
    let opensSlot: string | undefined;
    let valid = true;
    let position = 0;
    while (position < rest.length) {
        toolbarOpensSlot.lastIndex = position;
        const slotMatch = toolbarOpensSlot.exec(rest);
        if (slotMatch !== null) {
            position = slotMatch.index + slotMatch[0].length;
            if (opens !== undefined) {
                context.error(DiagnosticCodes.InvalidToolbarButton, `Toolbar button '${id}' states 'opens' more than once`, locationOf(line));
                continue;
            }
            opens = 'Slot';
            opensSlot = slotMatch[1];
            continue;
        }
        toolbarButtonPart.lastIndex = position;
        const part = toolbarButtonPart.exec(rest);
        if (part === null) {
            context.error(DiagnosticCodes.InvalidToolbarButton, `Invalid toolbar button '${line.content}' - unexpected '${rest.substring(position).trim()}'; expected ${toolbarButtonExpected}`, locationOf(line));
            valid = false;
            break;
        }
        position = part.index + part[0].length;
        const key = part[1];
        const quoted = part[2] !== undefined;
        const localized = part[3] !== undefined;
        const value = quoted ? unescapeString(part[2]) : localized ? part[3] : part[4];
        const repeated = key === 'title' ? buttonTitle !== undefined : key === 'slice' ? slice !== undefined : key === 'icon' ? icon !== undefined : key === 'runs' ? runs !== undefined
            : key === 'for' ? subject !== undefined : key === 'opens' ? opens !== undefined : emphasis !== undefined;
        if (repeated) {
            context.error(DiagnosticCodes.InvalidToolbarButton, `Toolbar button '${id}' states '${key}' more than once`, locationOf(line));
            continue;
        }
        if (key === 'title') {
            if (quoted || localized) buttonTitle = value;
            else {
                context.error(DiagnosticCodes.InvalidToolbarButton, `Invalid title '${value}' on toolbar button '${id}' - expected a quoted string or a $strings.<key> token`, locationOf(line));
                valid = false;
            }
        } else if (key === 'slice') {
            if (!quoted && !localized && toolbarSlicePath.test(value)) slice = value;
            else {
                context.error(DiagnosticCodes.InvalidToolbarButton, `Invalid slice '${value}' on toolbar button '${id}' - expected <Module>.<Feature>.<Slice>`, locationOf(line));
                valid = false;
            }
        } else if (key === 'emphasis') {
            if (!quoted && !localized && ['primary', 'secondary', 'quiet'].includes(value)) emphasis = value === 'primary' ? 'Primary' : value === 'secondary' ? 'Secondary' : 'Quiet';
            else {
                context.error(DiagnosticCodes.InvalidToolbarButton, `Invalid emphasis '${value}' on toolbar button '${id}' - expected primary, secondary or quiet`, locationOf(line));
                valid = false;
            }
        } else if (key === 'runs') {
            if (!quoted && !localized && builtInRuns.has(value)) runs = value;
            else {
                context.error(DiagnosticCodes.InvalidToolbarButton, `Invalid runs '${value}' on toolbar button '${id}' - a button runs one of the built-ins 'close', 'submit' or 'refresh'`, locationOf(line));
                valid = false;
            }
        } else if (key === 'for') {
            if (!quoted && !localized && (value === 'item' || value === 'screen')) subject = value === 'item' ? 'Item' : 'Screen';
            else {
                context.error(DiagnosticCodes.InvalidToolbarButton, `Invalid 'for ${value}' on toolbar button '${id}' - a button acts 'for item' or 'for screen'`, locationOf(line));
                valid = false;
            }
        } else if (key === 'opens') {
            if (!quoted && !localized && (value === 'dialog' || value === 'drawer')) opens = value === 'dialog' ? 'Dialog' : 'Drawer';
            else {
                context.error(DiagnosticCodes.InvalidToolbarButton, `Invalid 'opens ${value}' on toolbar button '${id}' - a button opens dialog, drawer or in slot <name>`, locationOf(line));
                valid = false;
            }
        } else {
            icon = value;
        }
    }
    if (buttonTitle === undefined && valid) {
        context.error(DiagnosticCodes.InvalidToolbarButton, `Toolbar button '${id}' has no title - expected 'button ${id} title "<text>"'`, locationOf(line));
    }
    let authorize: AuthorizeSyntax | null = null;
    let buttonConfirm: string | undefined;
    let enabledWhen: ConditionSyntax | null | undefined;
    let placement: OutletPositionSyntax | undefined;
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        const position = allowPosition ? parseOutletPosition(child) : undefined;
        if (position !== undefined) {
            if (placement !== undefined) reportRepeatedPosition(context, child, id);
            placement ??= position;
            continue;
        }
        if (firstWord(child.content) === 'authorize' && authorize === null) {
            authorize = parseAuthorize(context, child);
            continue;
        }
        if (child.content === 'runs') {
            if (runs !== undefined) {
                context.error(DiagnosticCodes.InvalidToolbarButton, `Toolbar button '${id}' runs the built-in '${runs}' and its slice - a button runs one or the other`, locationOf(child));
            } else if (opens !== undefined) {
                const stated = opens === 'Runs' ? "states 'runs' more than once" : 'both runs and opens - a button that runs its slice opens nothing';
                context.error(DiagnosticCodes.InvalidToolbarButton, `Toolbar button '${id}' ${stated}`, locationOf(child));
            } else {
                opens = 'Runs';
            }
            continue;
        }
        const enabledMatch = enabledWhen === undefined ? enabledWhenPattern.exec(child.content) : null;
        if (enabledMatch !== null) {
            enabledWhen = parseEnabledWhen(context, child, enabledMatch[1]);
            continue;
        }
        const confirmMatch = buttonConfirm === undefined ? confirmPattern.exec(child.content) : null;
        if (confirmMatch !== null) {
            buttonConfirm = operandText(confirmMatch, 1);
            continue;
        }
        context.error(DiagnosticCodes.InvalidToolbarButton, `Unexpected '${child.content}' under toolbar button '${id}' - a button takes one 'runs', 'enabled when', 'confirm' and 'authorize' line and nothing else`, locationOf(child));
        context.skipBlock(child.indent);
    }
    return {
        kind: 'ToolbarButtonSyntax', id, title: buttonTitle ?? '',
        ...(slice !== undefined ? { slice } : {}), ...(emphasis !== undefined ? { emphasis } : {}), ...(icon !== undefined ? { icon } : {}), ...(authorize !== null ? { authorize } : {}), ...(buttonConfirm !== undefined ? { confirm: buttonConfirm } : {}),
        ...(runs !== undefined ? { runs } : {}), ...(subject !== undefined ? { subject } : {}), ...(opens !== undefined ? { opens } : {}),
        ...(opensSlot !== undefined ? { opensSlot } : {}), ...(enabledWhen !== undefined && enabledWhen !== null ? { enabledWhen } : {}),
        ...(placement !== undefined ? { position: placement } : {}),
        location: locationOf(line),
    };
}

function parseToolbarItem(context: ParserContext, line: SourceLine): ToolbarItemSyntax | undefined {
    const parsed = parseSubjectClause(context, line, /^item\s+\S+\s+action\s/u.test(line.content), content => toolbarItem.test(content));
    const match = toolbarItem.exec(parsed.header);
    if (match === null) {
        context.error(DiagnosticCodes.UnknownScreenDirective, `Invalid toolbar item '${line.content}' - expected 'item <name> action <Command>', 'item <name> navigate to <Screen>', 'item <name> dialog <DialogTemplate>' or 'button <id> title "<text>" slice <Slice>'`, locationOf(line));
        context.skipBlock(line.indent);
        return undefined;
    }
    let itemLabel: string | null = parsed.label ?? null;
    let icon = null;
    let itemConfirm: string | undefined;
    let itemEnabledWhen: ConditionSyntax | null | undefined;
    const parameters: ScreenNavigationParameterSyntax[] = [];
    const presentationValues: PresentationValueSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        const labelMatch = label.exec(child.content);
        if (labelMatch !== null) {
            itemLabel = operandText(labelMatch, 1);
            continue;
        }
        const confirmMatch = confirmPattern.exec(child.content);
        if (confirmMatch !== null) {
            itemConfirm = operandText(confirmMatch, 1);
            continue;
        }
        const enabledMatch = itemEnabledWhen === undefined ? enabledWhenPattern.exec(child.content) : null;
        if (enabledMatch !== null) {
            itemEnabledWhen = parseEnabledWhen(context, child, enabledMatch[1]);
            continue;
        }
        const parameterMatch = parameter.exec(child.content);
        if (parameterMatch !== null) {
            parameters.push({ kind: 'ScreenNavigationParameterSyntax', name: parameterMatch[1], binding: parseFromClauseOn(context, parameterMatch[2], child), location: locationOf(child) });
            continue;
        }
        if (firstWord(child.content) === 'icon') {
            icon = child.content.substring('icon'.length).trim();
            continue;
        }
        parsePresentationValue(context, child, presentationValues);
    }
    const syntaxKind: ToolbarItemKind = match[2] === 'navigate' ? 'Navigate' : match[2] === 'dialog' ? 'Dialog' : 'Action';
    return { kind: 'ToolbarItemSyntax', name: match[1], syntaxKind, target: match[3], label: itemLabel, icon, ...(parsed.subject === undefined ? {} : { subject: parsed.subject }), ...(itemConfirm !== undefined ? { confirm: itemConfirm } : {}), parameters, presentation: presentationValues, ...(itemEnabledWhen !== undefined && itemEnabledWhen !== null ? { enabledWhen: itemEnabledWhen } : {}), location: locationOf(line) };
}

function parseUiBindingValue(context: ParserContext, text: string, line: SourceLine) {
    return parseFromClause(context, text, locationOf(line));
}

function parseCode(context: ParserContext, line: SourceLine): ScreenCodeSyntax | undefined {
    const language = line.content.startsWith('```') ? line.content.substring(3) : line.content;
    if (!context.languages.has(language)) {
        context.error(DiagnosticCodes.ExpectedCodeFence, `Expected a registered language on the opening fence, not '${line.content}'`, locationOf(line));
        return undefined;
    }
    if (!line.content.startsWith('```')) {
        context.warning(DiagnosticCodes.LegacyInlineCodeFence, `'${language}' on its own line is deprecated - use '\`\`\`${language}' instead`, locationOf(line));
    }
    const code = parseFencedText(context, language, line);
    return code === null ? undefined : {
        kind: 'ScreenCodeSyntax',
        code: { kind: 'CodeBlockSyntax', language, code, location: locationOf(line) },
        location: locationOf(line),
    };
}
