// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { SyntaxNode } from './SyntaxNode';
import { AuthorizeSyntax, PolicyRequirementSyntax } from './Authorization';
import { InvalidSyntaxJson } from './InvalidSyntaxJson';
import { isExactNumberToken, parseExactNumber } from './ExactNumber';
import { validateSyntaxInvariants } from './SyntaxInvariants';
import { syntaxMemberNames, validateClosedSyntaxMembers, validateSyntaxMembers } from './SyntaxMemberContracts';
import { ValidationRuleSyntax } from './Commands';
import { isLegacyOmittedMember } from './LegacyWireProjection';
import { legacySourceOptions, validatedSourceOptions } from './SourceOptions';

// Returned record objects have null prototypes.
export type SyntaxJsonValue = string | number | boolean | null | SyntaxJsonValue[] | { [member: string]: SyntaxJsonValue };

const isNode = (value: unknown): value is SyntaxNode =>
    typeof value === 'object' && value !== null && typeof (value as { kind?: unknown }).kind === 'string';
const isObject = (value: unknown): value is object => typeof value === 'object' && value !== null;
const omitted = new Set(['kind', 'location', 'targetLocation', 'referenceLocation', 'referenceLength', 'nameWasEscaped', 'declaredTriggers', 'designProfiles', 'directiveLocations', 'fitsSlotLocation']);
const skippedNumberMembers = new Set(['location', 'targetLocation', 'usesLocation']);
const sourceRoots = new Set(['ApplicationSyntax', 'ProjectionSyntax', 'CaptureSyntax', 'SpecificationSyntax']);

// The canonical JSON form of a syntax tree, the same form the C# SyntaxJson writes: 'kind' first, then the
// members in ordinal order, with source locations left out. Because a node only carries the members this
// compiler models, the result is the C# form narrowed to those members.
export function toSyntaxJson(node: SyntaxNode): SyntaxJsonValue {
    const detached = snapshot(node);
    validateNumbers(detached, 'legacy', 0);
    return write(detached);
}

// The enriched internal tree written completely, Legacy members included. Not a wire form: it exists so the
// walker and other tree consumers can be held to every node the parser builds.
export function toCompleteSyntaxJson(node: SyntaxNode): SyntaxJsonValue {
    const detached = snapshot(node);
    validateNumbers(detached, 'legacy', 0);
    return write(detached, 'legacy', true);
}

// Read caller-owned properties only once, before validation. Both validation and projection see the same
// detached data; accessors, proxies and shared references cannot change it between passes.
function snapshot(value: unknown): unknown {
    const copies = new WeakMap<object, unknown>();
    const pending: (() => void)[] = [];
    // Schedule depth-first reads without consuming the call stack, including for ignored metadata.
    function detach(value: unknown): unknown {
        if (!isObject(value)) return value;
        if (copies.has(value)) return copies.get(value);
        return Array.isArray(value) ? detachArray(value) : detachObject(value);
    }
    function detachArray(value: unknown[]): unknown {
        const items = dataArray<unknown>();
        copies.set(value, items);
        const length = value.length;
        for (let index = length - 1; index >= 0; index--) pending.push(() => {
            items[index] = detach(Object.hasOwn(value, index) ? value[index] : undefined);
        });
        return items;
    }
    function detachObject(value: object): unknown {
        const copy = Object.create(null) as Record<string, unknown>;
        copies.set(value, copy);
        const names = Object.keys(value);
        // Node identity also accepts inherited, hidden and class-getter kinds; read it just once.
        if (!names.includes('kind') && 'kind' in value) names.unshift('kind');
        for (let index = names.length - 1; index >= 0; index--) pending.push(() => {
            const name = names[index];
            const member = (value as Record<string, unknown>)[name];
            if (name === 'sourceOptions') pending.push(() => preserveRejectedSourceOptions(copy, name, member));
            copy[name] = detach(member);
        });
        return copy;
    }
    const detached = detach(value);
    while (pending.length > 0) pending.pop()!();
    return detached;
}

// Source option contracts also reject exotic prototypes and hidden/symbol members. Preserve
// that rejected shape as data rather than sanitizing it into an apparently valid option record.
function preserveRejectedSourceOptions(copy: Record<string, unknown>, name: string, member: unknown): void {
    if (isObject(member) && hasExoticShape(member)) {
        copy[name] = Object.assign(Object.create(null), { numericMode: 'invalid' });
    }
}

