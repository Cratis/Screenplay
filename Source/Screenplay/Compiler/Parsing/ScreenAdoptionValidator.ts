// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { nameSuggestionSuffix } from '../Diagnostics/NameSuggestions';
import type { PropertySyntax, TypeRefSyntax } from '../Syntax/Declarations';
import type { ScreenDataSyntax, ScreenDirectiveSyntax, ScreenNeedSyntax, ScreenSyntax } from '../Syntax/Screens';
import type { ScreenProvisionSyntax, UsesScreenSyntax } from '../Syntax/Shapes';
import type { QuerySyntax } from '../Syntax/Queries';
import type { SliceSyntax } from '../Syntax/Structure';
import type { ParserContext } from './ParserContext';
import { projectionShapes } from './ProjectionShapes';
import { computedResultProperty } from './QueryComputedFieldValidator';
import { queryToneFields } from './QueryToneValidator';
import type { RefusalDeclarations } from './RefusalDeclarations';
import { referenceDirectives, resolveScreen, ScopedScreen } from './ScopedScreens';
import { primitiveTypeNamesIn } from './PrimitiveNames';

type Need = ScreenNeedSyntax & { readonly name: string };
const queriesOf = (slice: SliceSyntax) => slice.queries;

export function validateScreenAdoptions(declarations: RefusalDeclarations, screens: readonly ScopedScreen[], context: ParserContext): void {
    validateDeclarations(declarations, screens, context);
    if (screens.length === 0) return;
    const adopted = new Set<ScreenSyntax>();
    const provisions = new ProvisionValidator(declarations, context);
    for (const { slice, scope } of declarations.slices) {
        for (const screen of checkAdoptions(slice, scope, screens, provisions, context)) adopted.add(screen);
    }
    for (const { screen, inSlice } of screens) {
        if (!inSlice && !adopted.has(screen)) {
            context.information(DiagnosticCodes.DesignOnlyScreen, `Screen '${screen.name}' is not adopted by any slice - it is design-only until a slice adds 'uses screen ${screen.name}'`, screen.location);
        }
    }
}

function validateDeclarations(declarations: RefusalDeclarations, screens: readonly ScopedScreen[], context: ParserContext): void {
    for (const shape of duplicates(declarations.application.shapes ?? [], shape => shape.name)) {
        context.error(DiagnosticCodes.DuplicateShape, `Duplicate shape '${shape.name}' - a shape is declared once`, shape.location);
    }
    for (const { screen } of duplicates(screens.filter(entry => !entry.inSlice), entry => `${entry.scope.join('.')}:${entry.screen.name}`)) {
        context.error(DiagnosticCodes.DuplicateScreen, `Duplicate screen '${screen.name}' - a screen is declared once in a scope`, screen.location);
    }
    for (const { screen } of screens) {
        for (const need of duplicates(needsOf(screen), need => need.name)) {
            context.error(DiagnosticCodes.DuplicateScreenNeed, `Screen '${screen.name}' needs '${need.name}' more than once - tell the needs apart with 'data ${need.type.name}[] as <alias>'`, need.location);
        }
    }
}

function checkAdoptions(slice: SliceSyntax, scope: readonly string[], screens: readonly ScopedScreen[], provisions: ProvisionValidator, context: ParserContext): Iterable<ScreenSyntax> {
    const adoptions = new Map(slice.screens.map(screen => [screen, screen.location]));
    const provided = new Map<ScreenSyntax, Set<string>>();
    for (const adoption of slice.usedScreens ?? []) {
        const screen = resolveScreen(adoption.screen, scope, screens)?.screen;
        if (screen === undefined) continue;
        if (provided.has(screen)) {
            context.error(DiagnosticCodes.DuplicateScreenAdoption, `Slice '${slice.name}' adopts screen '${adoption.screen}' more than once - adopt it once and put every provision under that line`, adoption.location);
            continue;
        }
        if (!adoptions.has(screen)) adoptions.set(screen, adoption.location);
        provided.set(screen, provisions.check(screen, scope, adoption));
    }
    for (const [screen, location] of adoptions) {
        for (const name of new Set(needsOf(screen).map(need => need.name))) {
            if (!provided.get(screen)?.has(name)) {
                context.warning(DiagnosticCodes.UnprovidedScreenNeed, `Screen '${screen.name}' needs '${name}' and slice '${slice.name}' does not provide it - add 'data ${name} via query <Query>' under 'uses screen ${screen.name}'`, location);
            }
        }
    }
    return adoptions.keys();
}

