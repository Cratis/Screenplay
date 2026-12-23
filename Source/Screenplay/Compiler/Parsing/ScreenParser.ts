// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { nameSuggestionSuffix } from '../Diagnostics/NameSuggestions';
import { parsePlainScreenAction } from './ScreenActionParser';
import { childrenOf } from './ArrangementParser';
import {
    ComponentExposedValueSyntax, ComponentSlotSyntax, ComponentPropertySyntax, PresentationValueSyntax,
    ScreenActionSyntax, ScreenGuardedActionSyntax, ScreenCodeSyntax, ScreenColumnSyntax, ScreenComponentSyntax, ScreenDataFilterSyntax, ScreenDataSyntax, ScreenDirectiveSyntax, ScreenFieldSyntax, ScreenNeedSyntax,
    ScreenNavigateSyntax, ScreenNavigationParameterSyntax, ScreenSectionSyntax, ScreenSlotSyntax, ScreenSummarySyntax, ScreenSyntax, ScreenTableSearchSyntax, ScreenTableSyntax,
    PropertyChoiceSyntax, ScreenTemplateReferenceSyntax, ScreenTitleSyntax, ScreenToolbarSyntax, ScreenFit, ScreenShowSyntax, HookOpening, ScreenActionSubjectKind, ToolbarButtonSyntax, ToolbarEmphasis, ToolbarItemKind, ToolbarItemSyntax,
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
const toolbarItem = pattern('^item\\s+([A-Za-z_]\\w*)\\s+(dialog\\s+screen|action|navigate|dialog)(?:\\s+to)?\\s+([A-Za-z_]\\w*(?:\\.\\w+)*)$');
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

function optionalField<Key extends string, Value>(key: Key, value: Value | undefined): Partial<Record<Key, Value>> {
    return value === undefined ? {} : { [key]: value } as Record<Key, Value>;
}

function nonEmptyField<Key extends string, Value>(key: Key, values: Value[]): Partial<Record<Key, Value[]>> {
    return optionalField(key, values.length > 0 ? values : undefined);
}

const isAvailabilityLine = (line: SourceLine): boolean => firstWord(line.content) === 'available' && isAvailabilityGate(line.content);

const isCodeLine = (context: ParserContext, line: SourceLine): boolean => line.content.startsWith('```') || context.languages.has(line.content);

interface ScreenBody {
    name: string;
    directives: ScreenDirectiveSyntax[];
    description: string | null;
    available: AvailableSyntax[];
    contributions: ScreenContributionSyntax[];
    outlets: OutletSyntax[];
    fits?: ScreenFit[];
    visuals: ScreenVisualSyntax[];
}

const screenChildParsers = new Map<string, (context: ParserContext, line: SourceLine, body: ScreenBody) => void>([
    ['fits', (context, line, body) => { body.fits = parseFits(context, line, body.name, body.fits); }],
    ['contribute', (context, line, body) => {
        const parsed = parseScreenContribution(context, line);
        if (parsed !== undefined) body.contributions.push(parsed);
    }],
    ['outlet', (context, line, body) => addOutletOverride(context, line, 'screen', body.outlets)],
    ['description', (context, line, body) => { body.description = parseDescription(context, line, body.description, `Screen '${body.name}'`); }],
]);

export function parseScreen(context: ParserContext, line: SourceLine): ScreenSyntax {
    const match = header.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidScreenDeclaration, `Invalid screen declaration '${line.content}' - expected 'screen <Name>'`, locationOf(line));
    }
    const body: ScreenBody = {
        name: match?.[1] ?? '', directives: [], description: null, available: [], contributions: [], outlets: [], visuals: [],
    };
    for (const child of childrenOf(context, line)) parseScreenChild(context, child, body);
    return {
        kind: 'ScreenSyntax', name: body.name, directives: body.directives, description: body.description,
        ...nonEmptyField('available', body.available), ...nonEmptyField('contributions', body.contributions),
        ...nonEmptyField('outlets', body.outlets), ...nonEmptyField('fits', body.fits ?? []), ...nonEmptyField('visuals', body.visuals),
        location: locationOf(line),
    };
}