function hasExoticShape(member: object): boolean {
    return (Object.getPrototypeOf(member) !== Object.prototype && Object.getPrototypeOf(member) !== null) || Reflect.ownKeys(member).length !== Object.keys(member).length;
}

function dataArray<T>(): T[] {
    const items: T[] = [];
    // JSON.stringify consults inherited toJSON even on plain arrays. Shadow that hook without changing
    // their indexed JSON bytes or normal Array prototype (including for existing tree consumers).
    Object.defineProperty(items, 'toJSON', { value: undefined });
    return items;
}

// Members omitted from the wire form when null (or undefined), by node kind.
const omittedWhenNull: Record<string, readonly string[]> = {
    ApplicationSyntax: ['identity', 'reactionProductionMode', 'commandReadMode', 'timeZone', 'defaultLocale', 'platform', 'context', 'agents'],
    CommandSyntax: ['calendar'],
    QuerySyntax: ['calendar'],
    ComparisonConditionSyntax: ['leftExpression'],
    EventSyntax: ['origin'],
    ImportSyntax: ['origin'],
    SliceSyntax: ['direction'],
    ReactionSyntax: ['from'],
    ReducerSyntax: ['from'],
    RemoveWithSyntax: ['partsKey'],
    ReadModelSyntax: ['sink'],
    GraphSyntax: ['sink'],
    GraphFromSyntax: ['forEach'],
    GraphRemoveSyntax: ['forEach'],
    ChildrenSyntax: ['ordering'],
    ProducesSyntax: ['stream'],
    ConceptAttributeSyntax: ['scope', 'specialCategory'],
    ConceptSyntax: ['description', 'valueNumbers', 'generation'],
    GenerationSyntax: ['file', 'code'],
    PolicySyntax: ['description'],
    PolicyReferenceSyntax: ['mappings'],
    IntervalConstraintSyntax: ['bufferBefore', 'bufferAfter', 'description'],
    FileConstraintSyntax: ['bufferBefore', 'bufferAfter', 'description'],
    UniqueEventConstraintSyntax: ['bufferBefore', 'bufferAfter', 'description'],
    UniquePropertyConstraintSyntax: ['bufferBefore', 'bufferAfter', 'description'],
    ProjectionSyntax: ['description'],
    ScreenSyntax: ['description'],
    ScreenActionSyntax: ['subject'],
    ScreenGuardedActionSyntax: ['subject'],
    ToolbarItemSyntax: ['subject'],
    FormSyntax: ['description'],
    SpecificationSyntax: ['description', 'whenRedelivered', 'givenTimeZone'],
    SpecificationErrorSyntax: ['caseValue'],
    SpecificationExampleSyntax: ['stream', 'noStream'],
    SpecificationRedeliverySyntax: ['stream', 'noStream'],
    WorkflowNodeSyntax: ['file', 'code', 'via'],
    StateEntrySyntax: ['file', 'code'],
    // Native SyntaxJsonWriter and CompositionDefaults omit these additive defaults in every mode.
    InteractionBindingSyntax: ['otherwise'],
    LayoutSyntax: ['scopes', 'sliceKinds', 'outlets'],
    ScreenTemplateSyntax: ['displayName', 'description', 'scopes', 'sliceKinds', 'content', 'outlets'],
    DialogTemplateSyntax: ['displayName', 'description', 'scopes', 'sliceKinds', 'content', 'outlets'],
    SlotSyntax: ['role', 'routedBy']
};

