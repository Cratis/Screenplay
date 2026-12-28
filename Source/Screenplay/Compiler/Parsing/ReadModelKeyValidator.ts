// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { diagnosticText } from '../Diagnostics/DiagnosticArgument';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { CommandSyntax } from '../Syntax/Commands';
import { PropertySyntax, ReadModelSyntax, TypeRefSyntax } from '../Syntax/Declarations';
import { dependencySourcesOf } from '../Syntax/DependencySources';
import { QueryParameterSyntax, QuerySyntax } from '../Syntax/Queries';
import { ReactionTriggerSyntax } from '../Syntax/Reactions';
import { ReadsSyntax } from '../Syntax/ReadsSyntax';
import { ScreenDataSyntax, ScreenDirectiveSyntax, ScreenNavigateSyntax, ScreenSyntax } from '../Syntax/Screens';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import { PropertyMappingSyntax } from '../Syntax/Expressions';
import { SpecificationAbsentReadModelSyntax, SpecificationReadModelSyntax, SpecificationSyntax } from '../Syntax/Specifications';
import { ApplicationSyntax, SliceSyntax } from '../Syntax/Structure';
import { TriggerDataSyntax } from '../Syntax/TriggerDataSyntax';
import { declarationGroups } from './DeclarationGroups';
import { ParserContext } from './ParserContext';
import { ProjectionShapes } from './ProjectionShapes';
import { doubtfulIdentifier } from './ReadModelIdentity';
import { queriesOf, ReadModelKeyShapes } from './ReadModelKeyShapes';
import { ReadModelProjectionKeys, requiredKeySource } from './ReadModelProjectionKeys';
import { RefusalDeclarations } from './RefusalDeclarations';
import { SpecificationAssignmentValidator } from './SpecificationAssignmentValidator';

export function validateReadModelKeys(application: ApplicationSyntax, declarations: RefusalDeclarations, shapes: ProjectionShapes, context: ParserContext): void {
    const models = declarations.slices.flatMap(({ slice }) => slice.readModels);
    const owners = new KeyOwners(new Set(models.flatMap(model => model.properties)), context);
    owners.visitApplication(application);
    warnOnDoubtfulIdentifiers(declarations, context);
    if (!owners.requiresLookups) return;
    const keys = new ReadModelKeyShapes(declarations, shapes);
    new ReadModelProjectionKeys(declarations, shapes, keys, context).validate();
    for (const model of models) validateDeclaration(model, shapes, context);
    const checks = new KeyLookups(application, declarations, shapes, keys, context);
    for (const { slice, scope } of declarations.slices) {
        for (const query of slice.queries) checks.query(query, scope);
        checks.reads(slice, scope);
        for (const specification of slice.specifications) checks.specification(specification, scope);
        for (const screen of slice.screens) checks.screen(screen, scope);
    }
}

function warnOnDoubtfulIdentifiers(declarations: RefusalDeclarations, context: ParserContext): void {
    for (const { slice } of declarations.slices) for (const model of slice.readModels) {
        const doubtful = doubtfulIdentifier(model, slice);
        if (doubtful === undefined) continue;
        const leftOut = doubtful.leftOut.map(name => `'${name}'`).join(', ');
        context.warning(DiagnosticCodes.DoubtfulReadModelIdentifier, `Read model '${model.name}' is identified by '${doubtful.chosen.name}' only because its lists are looked up by ${leftOut} - mark the identifying property with 'key'`, doubtful.chosen.location);
    }
}

function validateDeclaration(model: ReadModelSyntax, shapes: ProjectionShapes, context: ParserContext): void {
    const key = model.properties.filter(property => property.isKey === true);
    for (const group of declarationGroups(key, property => property.name)) for (const property of group.slice(1)) {
        context.error(DiagnosticCodes.InvalidReadModelKey, `Read-model key part '${property.name}' must be declared exactly once.`, property.location);
    }
    if (key.length < 2) return;
    for (const part of key.filter(property => shapes.types.has(property.type.name))) {
        context.error(DiagnosticCodes.InvalidReadModelKey, 'A read-model key part must be required and noncollection, cannot combine modifiers, and a multipart key must have scalar parts.', part.location);
    }
}

class KeyOwners extends ScreenplaySyntaxWalker {
    requiresLookups = false;

    constructor(private readonly allowed: ReadonlySet<PropertySyntax>, private readonly context: ParserContext) {
        super();
    }

    // A graph node's key is checked by the graph validator, not by the read-model rules.
    override visitGraph(): void {
    }

    override visitProperty(property: PropertySyntax): void {
        if (property.isKey) {
            if (this.allowed.has(property)) this.requiresLookups = true;
            else this.context.error(DiagnosticCodes.InvalidReadModelKey, 'The key modifier is only valid on top-level read-model properties.', property.location);
        }
        super.visitProperty(property);
    }

