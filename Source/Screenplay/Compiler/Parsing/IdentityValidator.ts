// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { diagnosticText } from '../Diagnostics/DiagnosticArgument';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { AuthorizeSyntax, PolicyRequirementSyntax } from '../Syntax/Authorization';
import { AvailabilityRequirementSyntax } from '../Syntax/Availability';
import { ConditionSyntax } from '../Syntax/Conditions';
import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { TypeRefSyntax } from '../Syntax/Declarations';
import { dependencySourcesOf } from '../Syntax/DependencySources';
import { ExpressionSyntax, IdentityExpressionSyntax, LiteralExpressionSyntax } from '../Syntax/Expressions';
import { PolicySyntax } from '../Syntax/Policies';
import { ProvideSourceSyntax } from '../Syntax/ProvideSyntax';
import { QueryRowFilterSyntax } from '../Syntax/Queries';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import { ApplicationSyntax, FeatureSyntax } from '../Syntax/Structure';
import { identityProperties } from './ExpressionParser';
import { ParserContext } from './ParserContext';

export function validateIdentity(application: ApplicationSyntax, context: ParserContext): void {
    const details = application.identity?.details ?? [];
    const names = new Set(details.map(detail => detail.name));
    const known = new Set(['Uuid', 'String', 'Int', 'Decimal', 'Bool', 'Date', 'DateTime', ...application.concepts.map(concept => concept.name), ...application.types.map(type => type.name), ...application.imports.map(imported => imported.qualifiedName.split('.').at(-1)!) ]);
    const resolver = new AuthoringProductionResolver(application);
    for (const { slice } of resolver.slices) {
        for (const model of slice.readModels) known.add(model.name);
        for (const projection of slice.projections) {
            // Match C# ProjectionBuiltReadModelNames: direct variants replace the builder's own output.
            const variants = projection.blocks.filter(block => block.kind === 'ProjectionVariantSyntax');
            for (const name of variants.length > 0 ? variants.map(variant => variant.name) : [projection.readModel ?? projection.name]) known.add(name);
        }
        for (const reducer of dependencySourcesOf(slice).reducers ?? []) known.add(reducer.readModel);
    }
    new IdentityPaths(names, context).visitApplication(application);
    const declared = new Set<string>();
    for (const detail of details) {
        if (declared.has(detail.name)) context.error(DiagnosticCodes.DuplicateIdentityDetail, `Duplicate identity detail '${detail.name}' - detail names must be unique`, detail.location);
        declared.add(detail.name);
        if (identityProperties.includes(detail.name)) context.error(DiagnosticCodes.BuiltInIdentityDetail, `Identity detail '${detail.name}' redeclares a built-in caller property`, detail.location);
        if (!known.has(detail.type.name)) context.warning(DiagnosticCodes.UnknownType, `Unknown type '${detail.type.name}' on identity detail '${detail.name}'`, detail.type.location);
        if (detail.source.kind !== 'QueryIdentitySourceSyntax') continue;
        const source = detail.source;
        const validKey = isTokenKey(source.by);
        if (!validKey) context.error(DiagnosticCodes.InvalidIdentityQueryKey, `Identity detail '${detail.name}' query key may reference only caller built-ins, claims or literals, never another detail`, source.by.location);
        const parts = source.query.split('.');
        const name = parts.at(-1)!;
        const qualifiers = parts.slice(0, -1);
        const queries = resolver.slices.flatMap(({ slice, scope }) => slice.queries.map(query => ({ query, scope }))).filter(entry => entry.query.name === name && qualifiers.length <= entry.scope.length && qualifiers.every((qualifier, index) => qualifier === entry.scope[entry.scope.length - qualifiers.length + index]));
        if (queries.length !== 1) {
            context.error(DiagnosticCodes.UnknownIdentityQuery, `Unknown or ambiguous identity query '${source.query}'`, source.location);
            continue;
        }
        const { query, scope } = queries[0];
        if (query.by === null || query.returnType.isCollection) context.error(DiagnosticCodes.InvalidIdentityQuery, `Identity query '${source.query}' must be keyed and return a single, possibly optional result`, source.location);
        if (validKey && query.by !== null && !fitsKey(source.by, query.by.type, application)) context.error(DiagnosticCodes.InvalidIdentityQueryKey, `Identity detail '${detail.name}' query key must match the scalar query argument type`, source.by.location);
        if (query.returnType.name !== detail.type.name || detail.type.isCollection || query.returnType.isOptional && !detail.type.isOptional) context.error(DiagnosticCodes.IdentityQueryTypeMismatch, `Identity detail '${detail.name}' must match query '${source.query}' result type, including optionality`, detail.type.location);
        const authorizations: AuthorizeSyntax[] = query.authorize === null ? [] : [query.authorize];
        for (const module of application.modules.filter(module => module.name === scope[0])) {
            if (module.authorize !== null) authorizations.push(module.authorize);
            collectFeatureAuthorizations(module.features, scope.slice(1, -1), authorizations);
        }
        const policies = new Set(authorizations.flatMap(authorization => policyNames(authorization.requirement)));
        const dependency = new DetailReferences(names);
        for (const policy of (application.policies ?? []).filter(policy => policies.has(policy.name))) dependency.visitPolicy(policy);
        if (dependency.found.length > 0) context.error(DiagnosticCodes.IdentityQueryAuthorizationDependency, `Identity query '${source.query}' authorization depends on identity detail '${dependency.found[0]}' - caller details cannot authorize their own resolution`, source.location);
    }
}

