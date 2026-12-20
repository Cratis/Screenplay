// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { nameSuggestionSuffix } from '../Diagnostics/NameSuggestions';
import { CommandSyntax } from '../Syntax/Commands';
import { TypeRefSyntax } from '../Syntax/Declarations';
import { ConcurrencySyntax, dependencySourcesOf } from '../Syntax/DependencySources';
import { ApplicationSyntax, SliceSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';
import { ProjectionShapes } from './ProjectionShapes';
import { builtViews } from './ReadModelDeclarationValidator';
import { validateReadsAliases } from './ReadsAliasValidator';
import { RefusalDeclarations } from './RefusalDeclarations';

const viewNamesOf = (slice: SliceSyntax) => [...new Set([
    ...slice.readModels.map(view => view.name),
    ...(dependencySourcesOf(slice).reducers ?? []).map(reducer => reducer.readModel),
    ...slice.projections.flatMap(builtViews),
])].map(name => ({ name }));

/** Checks read names, aliases and empty concurrency against the complete document inventory. */
export function validateCommandDeclarations(application: ApplicationSyntax, declarations: RefusalDeclarations, context: ParserContext): void {
    const knownReadModels = new Set([
        ...application.imports.map(imported => imported.qualifiedName.split('.').at(-1)!),
        ...declarations.slices.flatMap(({ slice }) => viewNamesOf(slice).map(view => view.name)),
    ]);
    for (const { slice } of declarations.slices) {
        for (const command of slice.commands) validateReadNames(context, command, knownReadModels);
        for (const command of slice.commands) validateConcurrency(context, dependencySourcesOf(command).concurrency);
    }
}

function validateConcurrency(context: ParserContext, concurrency: ConcurrencySyntax | null | undefined): void {
    if (concurrency == null || concurrency.eventSource || concurrency.eventTypes.length > 0) return;
    if ([concurrency.eventSourceType, concurrency.eventStreamType, concurrency.eventStreamId].some(dimension => dimension !== null)) return;
    context.error(DiagnosticCodes.EmptyConcurrency, "Empty 'concurrency' block - declare at least one of eventSource, sourceType, streamType, streamId or events", concurrency.location);
}

function validateReadNames(context: ParserContext, command: CommandSyntax, known: ReadonlySet<string>): void {
    const reads = dependencySourcesOf(command).reads ?? [];
    const properties = new Set(command.properties.map(property => property.name));
    const owner = { subject: `Command '${command.name}'`, conflictOwner: `a property of command '${command.name}'`, names: properties };
    validateReadsAliases(context, reads, owner, read => {
        if (!known.has(read.readModel)) {
            context.warning(DiagnosticCodes.UnknownReadModel, `Unknown read model '${read.readModel}' - no projection in the document produces it${nameSuggestionSuffix(read.readModel, known)}`, read.location);
        }
        if (read.by !== null && !properties.has(read.by)) {
            context.warning(DiagnosticCodes.UnknownReadsKey, `Command '${command.name}' reads '${read.readModel}' by '${read.by}', which is not one of its properties`, read.location);
        }
    });
}

/** Checks command validation targets and key types where the authored shapes prove a mismatch. */
export function validateCommandConsistency(declarations: RefusalDeclarations, shapes: ProjectionShapes, context: ParserContext): void {
    const queryKeys = queryKeyTypes(declarations);
    for (const { slice, scope } of declarations.slices) {
        const keysOf = (name: string): readonly TypeRefSyntax[] => {
            const view = declarations.resolve(name, slice, viewNamesOf)?.node;
            if (view === undefined) return [];
            const declared = shapes.viewProperties(name, scope)?.filter(property => property.isKey) ?? [];
            return declared.length === 1 ? [declared[0].type] : queryKeys.get(view) ?? [];
        };
        for (const command of slice.commands) {
            validateTargets(context, command, shapes);
            validateReadKeys(context, command, keysOf, declarations);
        }
    }
}

function queryKeyTypes(declarations: RefusalDeclarations): Map<{ name: string }, TypeRefSyntax[]> {
    const byView = new Map<{ name: string }, TypeRefSyntax[]>();
    for (const { slice } of declarations.slices) {
        for (const query of slice.queries) {
            if (query.by === null) continue;
            const view = declarations.resolve(query.returnType.name, slice, viewNamesOf)?.node;
            if (view === undefined) continue;
            const types = byView.get(view) ?? [];
            types.push(query.by.type);
            byView.set(view, types);
        }
    }
    return byView;
}

function validateTargets(context: ParserContext, command: CommandSyntax, shapes: ProjectionShapes): void {
    const rules = command.validations.flatMap(validation => validation.kind === 'DeclarativeValidateSyntax' ? validation.rules : []);
    for (const rule of rules) {
        if (shapes.property(command.properties, rule.property).missing) {
            context.error(DiagnosticCodes.UnknownValidationTarget, `Validation of '${rule.property}' targets no declared field of command '${command.name}'`, rule.location);
        }
    }
}

function validateReadKeys(context: ParserContext, command: CommandSyntax, keysOf: (name: string) => readonly TypeRefSyntax[], declarations: RefusalDeclarations): void {
    for (const read of dependencySourcesOf(command).reads ?? []) {
        if (read.by === null) continue;
        const key = declarations.property(command.properties, read.by);
        if (key === null) continue;
        const types = keysOf(read.readModel);
        if (types.length > 0 && types.every(type => declarations.compatible(key.type, type) === false)) {
            context.error(DiagnosticCodes.IncompatibleReadsKey, `Command '${command.name}' reads '${read.readModel}' by '${read.by}' of type '${key.type.name}', which no declared query of that view accepts as its key`, read.location);
        }
    }
}