function parseScreenChild(context: ParserContext, line: SourceLine, body: ScreenBody): void {
    if (parseScreenVisual(context, line, body.visuals)) return;
    if (isAvailabilityLine(line)) {
        addAvailabilityGate(context, line, body.available);
        return;
    }
    const read = screenChildParsers.get(firstWord(line.content));
    if (read !== undefined) read(context, line, body);
    else if (!isFileDirective(line)) pushDirective(context, line, body.directives, true);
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

const directiveParsers = new Map<string, (context: ParserContext, line: SourceLine, screenBody: boolean) => ScreenDirectiveSyntax | undefined>([
    ['data', parseData],
    ['action', parseAction],
    ['template', parseTemplateReference],
    ['section', parseSection],
    ['title', parseTitle],
    ['table', parseTable],
    ['summary', parseSummary],
    ['component', parseComponent],
    ['toolbar', parseToolbar],
    ['navigate', (context, line) => parseNavigate(context, line.content, line)],
    ['show', parseShow],
    ['on', parseScreenBehavior],
    ['uses', parseScreenUsesBehavior],
]);

const directives = [...directiveParsers.keys()];
const bodyDirectives = ['description', 'sketch', 'mockup', 'image', 'available', 'fits', 'contribute', 'outlet', 'file', ...directives];

export function parseDirective(context: ParserContext, line: SourceLine, screenBody = false): ScreenDirectiveSyntax | undefined {
    validateNonActionSubjectClause(context, line);
    const keyword = firstWord(line.content);
    const read = directiveParsers.get(keyword);
    if (read !== undefined) return read(context, line, screenBody);
    if (isCodeLine(context, line)) return parseCode(context, line);
    const expected = screenBody ? bodyDirectives : directives;
    context.error(DiagnosticCodes.UnknownScreenDirective, `Unexpected '${line.content}' in screen body - expected ${expected.join(', ')}${nameSuggestionSuffix(keyword, expected)}`, locationOf(line));
    context.skipBlock(line.indent);
    return undefined;
}

function parseScreenBehavior(context: ParserContext, line: SourceLine): ScreenDirectiveSyntax | undefined {
    const parsed = parseInlineBehavior(context, line);
    return parsed === null ? undefined : { kind: 'ScreenBehaviorSyntax', behavior: parsed.behavior, location: locationOf(line) };
}

function parseScreenUsesBehavior(context: ParserContext, line: SourceLine): ScreenDirectiveSyntax | undefined {
    const uses = parseUsesBehavior(context, line);
    return uses === null ? undefined : { kind: 'ScreenUsesBehaviorSyntax', uses, location: locationOf(line) };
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
        if (!isDataChild(child)) break;
        context.reader.takeSignificant();
        if (isAvailabilityLine(child)) addAvailabilityGate(context, child, available);
        else parseDataFilter(context, child, filters);
    }
    return {
        kind: 'ScreenDataSyntax', type: parseTypeRef(match[1], locationOf(line)), query: match[2], by: match[3] ?? null,
        ...nonEmptyField('available', available), ...nonEmptyField('filters', filters), location: locationOf(line),
    };
}

function isDataChild(line: SourceLine): boolean {
    return firstWord(line.content) === 'filter' || isAvailabilityLine(line);
}

function parseDataFilter(context: ParserContext, line: SourceLine, filters: ScreenDataFilterSyntax[]): void {
    const match = dataFilter.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidDataDirective, `Invalid data filter '${line.content}' - expected 'filter <argument> = <value>'`, locationOf(line));
        return;
    }
    const text = match[2];
    const location = locationOf(line);
    const valueLocation = { ...location, column: location.column + match.indices![2]![0] };
    const value = isDataFilterLiteralCandidate(text) ? parseLiteral(text, valueLocation, context) : undefined;
    filters.push({ kind: 'ScreenDataFilterSyntax', argument: match[1], value: value ?? { kind: 'RawExpressionSyntax', text, location: valueLocation }, location });
}

function isDataFilterLiteralCandidate(text: string): boolean {
    const startsQuoted = text.startsWith('"') || text.startsWith("'");
    return !startsQuoted || dataFilterString.test(text);
}