// Members omitted from the wire form when empty arrays, by node kind.
const omittedWhenEmpty: Record<string, readonly string[]> = {
    ScreenActionSyntax: ['inputs', 'presentation', 'available'],
    ScreenDataSyntax: ['available'],
    ModuleSyntax: ['dependsOn'],
    FeatureSyntax: ['dependsOn'],
    SpecificationSyntax: ['parameters', 'cases', 'givenGraphs', 'thenGraphs', 'givenAbilityAnswers'],
    SpecificationEventSyntax: ['tags'],
    SliceSyntax: ['graphs', 'graphProjections', 'graphQueries'],
    GraphQuerySyntax: ['collects'],
    InvokesSyntax: ['onRefused', 'branches'],
    OperationPhaseSyntax: ['invocations'],
    WorkflowNodeSyntax: ['mappings', 'returns'],
    StateEntrySyntax: ['mappings'],
    ApplicationSyntax: ['sinks'],
    SystemSyntax: ['abilities'],
    InteractionBindingSyntax: ['alternatives'],
    LayoutSyntax: ['scopes', 'sliceKinds', 'outlets', 'behaviors', 'usedBehaviors'],
    ScreenTemplateSyntax: ['scopes', 'sliceKinds', 'content', 'outlets', 'behaviors', 'usedBehaviors'],
    DialogTemplateSyntax: ['scopes', 'sliceKinds', 'content', 'outlets', 'behaviors', 'usedBehaviors']
};

// Members omitted when they hold their default value, by node kind.
const omittedWhenDefault: Record<string, Record<string, unknown>> = {
    EventSyntax: { visibility: 'Private' },
    ImportSyntax: { visibility: 'Private' },
    ConceptAttributeSyntax: { criminal: false },
    PropertySyntax: { isSubject: false },
    ReadModelSyntax: { isPassive: false },
    FromSyntax: { updateOnly: false },
    AllSyntax: { includeUnmatchedJoins: false },
    SpecificationSyntax: { thenNoEvents: false },
    LayoutSyntax: { restrictsScopes: false },
    ScreenTemplateSyntax: { restrictsScopes: false },
    DialogTemplateSyntax: { restrictsScopes: false },
    SlotSyntax: { routed: false, primary: false, optional: false }
};

// The composition members the C# writer leaves out while they hold their default (CompositionDefaults.cs).
type Absent = 'null' | 'false' | 'empty';
const outletItemMembers: Record<string, Absent> = { isDefault: 'false', position: 'null' };
const templateMembers: Record<string, Absent> = { restrictsScopes: 'false', scopes: 'empty', sliceKinds: 'empty', content: 'empty', displayName: 'null', description: 'null', outlets: 'empty' };
const omittedWhenAbsent: Record<string, Record<string, Absent>> = {
    ScreenSyntax: { contributions: 'empty', outlets: 'empty', fits: 'empty', visuals: 'empty' },
    ScreenNavigateSyntax: { slot: 'null' },
    SlotSyntax: { role: 'null', routed: 'false', routedBy: 'null', primary: 'false', optional: 'false' },
    ContributionSyntax: { id: 'null', icon: 'null', presentation: 'null', group: 'null', items: 'empty', destination: 'null' },
    LayoutSyntax: { restrictsScopes: 'false', scopes: 'empty', sliceKinds: 'empty', outlets: 'empty' },
    TemplateAssignmentSyntax: { blueprint: 'null', version: 'null' },
    ScreenTemplateReferenceSyntax: { blueprint: 'null', version: 'null' },
    ModuleSyntax: { outlets: 'empty', screens: 'empty' },
    FeatureSyntax: { outlets: 'empty', screens: 'empty' },
    ToolbarItemSyntax: { confirm: 'null', enabledWhen: 'null', choices: 'empty' },
    ScreenToolbarSyntax: { buttons: 'empty' },
    ToolbarButtonSyntax: { ...outletItemMembers, slice: 'null', emphasis: 'null', icon: 'null', authorize: 'null', confirm: 'null', runs: 'null', subject: 'null', opens: 'null', opensSlot: 'null', enabledWhen: 'null', choices: 'empty' },
    OutletSyntax: { subject: 'null', slot: 'null', hides: 'empty', logo: 'null' },
    OutletGroupSyntax: { ...outletItemMembers, icon: 'null' },
    OutletFilterSyntax: { ...outletItemMembers, query: 'null', parameter: 'null' },
    OutletTabSyntax: { ...outletItemMembers, shows: 'null' },
    OutletStatSyntax: { ...outletItemMembers, query: 'null', field: 'null' },
    NavigationItemSyntax: { ...outletItemMembers, icon: 'null', target: 'null', slot: 'null', children: 'empty' },
    ScreenTemplateSyntax: templateMembers,
    DialogTemplateSyntax: templateMembers,
    ArrangementContainerSyntax: { columns: 'null', rows: 'null', grow: 'null', span: 'null' },
    ArrangementSlotSyntax: { growFactor: 'null' }
};