function duplicates<T>(items: readonly T[], key: (item: T) => string): T[] {
    const groups = new Map<string, T[]>();
    for (const item of items) {
        const name = key(item);
        const group = groups.get(name);
        if (group === undefined) groups.set(name, [item]); else group.push(item);
    }
    return [...groups.values()].flatMap(group => group.slice(1));
}

function needsOf(screen: ScreenSyntax): Need[] {
    return [...referenceDirectives(screen.directives)].flatMap(need => need.kind === 'ScreenNeedSyntax' ? [{ ...need, name: need.alias ?? need.type.name }] : []);
}

function directiveFields(directive: ScreenDirectiveSyntax, name: string): readonly string[] {
    switch (directive.kind) {
        case 'ScreenTableSyntax':
            return directive.target !== name ? [] : [...directive.columns.map(column => column.property), ...(directive.rowClick?.by == null ? [] : [directive.rowClick.by])];
        case 'ScreenSummarySyntax':
            return directive.target !== name ? [] : directive.fields.map(field => field.property);
        case 'ScreenComponentSyntax': {
            const prefix = `${name}.`;
            return [...directive.properties.map(property => property.binding), directive.context].flatMap(binding =>
                binding?.bindingKind === 'DataContext' && binding.path.startsWith(prefix) ? [binding.path.slice(prefix.length)] : []);
        }
        default: return [];
    }
}

interface ProvisionFields {
    readonly query: QuerySyntax;
    readonly need: Need;
    readonly provision: ScreenProvisionSyntax;
    readonly properties: readonly PropertySyntax[];
}

class ProvisionValidator {
    private readonly shapes;
    private readonly knownTypes;

    constructor(private readonly declarations: RefusalDeclarations, private readonly context: ParserContext) {
        const application = declarations.application;
        this.shapes = projectionShapes(application, declarations.slices);
        this.knownTypes = new Set([...primitiveTypeNamesIn(application), ...application.concepts.map(concept => concept.name), ...application.types.map(type => type.name)]);
    }

    check(screen: ScreenSyntax, scope: readonly string[], adoption: UsesScreenSyntax): Set<string> {
        const needs = needsOf(screen);
        const sources = [...referenceDirectives(screen.directives)].filter((directive): directive is ScreenDataSyntax => directive.kind === 'ScreenDataSyntax');
        const provided = new Set<string>();
        for (const provision of adoption.provisions) {
            const need = needs.find(candidate => candidate.name === provision.need);
            if (need === undefined) {
                if (sources.some(source => source.type.name === provision.need)) {
                    this.context.error(DiagnosticCodes.ProvisionOverridesScreenSource, `Screen '${screen.name}' already sources '${provision.need}' with its own 'data ${provision.need} via query' - a provision never overrides a source the screen resolves`, provision.location);
                } else {
                    const list = needs.length === 0 ? ' - it declares no data needs' : ` - it needs ${quoted(needs.map(need => need.name))}`;
                    this.context.error(DiagnosticCodes.UnknownScreenNeed, `Screen '${screen.name}' does not need '${provision.need}'${list}`, provision.location);
                }
            } else if (provided.has(need.name)) {
                this.context.error(DiagnosticCodes.DuplicateScreenProvision, `Need '${provision.need}' of screen '${screen.name}' is provided more than once`, provision.location);
            } else {
                provided.add(need.name);
                this.checkQuery(screen, need, provision, scope);
            }
        }
        return provided;
    }

    private checkQuery(screen: ScreenSyntax, need: Need, provision: ScreenProvisionSyntax, scope: readonly string[]): void {
        const matches = this.declarations.matchesInScope(provision.query, scope, queriesOf);
        if (matches.length !== 1) {
            this.reportUnresolvedQuery(provision, matches);
            return;
        }
        const found = matches[0];
        const query = found.node;
        if (query.returnType.isCollection !== need.type.isCollection) {
            const cardinality = (collection: boolean) => collection ? 'a list' : 'a single value';
            this.context.error(DiagnosticCodes.ScreenNeedCardinalityMismatch, `Screen '${screen.name}' needs ${cardinality(need.type.isCollection)} for '${need.name}', and query '${query.name}' returns ${cardinality(query.returnType.isCollection)}`, provision.location);
        }
        if (provision.by !== null && ![query.by, ...(query.byParts ?? []), ...query.filters].some(parameter => parameter?.name === provision.by)) {
            this.context.error(DiagnosticCodes.UnknownProvisionParameter, `Query '${query.name}' has no parameter '${provision.by}' to supply with 'by ${provision.by}'`, provision.location);
        }
        this.checkFields(screen, need, provision, query, this.declarations.scopeOf(found.slice));
    }