    override visitQuery(query: QuerySyntax): void {
        this.requiresLookups ||= !!query.byParts?.length;
        super.visitQuery(query);
    }

    override visitCommand(command: CommandSyntax): void {
        dependencySourcesOf(command).reads?.forEach(read => this.visitReads(read));
        super.visitCommand(command);
    }

    override visitReactionTrigger(trigger: ReactionTriggerSyntax): void {
        dependencySourcesOf(trigger).reads?.forEach(read => this.visitReads(read));
        super.visitReactionTrigger(trigger);
    }

    override visitReads(read: ReadsSyntax): void {
        this.requiresLookups ||= !!read.byParts?.length;
        super.visitReads(read);
    }
}

const screensOf = (slice: SliceSyntax) => slice.screens;
const required = (type: TypeRefSyntax) => !type.isOptional && !type.isCollection;

class KeyLookups {
    private readonly assignments: SpecificationAssignmentValidator;

    constructor(private readonly application: ApplicationSyntax, private readonly declarations: RefusalDeclarations,
        private readonly shapes: ProjectionShapes, private readonly keys: ReadModelKeyShapes, private readonly context: ParserContext) {
        this.assignments = new SpecificationAssignmentValidator(declarations, shapes, context);
    }

    query(query: QuerySyntax, scope: readonly string[]): void {
        const key = this.keys.viewKey(query.returnType.name, scope);
        const byParts = query.byParts ?? [];
        const parts = query.by === null ? byParts : [query.by];
        if (key.length === 0 || isImplicitSingleKey(key, byParts.length > 0)) return;
        if (parts.length === 0) {
            this.queryWithoutLookup(query, key);
            return;
        }
        if (byParts.length > 0) this.rejectSingleKeyByBlock(key, query.location);
        if (!query.returnType.isCollection) this.complete(key, parts.map(part => part.name), query.location);
        for (const part of parts) this.queryPart(part, key);
    }

    private queryWithoutLookup(query: QuerySyntax, key: readonly PropertySyntax[]): void {
        if (!query.returnType.isCollection && key.some(property => property.isKey)) this.complete(key, [], query.location);
    }

    private queryPart(part: QueryParameterSyntax, key: readonly PropertySyntax[]): void {
        const target = key.find(property => property.name === part.name);
        if (target === undefined || !required(part.type) || this.declarations.compatible(part.type, target.type) === false) {
            this.invalid(`Query key part '${part.name}' must name a key property with its required compatible type.`, part.location);
        }
    }

    reads(slice: SliceSyntax, scope: readonly string[]): void {
        for (const command of slice.commands) for (const read of dependencySourcesOf(command).reads ?? []) this.read(read, command.properties, scope);
        for (const reaction of slice.reactions) for (const trigger of reaction.triggers) {
            const reads = dependencySourcesOf(trigger).reads ?? [];
            if (reads.length === 0) continue;
            const sources = this.triggerProperties(trigger, slice);
            for (const read of reads) this.read(read, sources, scope);
        }
    }

    private read(read: ReadsSyntax, sources: readonly PropertySyntax[], scope: readonly string[]): void {
        const parts = read.byParts ?? [];
        if (read.by === null && parts.length === 0) return;
        const key = this.keys.viewKey(read.readModel, scope);
        if (key.length === 0) return;
        if (parts.length === 0) {
            if (key.length > 1) this.complete(key, lookupNames(read.by), read.location);
            return;
        }
        this.rejectSingleKeyByBlock(key, read.location);
        this.complete(key, parts.map(part => part.property), read.location);
        for (const part of parts) this.readPart(part, key, sources);
    }

    private readPart(part: PropertyMappingSyntax, key: readonly PropertySyntax[], sources: readonly PropertySyntax[]): void {
        const target = key.find(property => property.name === part.property);
        const source = part.source.kind === 'PathExpressionSyntax' ? requiredKeySource(sources, part.source.path, this.shapes) : null;
        if (target === undefined || source === null || this.declarations.compatible(source.type, target.type) === false) {
            this.invalid(`Read key part '${part.property}' requires a required, noncollection property path of the key part's type, not a literal or unknown part.`, part.location);
        }
    }