function isAbsentOmitted(kind: string, member: string, value: unknown): boolean {
    const absent = ownEntry(omittedWhenAbsent, kind);
    const when = absent !== undefined && Object.hasOwn(absent, member) ? absent[member] : undefined;
    if (when === undefined) return false;
    if (when === 'false') return value === false;
    return value == null || (when === 'empty' && isEmptyArray(value));
}

const ownEntry = <T>(table: Record<string, T>, kind: string): T | undefined => Object.hasOwn(table, kind) ? table[kind] : undefined;
const isEmptyArray = (value: unknown): boolean => Array.isArray(value) && value.length === 0;

function isNullOmitted(kind: string, member: string, value: unknown): boolean {
    if (value != null) return false;
    return ownEntry(omittedWhenNull, kind)?.includes(member) === true
        || member === 'inlineProperty'
        || (member === 'documentation' && kind !== 'EventSyntax');
}

function isEmptyOmitted(kind: string, member: string, value: unknown): boolean {
    if (!isEmptyArray(value)) return false;
    return ownEntry(omittedWhenEmpty, kind)?.includes(member) === true || member === 'examples' || member === 'purposes';
}

function isDefaultOmitted(kind: string, member: string, value: unknown): boolean {
    if (member === 'sourceOptions') return (value as { numericMode?: string } | undefined)?.numericMode === 'legacy';
    const defaults = ownEntry(omittedWhenDefault, kind);
    return defaults !== undefined && Object.hasOwn(defaults, member) && value === defaults[member];
}

function isOmittedByDefault(kind: string, member: string, value: unknown): boolean {
    return isNullOmitted(kind, member, value) || isEmptyOmitted(kind, member, value) || isDefaultOmitted(kind, member, value) || isAbsentOmitted(kind, member, value);
}

function write(value: unknown, owningMode = 'legacy', complete = false): SyntaxJsonValue {
    if (Array.isArray(value)) return writeArray(value, owningMode, complete);
    if (isNode(value)) return writeNode(value, owningMode, complete);
    if (value === undefined) return null;
    if (!isObject(value)) return value as SyntaxJsonValue;
    return writeRecord(value as Record<string, unknown>, owningMode, complete);
}

function writeArray(value: unknown[], owningMode: string, complete: boolean): SyntaxJsonValue {
    // A fresh plain array: never map (Symbol.species) or serialize through a caller-supplied hook.
    const items = dataArray<SyntaxJsonValue>();
    for (let index = 0; index < value.length; index++) items.push(write(value[index], owningMode, complete));
    return items;
}

function validateClosedImplementationShapes(value: SyntaxNode): void {
    // #307 shapes are closed in both modes, before any projection can hide unknown members.
    if (value.kind === 'ImplementationSyntax' || value.kind === 'ImplementationHintSyntax') validateClosedSyntaxMembers(value, omitted);
    if (value.kind !== 'ValidationRuleSyntax') return;
    const rule = value as ValidationRuleSyntax;
    if (rule.implementation == null) return;
    if (rule.file != null) validateClosedSyntaxMembers(rule.file, omitted);
    if (rule.code != null) validateClosedSyntaxMembers(rule.code, omitted);
}

function referenceMappingCounts(requirement: PolicyRequirementSyntax): number[] {
    if (requirement.kind === 'PolicyReferenceSyntax') return requirement.mappings == null ? [] : [requirement.mappings.length];
    return referenceMappingCounts(requirement.left).concat(referenceMappingCounts(requirement.right));
}

function withoutReferenceMappings(requirement: PolicyRequirementSyntax): PolicyRequirementSyntax {
    if (requirement.kind === 'PolicyReferenceSyntax') {
        const reference = { ...requirement };
        delete reference.mappings;
        return reference;
    }
    return { ...requirement, left: withoutReferenceMappings(requirement.left), right: withoutReferenceMappings(requirement.right) };
}

