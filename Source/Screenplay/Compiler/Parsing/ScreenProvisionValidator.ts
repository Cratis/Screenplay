// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { PropertySyntax, TypeRefSyntax } from '../Syntax/Declarations';
import type { QuerySyntax } from '../Syntax/Queries';
import type { ScreenDirectiveSyntax, ScreenNeedSyntax, ScreenSyntax } from '../Syntax/Screens';
import type { ScreenProvisionSyntax } from '../Syntax/Shapes';
import type { SliceSyntax } from '../Syntax/Structure';
import type { ParserContext } from './ParserContext';
import { queryToneFields } from './QueryToneValidator';
import type { RefusalDeclarations } from './RefusalDeclarations';
import { reportScopedReference, screenDirectives } from './ScreenReferenceDeclarations';

const queriesOf = (slice: SliceSyntax) => slice.queries;
const readModelsOf = (slice: SliceSyntax) => slice.readModels;

export const screenNeedName = (need: ScreenNeedSyntax): string => need.alias ?? need.type.name;

export class ScreenProvisionValidator {
    private readonly queries;

    constructor(private readonly declarations: RefusalDeclarations, private readonly context: ParserContext) {
        this.queries = declarations.slices.flatMap(({ slice, scope }) => slice.queries.map(({ name }) => ({ name, scope })));
    }

    validate(screen: ScreenSyntax, need: ScreenNeedSyntax, provision: ScreenProvisionSyntax, scope: readonly string[]): void {
        const location = provision.location;
        reportScopedReference({ reference: provision.query, scope, location },
            { declarations: this.queries, code: DiagnosticCodes.UnknownQuery, kind: 'query' }, this.context);
        const found = this.declarations.resolveInScope(provision.query, scope, queriesOf);
        if (found === null) return;
        const { node: query, slice } = found;
        this.validateQuery(screen, need, provision, query);

        const shape = this.declarations.application.shapes?.find(candidate => candidate.name === need.type.name);
        const explicit = new Map(shape?.properties.map(property => [property.name, property.type]));
        const fields = new Set([...explicit.keys(), ...readFields(screen, need)]);
        this.validateMappings({ screen, need, fields }, provision);
        const view = this.declarations.resolve(query.returnType.name, slice, readModelsOf)?.node;
        if (view === undefined) return;
        const properties = [...view.properties, ...(query.tones ?? []).flatMap(queryToneFields)];
        for (const field of fields) this.validateField({ need, provision, query, properties }, field, explicit.get(field));
    }

    private validateMappings({ screen, need, fields }: ProvisionFields, provision: ScreenProvisionSyntax): void {
        for (const mapping of provision.mappings) {
            if (fields.has(mapping.field)) continue;
            const detail = fields.size === 0 ? '' : ` - it reads ${[...fields].map(field => `'${field}'`).join(', ')}`;
            this.context.error(DiagnosticCodes.UnknownProvisionMapping, `Screen '${screen.name}' does not read '${mapping.field}' of '${screenNeedName(need)}', so there is nothing to map it to${detail}`, mapping.location);
        }
    }

    private validateQuery(screen: ScreenSyntax, need: ScreenNeedSyntax, provision: ScreenProvisionSyntax, query: QuerySyntax): void {
        if (query.returnType.isCollection !== need.type.isCollection) {
            const cardinality = (collection: boolean) => collection ? 'a list' : 'a single value';
            this.context.error(DiagnosticCodes.ScreenNeedCardinalityMismatch,
                `Screen '${screen.name}' needs ${cardinality(need.type.isCollection)} for '${screenNeedName(need)}', and query '${query.name}' returns ${cardinality(query.returnType.isCollection)}`, provision.location);
        }
        const by = provision.by;
        if (by !== null && !queryParameters(query).includes(by)) {
            this.context.error(DiagnosticCodes.UnknownProvisionParameter, `Query '${query.name}' has no parameter '${by}' to supply with 'by ${by}'`, provision.location);
        }
    }