function tokenType(expression: ExpressionSyntax): 'String' | 'Bool' | 'Claim' | undefined {
    const path = expression.kind === 'IdentityExpressionSyntax' ? `identity.${expression.path}` : expression.kind === 'ContextExpressionSyntax' ? expression.path : '';
    if (/^identity\.claims(?:\.[^.]+)+$/.test(path)) return 'Claim';
    if (path === 'identity.id' || path === 'identity.name' || path === 'identity.userName') return 'String';
    return path === 'identity.isAuthenticated' ? 'Bool' : undefined;
}

function isTokenKey(expression: ExpressionSyntax): boolean {
    if (expression.kind !== 'LiteralExpressionSyntax') return tokenType(expression) !== undefined;
    const value = expression.value;
    if (typeof value === 'number') return Math.abs(value) < 7.922816251426434e28;
    return value !== null;
}

function fitsKey(expression: ExpressionSyntax, type: TypeRefSyntax, application: ApplicationSyntax): boolean {
    if (type.isCollection) return false;
    const name = type.name.split('.').at(-1)!;
    const concept = application.concepts.find(candidate => candidate.name === name);
    const primitive = concept?.type ?? name;
    const values = concept?.values ?? [];
    return expression.kind === 'LiteralExpressionSyntax'
        ? fitsLiteralKey(expression.value, primitive, values)
        : values.length === 0 && fitsTokenKey(tokenType(expression), primitive);
}

function fitsTokenKey(token: ReturnType<typeof tokenType>, primitive: string): boolean {
    return token === 'Claim' ? ['String', 'Uuid', 'Date', 'DateTime'].includes(primitive) : primitive === token;
}

function fitsLiteralKey(value: LiteralExpressionSyntax['value'], primitive: string, values: readonly string[]): boolean {
    if (typeof value === 'boolean') return primitive === 'Bool';
    if (typeof value === 'string') return fitsTextKey(value, primitive, values);
    if (primitive === 'Decimal') return true;
    return primitive === 'Int' && (typeof value === 'number' ? Number.isInteger(value) : value !== null && !value.value.includes('.'));
}

function fitsTextKey(value: string, primitive: string, values: readonly string[]): boolean {
    switch (primitive) {
        case 'String': return true;
        case 'Enum': return values.includes(value);
        case 'Uuid': return /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/.test(value);
        case 'Date': return validDate(value);
        case 'DateTime': return validDateTime(value);
        default: return false;
    }
}

function validDateTime(value: string): boolean {
    if (!validDate(value.slice(0, 10)) || !/^T(?:[01]\d|2[0-3]):[0-5]\d:[0-5]\d\.\d{7}(?:Z|[+-](?:(?:0\d|1[0-3]):[0-5]\d|14:00))?$/.test(value.slice(10))) return false;
    const utcYear = new Date(value).getUTCFullYear();
    return utcYear >= 1 && utcYear <= 9999;
}

function validDate(value: string): boolean {
    return /^\d{4}-\d{2}-\d{2}$/.test(value) && !value.startsWith('0000') &&
        !Number.isNaN(Date.parse(value)) && new Date(value).toISOString().startsWith(value);
}

function comparisonDetail(path: string): string | undefined {
    if (path.startsWith('$identity.')) return path.split('.')[1];
    return path.startsWith('$context.identity.') ? path.split('.')[2] : undefined;
}

function policyNames(requirement: PolicyRequirementSyntax): string[] {
    if (requirement.kind === 'PolicyReferenceSyntax') return [requirement.name];
    return [...policyNames(requirement.left), ...policyNames(requirement.right)];
}