function gateForWire(gate: AuthorizeSyntax): AuthorizeSyntax {
    const requirement = gate.requirement;
    if (requirement.kind === 'PolicyReferenceSyntax') {
        // The flat member carries the complete mapping list for a single reference.
        return requirement.mappings == null ? gate : { ...gate, mappings: requirement.mappings, requirement: withoutReferenceMappings(requirement) };
    }
    if ((gate.mappings?.length ?? 0) > 0) return gate;
    const counts = referenceMappingCounts(requirement);
    return counts.length > 0 && counts.every(count => count === 0) ? { ...gate, requirement: withoutReferenceMappings(requirement) } : gate;
}

function structuralMembers(value: SyntaxNode, complete: boolean): Record<string, unknown> {
    const node = !complete && value.kind === 'AuthorizeSyntax' ? gateForWire(value as AuthorizeSyntax) : value;
    const structural = { ...node } as unknown as Record<string, unknown>;
    if (value.kind === 'ApplicationSyntax' && structural.eventSources === undefined) structural.eventSources = [];
    if (value.kind === 'CommandSyntax' && structural.stream === undefined) structural.stream = null;
    if (value.kind === 'CommandSyntax' && structural.streamCandidates === undefined) structural.streamCandidates = [];
    return structural;
}

function projectedMemberNames(value: SyntaxNode, structural: Record<string, unknown>, owningMode: string, complete: boolean): string[] {
    const known = owningMode === 'exact' ? syntaxMemberNames(value.kind) : undefined;
    const isProjected = (member: string) =>
        (known === undefined || known.has(member)) && !isHiddenByLegacy(value, member, owningMode, complete) && !isAlwaysOmitted(value, member);
    return Object.keys(structural).filter(isProjected).sort(ordinal);
}

function isHiddenByLegacy(value: SyntaxNode, member: string, owningMode: string, complete: boolean): boolean {
    return owningMode === 'legacy' && !complete && isLegacyOmittedMember(value, member);
}

function isAlwaysOmitted(value: SyntaxNode, member: string): boolean {
    return omitted.has(member) || (value.kind === 'OperationSyntax' && member === 'usesLocation');
}

function omitsPossibleEvents(kind: string, member: string, value: unknown): boolean {
    if (kind !== 'HandlerSyntax' || member !== 'possibleEvents') return false;
    return value == null || (value as { events: unknown[] }).events.length === 0;
}

function writeNode(value: SyntaxNode, owningMode: string, complete: boolean): SyntaxJsonValue {
    if (sourceRoots.has(value.kind)) owningMode = validatedSourceOptions((value as unknown as { sourceOptions?: unknown }).sourceOptions ?? legacySourceOptions).numericMode;
    validateSyntaxInvariants(value);
    validateClosedImplementationShapes(value);
    const result = Object.create(null) as Record<string, SyntaxJsonValue>;
    result.kind = value.kind;
    const structural = structuralMembers(value, complete);
    for (const member of projectedMemberNames(value, structural, owningMode, complete)) {
        const memberValue = structural[member];
        if (isOmittedByDefault(value.kind, member, memberValue)) continue;
        if (omitsPossibleEvents(value.kind, member, memberValue)) continue;
        result[member] = write(memberValue, owningMode, complete);
    }
    return result;
}

function writeRecord(record: Record<string, unknown>, owningMode: string, complete: boolean): SyntaxJsonValue {
    // The ordered ExactNumber form, whatever the input key order; other objects are copied without any toJSON hook.
    const copy = Object.create(null) as Record<string, SyntaxJsonValue>;
    if (record.literalType === 'ExactNumber') {
        copy.literalType = 'ExactNumber';
        copy.value = record.value as string;
        return copy;
    }
    for (const name of Object.keys(record)) if (name !== 'toJSON' && record[name] !== undefined) copy[name] = write(record[name], owningMode, complete);
    return copy;
}

function validateNumbers(value: unknown, owningMode: string, depth: number, isIdentityKey = false): void {
    assertSupportedDepth(owningMode, depth);
    if (Array.isArray(value)) {
        for (let index = 0; index < value.length; index++) validateNumbers(value[index], owningMode, depth + 1);
        return;
    }
    if (!isObject(value)) return;
    validateNodeNumbers(value as Record<string, unknown>, owningMode, depth, isIdentityKey);
}