    private reportUnresolvedQuery(provision: ScreenProvisionSyntax, matches: readonly { readonly scope: readonly string[] }[]): void {
        if (matches.length === 0) {
            const names = this.declarations.slices.flatMap(({ slice }) => slice.queries.map(query => query.name));
            this.context.warning(DiagnosticCodes.UnknownQuery, `Unknown query '${provision.query}' - nothing in scope declares it${nameSuggestionSuffix(provision.query, names)}`, provision.location);
            return;
        }
        const where = matches.map(match => match.scope.join('.')).join(', ');
        this.context.warning(DiagnosticCodes.AmbiguousReference, `Ambiguous query '${provision.query}' - it matches ${matches.length} declarations equally well (${where}); qualify it to say which`, provision.location);
    }

    private checkFields(screen: ScreenSyntax, need: Need, provision: ScreenProvisionSyntax, query: QuerySyntax, scope: readonly string[]): void {
        const shape = this.declarations.application.shapes?.find(candidate => candidate.name === need.type.name);
        const explicit = new Map(shape?.properties.map(property => [property.name, property.type]));
        const fields = new Set([...explicit.keys(), ...[...referenceDirectives(screen.directives)].flatMap(directive => directiveFields(directive, need.name))]);
        for (const mapping of provision.mappings) {
            if (fields.has(mapping.field)) continue;
            const list = fields.size === 0 ? '' : ` - it reads ${quoted(fields)}`;
            this.context.error(DiagnosticCodes.UnknownProvisionMapping, `Screen '${screen.name}' does not read '${mapping.field}' of '${need.name}', so there is nothing to map it to${list}`, mapping.location);
        }
        const row = this.shapes.viewProperties(query.returnType.name, scope);
        if (row === null) return;
        const properties = [...row, ...(query.tones ?? []).flatMap(queryToneFields), ...(query.computedFields ?? []).map(field => computedResultProperty(field, row))];
        const check = { query, need, provision, properties };
        for (const field of fields) this.checkField(check, field, explicit.get(field));
    }

    private checkField({ query, need, provision, properties }: ProvisionFields, field: string, type: TypeRefSyntax | undefined): void {
        const model = query.returnType.name;
        const mapping = provision.mappings.find(mapping => mapping.field === field);
        const path = mapping?.path ?? field;
        const location = mapping?.location ?? provision.location;
        const { value, missing } = this.shapes.property(properties, path);
        if (missing) {
            const guidance = mapping === undefined ? ` - add '${field} from <path>' under the provision if it is named differently` : '';
            this.context.error(DiagnosticCodes.ProvisionFieldMissing, `Read model '${model}' of query '${query.name}' has no '${path}' to provide '${field}' of '${need.name}'${guidance}`, location);
        } else if (value !== null && type !== undefined && !this.sameType(value.type, type)) {
            this.context.error(DiagnosticCodes.ProvisionFieldTypeMismatch, `'${path}' of read model '${model}' is ${describe(value.type)}, and shape '${need.type.name}' declares '${field}' as ${describe(type)}`, location);
        }
    }

    private sameType(provided: TypeRefSyntax, declared: TypeRefSyntax): boolean {
        const underlying = (name: string) => this.declarations.application.concepts.find(concept => concept.name === name && concept.type !== 'Enum')?.type ?? name;
        return !this.knownTypes.has(provided.name) || !this.knownTypes.has(declared.name) ||
            (underlying(provided.name) === underlying(declared.name) && provided.isCollection === declared.isCollection && (!provided.isOptional || declared.isOptional));
    }
}

const quoted = (names: Iterable<string>): string => [...names].map(name => `'${name}'`).join(', ');
const describe = (type: TypeRefSyntax): string => `${type.name}${type.isCollection ? '[]' : ''}${type.isOptional ? ' optional' : ''}`;