const subjectClauseGrammars = new Map<string, (content: string) => boolean>([
    ['data', content => data.test(content) || need.test(content)],
    ['navigate', content => navigate.test(content)],
    ['component', content => component.test(content)],
    ['title', content => title.test(content)],
]);

function validateNonActionSubjectClause(context: ParserContext, line: SourceLine): void {
    const test = subjectClauseGrammars.get(firstWord(line.content));
    // Expressions, code and open-ended template references belong to their own parsers.
    if (test !== undefined) parseSubjectClause(context, line, 'none', test);
}

function parseAction(context: ParserContext, line: SourceLine): ScreenActionSyntax | ScreenGuardedActionSyntax | undefined {
    const parsed = parseSubjectClause(context, line, 'action', content => action.test(content) || guardedAction.test(content));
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
    const text = line.content.substring('template'.length).trim();
    const { name, blueprint, version } = readTemplateReference(context, line, text);
    const slots: ScreenSlotSyntax[] = [];
    for (const child of childrenOf(context, line)) {
        if (!slot.test(child.content)) {
            context.error(DiagnosticCodes.InvalidScreenLayoutSlot, `Expected a slot name in template '${name}', got '${child.content}'`, locationOf(child));
            context.skipBlock(child.indent);
            continue;
        }
        slots.push({ kind: 'ScreenSlotSyntax', name: child.content, directives: parseDirectives(context, child, screenBody), location: locationOf(child) });
    }
    return { kind: 'ScreenTemplateReferenceSyntax', name, slots, ...optionalField('blueprint', blueprint ?? undefined), ...optionalField('version', version ?? undefined), location: locationOf(line) };
}