function validateNodeNumbers(node: Record<string, unknown>, owningMode: string, depth: number, isIdentityKey: boolean): void {
    owningMode = resolveNumericMode(node, owningMode, depth);
    assertCompleteSourceRoot(node, owningMode, depth);
    if (owningMode === 'exact' && isNode(node)) validateSyntaxMembers(node);
    validateRawNumericText(node, owningMode);
    if (node.kind === 'LiteralExpressionSyntax' && Object.hasOwn(node, 'value')) validateLiteralValue(node.value, owningMode, isIdentityKey);
    validateNumberMembers(node, owningMode, depth);
}

function assertSupportedDepth(owningMode: string, depth: number): void {
    if (depth > 96 && owningMode === 'exact') throw new InvalidSyntaxJson('Syntax nesting exceeds the supported depth of 96.');
}

function assertCompleteSourceRoot(node: Record<string, unknown>, owningMode: string, depth: number): void {
    if (isIncompleteExactRoot(node, owningMode, depth)) throw new InvalidSyntaxJson('Exact syntax requires a complete source root.');
}

function isIncompleteExactRoot(node: Record<string, unknown>, owningMode: string, depth: number): boolean {
    return depth === 0 && owningMode === 'exact' && !sourceRoots.has(node.kind as string);
}

function resolveNumericMode(node: Record<string, unknown>, owningMode: string, depth: number): string {
    if (!sourceRoots.has(node.kind as string) && !Object.hasOwn(node, 'sourceOptions')) return owningMode;
    // Omission is Legacy on every complete source root, never inheritance from its container.
    const options = Object.hasOwn(node, 'sourceOptions') ? validatedSourceOptions(node.sourceOptions) : legacySourceOptions;
    if (depth > 0 && owningMode !== options.numericMode) throw new InvalidSyntaxJson('Conflicting source numeric options.');
    return options.numericMode;
}

function validateRawNumericText(node: Record<string, unknown>, owningMode: string): void {
    if (node.kind !== 'RawExpressionSyntax' || owningMode !== 'exact') return;
    if (typeof node.text === 'string' && isExactNumberToken(node.text)) throw new InvalidSyntaxJson('An exact numeric operand must be an explicit ExactNumber, not opaque numeric text.');
}

function isUnsupportedExactPrimitive(value: unknown): boolean {
    return typeof value === 'number' || (value !== null && !['string', 'boolean', 'object'].includes(typeof value));
}

function validateLiteralValue(value: unknown, owningMode: string, isIdentityKey: boolean): void {
    if (owningMode === 'exact' && isUnsupportedExactPrimitive(value)) throw new InvalidSyntaxJson('Exact source requires supported primitive values or an explicit ExactNumber literal.');
    if (!isObject(value)) return;
    validateObjectLiteral(value as { literalType?: unknown; value?: unknown }, owningMode, isIdentityKey);
}

function validateObjectLiteral(literal: { literalType?: unknown; value?: unknown }, owningMode: string, isIdentityKey: boolean): void {
    if (literal.literalType === 'ExactNumber') validateExactNumberLiteral(literal, isIdentityKey ? 'exact' : owningMode);
    else if (owningMode === 'exact') throw new InvalidSyntaxJson('Exact source refuses old or plain object literal insertion.');
}

function isWellFormedExactNumber(literal: { value?: unknown }): boolean {
    return typeof literal.value === 'string' && parseExactNumber(literal.value)?.value === literal.value && Object.keys(literal).length === 2;
}

function validateExactNumberLiteral(literal: { value?: unknown }, owningMode: string): void {
    if (owningMode !== 'exact' || !isWellFormedExactNumber(literal)) throw new InvalidSyntaxJson('Malformed or incompatible ExactNumber literal.');
}

function validateNumberMembers(node: Record<string, unknown>, owningMode: string, depth: number): void {
    const known = owningMode === 'exact' && isNode(node) ? syntaxMemberNames(node.kind) : undefined;
    for (const [name, member] of Object.entries(node)) {
        if (isTraversedMember(known, name, member)) validateNumbers(member, owningMode, depth + 1, node.kind === 'QueryIdentitySourceSyntax' && name === 'by');
    }
}

function isTraversedMember(known: ReadonlySet<string> | undefined, name: string, member: unknown): boolean {
    return (known === undefined || known.has(name) || (isNode(member) && sourceRoots.has(member.kind))) && !skippedNumberMembers.has(name);
}

function ordinal(left: string, right: string): number {
    return left < right ? -1 : left > right ? 1 : 0;
}