function collectFeatureAuthorizations(features: readonly FeatureSyntax[], segments: readonly string[], result: AuthorizeSyntax[]): void {
    for (const feature of features.filter(feature => feature.name === segments[0])) {
        if (feature.authorize !== null) result.push(feature.authorize);
        collectFeatureAuthorizations(feature.features, segments.slice(1), result);
    }
}

class IdentityPaths extends ScreenplaySyntaxWalker {
    #position: string | undefined;

    constructor(private readonly details: ReadonlySet<string>, private readonly context: ParserContext) { super(); }

    override visitPolicy(syntax: PolicySyntax): void {
        this.#within('a policy', () => super.visitPolicy(syntax));
    }

    override visitQueryRowFilter(syntax: QueryRowFilterSyntax): void {
        this.#within('a row filter', () => super.visitQueryRowFilter(syntax));
    }

    override visitAvailabilityRequirement(syntax: AvailabilityRequirementSyntax): void {
        this.#within('an availability gate', () => super.visitAvailabilityRequirement(syntax));
    }

    override visitProvideSource(syntax: ProvideSourceSyntax): void {
        this.#within('a provided value', () => super.visitProvideSource(syntax));
    }

    override visitCondition(syntax: ConditionSyntax): void {
        // Ordinary comparisons store their left operand as text; don't change the syntax wire shape.
        const property = syntax.kind === 'ComparisonConditionSyntax' && syntax.leftExpression == null ? comparisonDetail(syntax.left) : undefined;
        if (property !== undefined) this.#rejectDetail(property, syntax.location);
        super.visitCondition(syntax);
    }

    #within(position: string, visit: () => void): void {
        const previous = this.#position;
        this.#position = position;
        visit();
        this.#position = previous;
    }
    override visitExpression(syntax: ExpressionSyntax): void {
        if (syntax.kind === 'ContextExpressionSyntax' && syntax.path.startsWith('identity.')) {
            const property = syntax.path.split('.')[1];
            if (this.#position !== 'a row filter' && !identityProperties.includes(property) && !this.context.diagnostics.some(diagnostic => diagnostic.code === DiagnosticCodes.UnknownContextIdentityProperty && diagnostic.location.line === syntax.location.line && diagnostic.location.column === syntax.location.column)) {
                this.context.warning(DiagnosticCodes.UnknownContextIdentityProperty, `Unknown $context.identity property '${property}' - expected ${identityProperties.join(', ')}`, syntax.location);
            }
            this.#rejectDetail(property, syntax.location);
        }
        super.visitExpression(syntax);
    }
    override visitIdentityExpression(syntax: IdentityExpressionSyntax): void {
        const property = syntax.path.split('.')[0];
        if (identityProperties.includes(property)) return;
        if (!this.details.has(property)) {
            this.context.warning(DiagnosticCodes.UnknownContextIdentityProperty, `Unknown $identity property '${property}' - expected ${[...identityProperties, ...this.details].join(', ')}`, syntax.location);
        } else {
            this.#rejectDetail(property, syntax.location);
        }
    }

    #rejectDetail(property: string, location: SourceLocation): void {
        const position = this.#position;
        if (position === undefined || identityProperties.includes(property) || !this.details.has(property)) return;
        this.context.error(DiagnosticCodes.IdentityDetailInAuthorization, `Identity detail '${property}' cannot decide ${position}; authorization uses claims (decision 0204).`, location, {
            ...diagnosticText('detail', property), ...diagnosticText('position', position),
        });
    }
}

class DetailReferences extends ScreenplaySyntaxWalker {
    readonly found: string[] = [];
    constructor(private readonly details: ReadonlySet<string>) { super(); }
    override visitIdentityExpression(syntax: IdentityExpressionSyntax): void {
        this.#add(syntax.path.split('.')[0]);
    }
    override visitExpression(syntax: ExpressionSyntax): void {
        if (syntax.kind === 'ContextExpressionSyntax' && syntax.path.startsWith('identity.')) this.#add(syntax.path.split('.')[1]);
        super.visitExpression(syntax);
    }
    override visitCondition(syntax: ConditionSyntax): void {
        if (syntax.kind === 'ComparisonConditionSyntax' && !syntax.leftExpression) this.#add(comparisonDetail(syntax.left));
        super.visitCondition(syntax);
    }
    #add(property: string | undefined): void {
        if (property !== undefined && this.details.has(property)) this.found.push(property);
    }
}