    private triggerProperties(trigger: ReactionTriggerSyntax, slice: SliceSyntax): readonly PropertySyntax[] {
        const data = dependencySourcesOf(trigger).data ?? [];
        const properties = triggerDataProperties(data);
        if (trigger.source.kind !== 'NamedTriggerSourceSyntax') return properties;
        const name = trigger.source.name;
        const event = this.declarations.event(name, slice);
        const declared = (this.application.declaredTriggers ?? []).filter(item => item.name === name);
        const source = event?.properties ?? (declared.length === 1 ? declared[0].data : []).filter(datum => data.some(selected => selected.name === datum.name));
        const distinct = new Map<string, PropertySyntax>();
        for (const property of [...properties, ...source]) if (!distinct.has(property.name)) distinct.set(property.name, property);
        return [...distinct.values()];
    }

    specification(specification: SpecificationSyntax, scope: readonly string[]): void {
        for (const state of [...specification.givenReadModels, ...specification.thenReadModels]) this.state(state, scope);
        for (const absent of specification.thenAbsentReadModels ?? []) this.absence(absent, scope);
    }

    private state(state: SpecificationReadModelSyntax, scope: readonly string[]): void {
        const key = this.keys.viewKey(state.name, scope);
        if (key.length < 2 && !key.some(property => property.isKey)) return;
        const missing = key.filter(part => !state.properties.some(value => value.property === part.name));
        for (const part of missing) {
            this.context.error(DiagnosticCodes.MissingSpecificationReadModelIdentifier, `Specification read model '${state.name}' must state key part '${part.name}' in this block.`, state.location,
                { ...diagnosticText('readmodel', state.name), ...diagnosticText('property', part.name) });
        }
    }

    private absence(absent: SpecificationAbsentReadModelSyntax, scope: readonly string[]): void {
        const key = this.keys.viewKey(absent.name, scope);
        if (key.length < 2) return;
        const members = absent.key.kind === 'ObjectExpressionSyntax' ? absent.key.members : [];
        this.complete(key, members.map(member => member.name), absent.location);
        for (const member of members.filter(member => !key.some(part => part.name === member.name))) {
            this.invalid(`Unknown key part '${member.name}'.`, absent.location);
        }
        this.assignments.validate(members.map(member => ({ kind: 'PropertyMappingSyntax', property: member.name, source: member.value, location: member.location })), key);
    }

    screen(screen: ScreenSyntax, scope: readonly string[]): void {
        new ScreenLookups(data => this.ui(data.query, data.by, data.location, scope), navigation => {
            const target = this.declarations.resolveInScope(navigation.screen, scope, screensOf);
            if (target === null) return;
            const targetScope = this.declarations.scopeOf(target.slice);
            new ScreenLookups(data => this.ui(data.query, navigation.by, navigation.location, targetScope)).visitScreen(target.node);
        }).visitScreen(screen);
    }

    private ui(queryName: string, by: string | null, location: SourceLocation, scope: readonly string[]): void {
        const query = this.declarations.resolveInScope(queryName, scope, queriesOf);
        if (query === null || query.node.returnType.isCollection) return;
        const key = this.keys.viewKey(query.node.returnType.name, this.declarations.scopeOf(query.slice));
        if (key.length > 1) this.complete(key, lookupNames(by), location);
    }

    private complete(key: readonly PropertySyntax[], supplied: readonly string[], location: SourceLocation): void {
        const missing = [...new Set(key.map(part => part.name))].filter(name => !supplied.includes(name));
        if (missing.length > 0) this.context.error(DiagnosticCodes.IncompleteReadModelKey, `Read-model lookup is missing key parts: ${missing.join(', ')}.`, location);
    }

    private rejectSingleKeyByBlock(key: readonly PropertySyntax[], location: SourceLocation): void {
        if (key.length === 1) this.invalid('A by block cannot look up a single-key view.', location);
    }

    private invalid(message: string, location: SourceLocation): void {
        this.context.error(DiagnosticCodes.InvalidReadModelKeyLookup, message, location);
    }
}

function isImplicitSingleKey(key: readonly PropertySyntax[], byBlock: boolean): boolean {
    return key.length === 1 && !key[0].isKey && !byBlock;
}

function lookupNames(by: string | null): readonly string[] {
    return by === null ? [] : [by];
}

function triggerDataProperties(data: readonly TriggerDataSyntax[]): PropertySyntax[] {
    return data.flatMap(({ name, type, location }) => type === null ? [] : [{ kind: 'PropertySyntax', name, type, location, isIdentifier: false }]);
}

class ScreenLookups extends ScreenplaySyntaxWalker {
    constructor(private readonly data: (node: ScreenDataSyntax) => void, private readonly navigate?: (node: ScreenNavigateSyntax) => void) {
        super();
    }

    override visitScreenDirective(directive: ScreenDirectiveSyntax): void {
        if (directive.kind === 'ScreenDataSyntax') this.data(directive);
        if (directive.kind === 'ScreenNavigateSyntax') this.navigate?.(directive);
        super.visitScreenDirective(directive);
    }
}