function readTemplateReference(context: ParserContext, line: SourceLine, name: string) {
    const plainReference = { name, blueprint: null, version: null };
    if (!startsBlueprintReference(name)) return plainReference;
    const reference = parseBlueprintReference(name);
    if (reference === undefined) {
        context.error(DiagnosticCodes.UnknownLayoutDirective, `Invalid template reference '${line.content}' - expected 'template <Name>' or 'template blueprint <Blueprint> <Name> [version "<range>"]'`, locationOf(line));
        return plainReference;
    }
    const { version } = reference;
    if (version !== null && !isValidTemplateVersionRange(version)) {
        context.error(DiagnosticCodes.InvalidTemplateVersionRange, `The template version range '${version}' is not one Scene understands - use '*', an exact version or a ^, ~, >=, >, <= or < range such as "^1.2"`, locationOf(line));
    }
    return reference;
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

interface TableBody {
    columns: ScreenColumnSyntax[];
    rowClick: ScreenNavigateSyntax | null;
    search?: ScreenTableSearchSyntax;
    behaviors: BehaviorSyntax[];
    usedBehaviors: UsesBehaviorSyntax[];
}

function parseTable(context: ParserContext, line: SourceLine): ScreenTableSyntax {
    const target = line.content.substring('table'.length).trim();
    const body: TableBody = { columns: [], rowClick: null, behaviors: [], usedBehaviors: [] };
    for (const child of childrenOf(context, line)) parseTableChild(context, child, body);
    return {
        kind: 'ScreenTableSyntax', target, columns: body.columns, rowClick: body.rowClick, ...optionalField('search', body.search),
        ...interactionAttachments(body.behaviors, body.usedBehaviors), location: locationOf(line),
    };
}

function parseTableChild(context: ParserContext, line: SourceLine, body: TableBody): void {
    const keyword = firstWord(line.content);
    if (keyword === 'search') {
        body.search = parseTableSearch(context, line, body.search);
        return;
    }
    const parsedColumn = column.exec(line.content);
    if (parsedColumn !== null) {
        body.columns.push({ kind: 'ScreenColumnSyntax', property: parsedColumn[1], label: operandText(parsedColumn, 2) ?? null, location: locationOf(line) });
        return;
    }
    const click = rowClick.exec(line.content);
    if (click !== null) body.rowClick = parseNavigate(context, click[1], line) ?? null;
    else if (keyword === 'on') addTableBehavior(context, line, body);
    else if (keyword === 'uses') addUsedBehavior(context, line, body.usedBehaviors);
    else context.error(DiagnosticCodes.UnknownTableDirective, `Unexpected '${line.content}' in table - expected 'search sets ...', 'column ...', 'on row-click navigate to ...', 'on <trigger>' or 'uses <Behavior>'`, locationOf(line));
}

function parseTableSearch(context: ParserContext, line: SourceLine, existing: ScreenTableSearchSyntax | undefined): ScreenTableSearchSyntax | undefined {
    if (existing !== undefined) {
        context.error(DiagnosticCodes.DuplicateTableSearch, "A table declares at most one 'search' binding", locationOf(line));
        return existing;
    }
    const binding = tableSearch.exec(line.content);
    if (binding === null) {
        context.error(DiagnosticCodes.UnknownTableDirective, 'Expected \'search sets <Query>.<filter> [label "<text>" or $strings.<key>]\'', locationOf(line));
        return undefined;
    }
    return { kind: 'ScreenTableSearchSyntax', query: binding[1], parameter: binding[2], label: operandText(binding, 3) ?? null, location: locationOf(line) };
}

function addTableBehavior(context: ParserContext, line: SourceLine, body: TableBody): void {
    const parsed = parseInlineBehavior(context, line);
    if (parsed !== null) body.behaviors.push(parsed.behavior);
}

function addUsedBehavior(context: ParserContext, line: SourceLine, behaviors: UsesBehaviorSyntax[]): void {
    const uses = parseUsesBehavior(context, line);
    if (uses !== null) behaviors.push(uses);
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

interface ComponentBody {
    context: ScreenComponentSyntax['context'];
    stableId: string | null;
    icon: string | null;
    properties: ComponentPropertySyntax[];
    exposes: ComponentExposedValueSyntax[];
    presentation: PresentationValueSyntax[];
    slots: ComponentSlotSyntax[];
    signalUses: ComponentSignalUse[];
    behaviors: BehaviorSyntax[];
    usedBehaviors: UsesBehaviorSyntax[];
    acceptsSignals: boolean;
}

const componentChildParsers = new Map<string, (context: ParserContext, line: SourceLine, body: ComponentBody) => void>([
    ['context', (context, line, body) => { body.context = parseUiContext(context, line); }],
    ['id', (context, line, body) => { body.stableId = parseStableId(context, line); }],
    ['property', (context, line, body) => parseComponentProperty(context, line, body.properties)],
    ['icon', (_context, line, body) => { body.icon = line.content.substring('icon'.length).trim(); }],
    ['presentation', (context, line, body) => parsePresentationValue(context, line, body.presentation)],
    ['exposes', (context, line, body) => parseExposedValue(context, line, body.exposes)],
    ['slot', (context, line, body) => addComponentSlot(context, line, body, line.content.substring('slot'.length).trim())],
    ['outlet', parseRemovedComponentOutlet],
    ['on', addComponentBehavior],
    ['uses', (context, line, body) => addUsedBehavior(context, line, body.usedBehaviors)],
]);

function parseComponent(context: ParserContext, line: SourceLine): ScreenComponentSyntax | undefined {
    const match = component.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.UnknownScreenDirective, `Invalid component directive '${line.content}' - expected 'component <Package.Component> <name>'`, locationOf(line));
        context.skipBlock(line.indent);
        return undefined;
    }
    const body: ComponentBody = {
        context: null, stableId: null, icon: null, properties: [], exposes: [], presentation: [], slots: [],
        signalUses: [], behaviors: [], usedBehaviors: [], acceptsSignals: match[1].split('.').length === 2,
    };
    for (const child of childrenOf(context, line)) parseComponentChild(context, child, body);
    const placed: ScreenComponentSyntax = {
        kind: 'ScreenComponentSyntax', component: match[1], name: match[2], stableId: body.stableId, context: body.context,
        properties: body.properties, exposes: body.exposes, presentation: body.presentation, icon: body.icon, slots: body.slots,
        ...interactionAttachments(body.behaviors, body.usedBehaviors), location: locationOf(line),
    };
    if (body.signalUses.length > 0) componentSignalUses.set(placed, body.signalUses);
    if (hasInteractions(body)) componentsWithInteractions.add(placed);
    return placed;
}

function hasInteractions(body: ComponentBody): boolean {
    return body.behaviors.length > 0 || body.usedBehaviors.length > 0;
}

