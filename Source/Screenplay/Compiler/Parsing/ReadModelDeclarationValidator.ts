// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { dependencySourcesOf } from '../Syntax/DependencySources';
import { ProjectionSyntax } from '../Syntax/Projections';
import { SliceSyntax } from '../Syntax/Structure';
import { declarationGroups } from './DeclarationGroups';
import { screenDirectives } from './OutletInventory';
import { ParserContext } from './ParserContext';
import { RefusalDeclarations } from './RefusalDeclarations';

export function builtViews(projection: ProjectionSyntax): readonly string[] {
    const variants = projection.blocks.filter(block => block.kind === 'ProjectionVariantSyntax');
    return variants.length === 0 ? [projection.readModel ?? projection.name] : variants.map(variant => variant.name);
}

export function validateReadModelDeclarations(slices: readonly { slice: SliceSyntax }[], context: ParserContext): void {
    for (const models of declarationGroups(slices.flatMap(({ slice }) => slice.readModels), model => model.name)) {
        for (const model of models.slice(1)) {
            context.error(DiagnosticCodes.DuplicateReadModel, `Duplicate read model '${model.name}' - a read model is declared once`, model.location);
        }
    }
    // Reducers have only reference capture in this compiler, not committed builder syntax.
    const builders = slices.flatMap(({ slice }) => slice.projections.flatMap(projection => builtViews(projection).map(name => ({ name, location: projection.location }))));
    for (const group of declarationGroups(builders, builder => builder.name)) {
        for (const builder of group.slice(1)) {
            context.error(DiagnosticCodes.ReadModelBuiltMoreThanOnce, `Read model '${builder.name}' is built more than once - a projection or a reducer builds it, and only one of them`, builder.location);
        }
    }
}

export function validatePassiveReadModels(declarations: RefusalDeclarations, context: ParserContext): void {
    const passive = new Map<string, SliceSyntax['readModels'][number]>();
    const identity = (name: string, scope: readonly string[]) => JSON.stringify([...scope, name]);
    for (const { slice, scope } of declarations.slices) for (const model of slice.readModels) {
        if (!model.isPassive && model.stream == null) continue;
        const key = identity(model.name, scope);
        if (!passive.has(key)) passive.set(key, model);
    }
    if (passive.size === 0) return;

    const views = (slice: SliceSyntax) => [...new Set([
        ...slice.readModels.map(model => model.name),
        ...slice.projections.flatMap(builtViews),
        ...(dependencySourcesOf(slice).reducers ?? []).map(reducer => reducer.readModel),
    ])].map(name => ({ name }));
    const scopes = new Map(declarations.slices.map(({ slice, scope }) => [slice, scope]));
    const lookup = (name: string, from: SliceSyntax) => {
        const resolved = declarations.resolve(name, from, views);
        return resolved === null ? undefined : identity(resolved.node.name, scopes.get(resolved.slice)!);
    };
    const read = new Set<string>();
    for (const { slice } of declarations.slices) {
        for (const command of slice.commands) for (const reads of dependencySourcesOf(command).reads ?? []) {
            const key = lookup(reads.readModel, slice);
            if (key !== undefined) read.add(key);
        }
        for (const query of slice.queries) {
            const model = passive.get(lookup(query.returnType.name, slice) ?? '');
            if (model !== undefined) context.error(DiagnosticCodes.PassiveReadModelObserved, `Query '${query.name}' returns passive read model '${model.name}'; a passive read model is replayed for command decisions only and cannot be queried.`, query.location);
        }
        for (const screen of slice.screens) for (const data of screenDirectives(screen.directives)) {
            if (data.kind !== 'ScreenDataSyntax') continue;
            const model = passive.get(lookup(data.type.name, slice) ?? '');
            if (model !== undefined) context.error(DiagnosticCodes.PassiveReadModelObserved, `Screen data references passive read model '${model.name}'; a passive read model is replayed for command decisions only and cannot be shown.`, data.location);
        }
    }
    for (const [key, model] of passive) if (!read.has(key)) {
        context.warning(DiagnosticCodes.PassiveReadModelNotRead, `Passive read model '${model.name}' is not read by any command.`, model.directiveLocations?.passive ?? model.location);
    }
}