    private validateField({ need, provision, query, properties }: FieldSource, field: string, expected: TypeRefSyntax | undefined): void {
        const mapping = provision.mappings.find(candidate => candidate.field === field);
        const path = mapping?.path ?? field;
        const location = mapping?.location ?? provision.location;
        const provided = this.propertyType(properties, path);
        if (provided === 'missing') {
            const hint = mapping === undefined ? ` - add '${field} from <path>' under the provision if it is named differently` : '';
            this.context.error(DiagnosticCodes.ProvisionFieldMissing,
                `Read model '${query.returnType.name}' of query '${query.name}' has no '${path}' to provide '${field}' of '${screenNeedName(need)}'${hint}`, location);
        } else if (provided !== undefined && expected !== undefined && !this.sameType(provided, expected)) {
            this.context.error(DiagnosticCodes.ProvisionFieldTypeMismatch,
                `'${path}' of read model '${query.returnType.name}' is ${describe(provided)}, and shape '${need.type.name}' declares '${field}' as ${describe(expected)}`, location);
        }
    }

    private propertyType(properties: readonly PropertySyntax[] | undefined, path: string): TypeRefSyntax | 'missing' | undefined {
        const segments = path.split('.');
        for (const [index, segment] of segments.entries()) {
            if (properties === undefined) return undefined;
            const matches: readonly PropertySyntax[] = properties.filter(property => property.name === segment);
            if (matches.length === 0) return 'missing';
            if (matches.length !== 1) return undefined;
            const { type } = matches[0];
            if (index === segments.length - 1) return type;
            if (this.declarations.isScalar(type.name)) return 'missing';
            properties = this.declarations.types.get(type.name)?.properties;
        }
        return undefined;
    }

    private sameType(provided: TypeRefSyntax, declared: TypeRefSyntax): boolean {
        // The nominal comparison also tells us when either side is unknown. Shapes allow scalar concepts
        // to stand for their primitive, unlike nominal read-model compatibility.
        if (this.declarations.compatible(provided, declared) === null) return true;
        const underlying = (name: string) => this.declarations.application.concepts.find(concept => concept.name === name && concept.type !== 'Enum')?.type ?? name;
        return underlying(provided.name) === underlying(declared.name) && provided.isCollection === declared.isCollection && (!provided.isOptional || declared.isOptional);
    }
}

interface ProvisionFields {
    readonly screen: ScreenSyntax;
    readonly need: ScreenNeedSyntax;
    readonly fields: ReadonlySet<string>;
}

interface FieldSource {
    readonly need: ScreenNeedSyntax;
    readonly provision: ScreenProvisionSyntax;
    readonly query: QuerySyntax;
    readonly properties: readonly PropertySyntax[];
}

function queryParameters(query: QuerySyntax): readonly (string | undefined)[] {
    return [query.by?.name, ...(query.byParts ?? []).map(part => part.name), ...(query.filters ?? []).map(filter => filter.name)];
}

function* readFields(screen: ScreenSyntax, need: ScreenNeedSyntax): Generator<string> {
    const name = screenNeedName(need);
    for (const directive of screenDirectives(screen.directives)) yield* directiveFields(directive, name);
}

function* directiveFields(directive: ScreenDirectiveSyntax, name: string): Generator<string> {
    switch (directive.kind) {
        case 'ScreenTableSyntax':
            if (directive.target !== name) return;
            for (const column of directive.columns) yield column.property;
            if (directive.rowClick?.by != null) yield directive.rowClick.by;
            break;
        case 'ScreenSummarySyntax':
            if (directive.target === name) for (const field of directive.fields) yield field.property;
            break;
        case 'ScreenComponentSyntax': {
            const prefix = `${name}.`;
            const bindings = [...directive.properties.map(property => property.binding), directive.context];
            const paths = bindings.flatMap(binding => binding?.bindingKind === 'DataContext' ? [binding.path] : []);
            yield* paths.filter(path => path.startsWith(prefix)).map(path => path.slice(prefix.length));
            break;
        }
    }
}

function describe(type: TypeRefSyntax): string {
    return `${type.name}${type.isCollection ? '[]' : ''}${type.isOptional ? ' optional' : ''}`;
}