function parseComponentChild(context: ParserContext, line: SourceLine, body: ComponentBody): void {
    const read = componentChildParsers.get(firstWord(line.content));
    if (read !== undefined) {
        read(context, line, body);
        return;
    }
    context.error(DiagnosticCodes.UnknownScreenDirective, `Unexpected '${line.content}' in component - expected context, id, property, icon, presentation, exposes, slot, on or uses`, locationOf(line));
    context.skipBlock(line.indent);
}

function addComponentSlot(context: ParserContext, line: SourceLine, body: ComponentBody, name: string): void {
    body.slots.push({ kind: 'ComponentSlotSyntax', name, directives: parseDirectives(context, line), location: locationOf(line) });
}

function parseRemovedComponentOutlet(context: ParserContext, line: SourceLine, body: ComponentBody): void {
    const renamed = line.content.substring('outlet'.length).trim();
    context.error(DiagnosticCodes.RemovedComponentOutlet, renamedForSlotsAndOutlets(`'outlet ${renamed}' in a component`, `slot ${renamed}`), locationOf(line));
    addComponentSlot(context, line, body, renamed);
}

function addComponentBehavior(context: ParserContext, line: SourceLine, body: ComponentBody): void {
    const parsed = parseInlineBehavior(context, line, body.acceptsSignals);
    if (parsed === null) return;
    body.signalUses.push(signalUseOf(parsed.lines));
    body.behaviors.push(parsed.behavior);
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

type ButtonOpening = { kind: HookOpening; slot?: string };

interface ButtonParts {
    title?: string;
    slice?: string;
    emphasis?: ToolbarEmphasis;
    icon?: string;
    runs?: string;
    for?: ScreenActionSubjectKind;
    opens?: ButtonOpening;
}

interface ButtonOperand {
    form: 'quoted' | 'localized' | 'bare' | 'slot';
    value: string;
}

interface ButtonPart<Key extends keyof ButtonParts = keyof ButtonParts> extends ButtonOperand {
    key: Key;
    end: number;
}

interface ButtonState {
    id: string;
    parts: ButtonParts;
    choices: PropertyChoiceSyntax[];
    authorize: AuthorizeSyntax | null;
    confirm?: string;
    enabledWhen?: ConditionSyntax | null;
    position?: OutletPositionSyntax;
}

const toolbarEmphases = new Map<string, ToolbarEmphasis>([['primary', 'Primary'], ['secondary', 'Secondary'], ['quiet', 'Quiet']]);
const toolbarSubjects = new Map<string, ScreenActionSubjectKind>([['item', 'Item'], ['screen', 'Screen']]);
const toolbarOpenings = new Map<string, HookOpening>([['dialog', 'Dialog'], ['drawer', 'Drawer']]);

function bareValue<T>(part: ButtonOperand, values: ReadonlyMap<string, T>): T | undefined {
    return part.form === 'bare' ? values.get(part.value) : undefined;
}

function parseButtonOpening(part: ButtonOperand): ButtonOpening | undefined {
    if (part.form === 'slot') return { kind: 'Slot', slot: part.value };
    const kind = bareValue(part, toolbarOpenings);
    return kind === undefined ? undefined : { kind };
}

type ButtonPartRule<T> = (part: ButtonOperand) => { value: T } | { invalid: string; expected: string };

function validateButtonPart<T>(read: (part: ButtonOperand) => T | undefined, invalid: (value: string) => string, expected: string): ButtonPartRule<T> {
    return part => {
        const value = read(part);
        return value === undefined ? { invalid: invalid(part.value), expected } : { value };
    };
}

const buttonPartRules: { [Key in keyof ButtonParts]-?: ButtonPartRule<NonNullable<ButtonParts[Key]>> } = {
    title: validateButtonPart(part => part.form === 'bare' ? undefined : part.value,
        value => `title '${value}'`, 'expected a quoted string or a $strings.<key> token'),
    slice: validateButtonPart(part => part.form === 'bare' && toolbarSlicePath.test(part.value) ? part.value : undefined,
        value => `slice '${value}'`, 'expected <Module>.<Feature>.<Slice>'),
    emphasis: validateButtonPart(part => bareValue(part, toolbarEmphases), value => `emphasis '${value}'`, 'expected primary, secondary or quiet'),
    icon: part => ({ value: part.value }),
    runs: validateButtonPart(part => part.form === 'bare' && builtInRuns.has(part.value) ? part.value : undefined,
        value => `runs '${value}'`, "a button runs one of the built-ins 'close', 'submit' or 'refresh'"),
    for: validateButtonPart(part => bareValue(part, toolbarSubjects), value => `'for ${value}'`, "a button acts 'for item' or 'for screen'"),
    opens: validateButtonPart(parseButtonOpening, value => `'opens ${value}'`, 'a button opens dialog, drawer or in slot <name>'),
};

// The longer 'opens in slot' form takes precedence over the ordinary 'opens' part.
function nextButtonPart(text: string, offset: number): ButtonPart | undefined {
    toolbarOpensSlot.lastIndex = offset;
    const slotMatch = toolbarOpensSlot.exec(text);
    if (slotMatch !== null) return { key: 'opens', form: 'slot', value: slotMatch[1], end: toolbarOpensSlot.lastIndex };
    toolbarButtonPart.lastIndex = offset;
    const match = toolbarButtonPart.exec(text);
    if (match === null) return undefined;
    const key = match[1] as keyof ButtonParts;
    return { key, ...buttonOperand(match), end: toolbarButtonPart.lastIndex };
}

function buttonOperand(match: RegExpExecArray): ButtonOperand {
    if (match[2] !== undefined) return { form: 'quoted', value: unescapeString(match[2]) };
    if (match[3] !== undefined) return { form: 'localized', value: match[3] };
    return { form: 'bare', value: match[4] };
}

function readButtonPart<Key extends keyof ButtonParts>(context: ParserContext, line: SourceLine, { id, parts }: ButtonState, part: ButtonPart<Key>): boolean {
    const { key } = part;
    if (parts[key] !== undefined) {
        context.error(DiagnosticCodes.InvalidToolbarButton, `Toolbar button '${id}' states '${key}' more than once`, locationOf(line));
        return true;
    }
    const result = buttonPartRules[key](part);
    if ('invalid' in result) {
        context.error(DiagnosticCodes.InvalidToolbarButton, `Invalid ${result.invalid} on toolbar button '${id}' - ${result.expected}`, locationOf(line));
        return false;
    }
    parts[key] = result.value as ButtonParts[Key];
    return true;
}

function parseButtonParts(context: ParserContext, line: SourceLine, button: ButtonState, text: string): void {
    let valid = true;
    for (let offset = 0; offset < text.length;) {
        const part = nextButtonPart(text, offset);
        if (part === undefined) {
            context.error(DiagnosticCodes.InvalidToolbarButton, `Invalid toolbar button '${line.content}' - unexpected '${text.substring(offset).trim()}'; expected ${toolbarButtonExpected}`, locationOf(line));
            return;
        }
        offset = part.end;
        if (!readButtonPart(context, line, button, part)) valid = false;
    }
    const { id, parts } = button;
    if (valid && parts.title === undefined) {
        context.error(DiagnosticCodes.InvalidToolbarButton, `Toolbar button '${id}' has no title - expected 'button ${id} title "<text>"'`, locationOf(line));
    }
}

function parseButtonRuns(context: ParserContext, line: SourceLine, { id, parts }: ButtonState): void {
    if (parts.runs !== undefined) {
        context.error(DiagnosticCodes.InvalidToolbarButton, `Toolbar button '${id}' runs the built-in '${parts.runs}' and its slice - a button runs one or the other`, locationOf(line));
        return;
    }
    if (parts.opens !== undefined) {
        const stated = parts.opens.kind === 'Runs' ? "states 'runs' more than once" : 'both runs and opens - a button that runs its slice opens nothing';
        context.error(DiagnosticCodes.InvalidToolbarButton, `Toolbar button '${id}' ${stated}`, locationOf(line));
        return;
    }
    parts.opens = { kind: 'Runs' };
}

function addButtonPosition(context: ParserContext, line: SourceLine, button: ButtonState): boolean {
    const position = parseOutletPosition(line);
    if (position === undefined) return false;
    if (button.position !== undefined) reportRepeatedPosition(context, line, button.id);
    button.position ??= position;
    return true;
}

function parseToolbarCondition(context: ParserContext, line: SourceLine, existing: ConditionSyntax | null | undefined): ConditionSyntax | null | undefined {
    if (existing !== undefined) return undefined;
    const match = enabledWhenPattern.exec(line.content);
    return match === null ? undefined : parseEnabledWhen(context, line, match[1]);
}

function readButtonConfirm(line: SourceLine, button: ButtonState): boolean {
    if (button.confirm !== undefined) return false;
    const match = confirmPattern.exec(line.content);
    if (match === null) return false;
    button.confirm = operandText(match, 1);
    return true;
}

function parseButtonChild(context: ParserContext, child: SourceLine, button: ButtonState): void {
    if (firstWord(child.content) === 'authorize' && button.authorize === null) {
        button.authorize = parseAuthorize(context, child);
        return;
    }
    if (child.content === 'runs') {
        parseButtonRuns(context, child, button);
        return;
    }
    const enabledWhen = parseToolbarCondition(context, child, button.enabledWhen);
    if (enabledWhen !== undefined) {
        button.enabledWhen = enabledWhen;
        return;
    }
    if (readButtonConfirm(child, button)) return;
    if (readPropertyChoice(context, child, button.choices, DiagnosticCodes.InvalidToolbarButton)) return;
    context.error(DiagnosticCodes.InvalidToolbarButton, `Unexpected '${child.content}' under toolbar button '${button.id}' - a button takes one 'runs', 'enabled when', 'confirm' and 'authorize' line, an outlet position and 'choose' lines, and nothing else`, locationOf(child));
    context.skipBlock(child.indent);
}

// A button is one line; the C# compiler checks what it names (PLAY0761-PLAY0765), this one reads its grammar.
export function parseToolbarButton(context: ParserContext, line: SourceLine, allowPosition = false): ToolbarButtonSyntax | undefined {
    const head = toolbarButton.exec(line.content);
    if (head === null) {
        context.error(DiagnosticCodes.InvalidToolbarButton, `Invalid toolbar button '${line.content}' - expected ${toolbarButtonExpected}`, locationOf(line));
        context.skipBlock(line.indent);
        return undefined;
    }
    const button: ButtonState = { id: operandText(head, 1), parts: {}, choices: [], authorize: null };
    parseButtonParts(context, line, button, head[3] ?? '');
    for (const child of childrenOf(context, line)) {
        if (allowPosition && addButtonPosition(context, child, button)) continue;
        parseButtonChild(context, child, button);
    }
    const { id, parts, choices } = button;
    const opensCommand = parts.slice !== undefined && parts.runs === undefined && parts.opens?.kind !== 'Runs';
    if (!opensCommand) {
        for (const choice of choices) {
            context.error(DiagnosticCodes.InvalidToolbarButton, `Toolbar button '${id}' must open a command slice to choose '${choice.property}'`, choice.location);
        }
    }
    return {
        ...optionalField('choices', opensCommand && choices.length > 0 ? choices : undefined),
        kind: 'ToolbarButtonSyntax', id, title: parts.title ?? '',
        ...optionalField('slice', parts.slice), ...optionalField('emphasis', parts.emphasis), ...optionalField('icon', parts.icon),
        ...optionalField('authorize', button.authorize ?? undefined), ...optionalField('confirm', button.confirm),
        ...optionalField('runs', parts.runs), ...optionalField('subject', parts.for), ...optionalField('opens', parts.opens?.kind),
        ...optionalField('opensSlot', parts.opens?.slot), ...optionalField('enabledWhen', button.enabledWhen ?? undefined),
        ...optionalField('position', button.position), location: locationOf(line),
    };
}

const toolbarItemKinds: Record<string, ToolbarItemKind> = { action: 'Action', navigate: 'Navigate', dialog: 'Dialog', 'dialog screen': 'ScreenDialog' };

interface ToolbarItemBody {
    label: string | null;
    icon: string | null;
    confirm?: string;
    enabledWhen?: ConditionSyntax | null;
    parameters: ScreenNavigationParameterSyntax[];
    presentation: PresentationValueSyntax[];
}

function parseToolbarItem(context: ParserContext, line: SourceLine): ToolbarItemSyntax | undefined {
    const subjectKind = /^item\s+\S+\s+action\s/u.test(line.content) ? 'action' : 'selection';
    const parsed = parseSubjectClause(context, line, subjectKind, content => toolbarItem.test(content));
    const match = toolbarItem.exec(parsed.header);
    if (match === null) {
        context.error(DiagnosticCodes.UnknownScreenDirective, `Invalid toolbar item '${line.content}' - expected 'item <name> action <Command>', 'item <name> navigate to <Screen>', 'item <name> dialog <DialogTemplate>', 'item <name> dialog screen <Screen>' or 'button <id> title "<text>" slice <Slice>'`, locationOf(line));
        context.skipBlock(line.indent);
        return undefined;
    }
    const choices: PropertyChoiceSyntax[] = [];
    const body: ToolbarItemBody = { label: parsed.label ?? null, icon: null, parameters: [], presentation: [] };
    for (const child of childrenOf(context, line)) {
        if (!readPropertyChoice(context, child, choices, DiagnosticCodes.UnknownScreenDirective, match[2] === 'action')) parseToolbarItemChild(context, child, body);
    }
    return {
        kind: 'ToolbarItemSyntax', name: match[1], syntaxKind: toolbarItemKinds[match[2].replace(/\s+/gu, ' ')], target: match[3], label: body.label, icon: body.icon,
        ...optionalField('subject', parsed.subject), ...optionalField('confirm', body.confirm), parameters: body.parameters, presentation: body.presentation,
        ...optionalField('enabledWhen', body.enabledWhen ?? undefined), ...optionalField('choices', choices.length > 0 ? choices : undefined), location: locationOf(line),
    };
}

export const propertyChoiceClause = 'choose <input> from query <Query> show <field>';
export const propertyChoicePattern = /^\s*choose\s+([A-Za-z_]\w*)\s+from\s+query\s+([A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)\s+show\s+([A-Za-z_]\w*)\s*$/du;

function readPropertyChoice(context: ParserContext, line: SourceLine, choices: PropertyChoiceSyntax[], code: string, allowed = true): boolean {
    if (firstWord(line.content) !== 'choose') return false;
    const choice = propertyChoicePattern.exec(line.content);
    const location = locationOf(line);
    if (!allowed) context.error(code, 'Only a command action item can choose an input', location);
    else if (choice === null) context.error(code, `Invalid choice '${line.content}' - expected '${propertyChoiceClause}'`, location);
    else if (choices.some(entry => entry.property === choice[1])) context.error(code, `Input '${choice[1]}' is already chosen on this host`, location);
    else choices.push({ kind: 'PropertyChoiceSyntax', property: choice[1], query: choice[2], show: choice[3], location });
    context.skipBlock(line.indent);
    return true;
}

function parseToolbarItemChild(context: ParserContext, line: SourceLine, body: ToolbarItemBody): void {
    const labelMatch = label.exec(line.content);
    if (labelMatch !== null) {
        body.label = operandText(labelMatch, 1);
        return;
    }
    const confirmMatch = confirmPattern.exec(line.content);
    if (confirmMatch !== null) {
        body.confirm = operandText(confirmMatch, 1);
        return;
    }
    const enabledWhen = parseToolbarCondition(context, line, body.enabledWhen);
    if (enabledWhen !== undefined) {
        body.enabledWhen = enabledWhen;
        return;
    }
    if (readNavigationParameter(context, line, body.parameters)) return;
    if (firstWord(line.content) === 'icon') {
        body.icon = line.content.substring('icon'.length).trim();
        return;
    }
    parsePresentationValue(context, line, body.presentation);
}

function readNavigationParameter(context: ParserContext, line: SourceLine, parameters: ScreenNavigationParameterSyntax[]): boolean {
    const match = parameter.exec(line.content);
    if (match === null) return false;
    parameters.push({ kind: 'ScreenNavigationParameterSyntax', name: match[1], binding: parseFromClauseOn(context, match[2], line), location: locationOf(line) });
    return true;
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
