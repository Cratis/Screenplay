// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { AgentOperationKind } from '../Syntax/Agents';
import type { ApplicationSyntax, FeatureSyntax, SliceSyntax } from '../Syntax/Structure';
import { isPerformedQuery } from './QueryParser';

export const recommendedAgentToolMaximum = 20;

export interface AgentOperationTarget {
    readonly kind: AgentOperationKind;
    readonly name: string;
    readonly authorized: boolean;
    readonly global?: boolean;
    readonly performed?: boolean;
}

export function agentOperationCatalog(application: ApplicationSyntax): AgentOperationTarget[] {
    return application.modules.flatMap(module => module.features.flatMap(feature => inFeature(feature, [module.name], module.authorize !== null)));
}

export function resolveAgentOperation(targets: readonly AgentOperationTarget[], kind: AgentOperationKind, reference: string): AgentOperationTarget[] {
    return targets.filter(target => target.kind === kind && (target.name === reference || target.name.endsWith(`.${reference}`)));
}

function inFeature(feature: FeatureSyntax, parents: readonly string[], authorized: boolean): AgentOperationTarget[] {
    const path = [...parents, feature.name];
    const gated = authorized || feature.authorize !== null;
    const targets = feature.slices.flatMap(slice => inSlice(slice, path, gated));
    return [...targets, ...feature.features.flatMap(child => inFeature(child, path, gated))];
}

function inSlice(slice: SliceSyntax, parents: readonly string[], authorized: boolean): AgentOperationTarget[] {
    const name = (operation: string) => [...parents, slice.name, operation].join('.');
    return [
        ...slice.commands.map(command => ({ kind: 'Command' as const, name: name(command.name), authorized: authorized || command.authorize !== null })),
        ...slice.queries.map(query => ({
            kind: 'Query' as const, name: name(query.name), authorized: authorized || query.authorize !== null,
            global: query.scope === 'global', performed: isPerformedQuery(query)
        })),
        ...(slice.graphQueries ?? []).map(query => ({ kind: 'Query' as const, name: name(query.name), authorized: authorized || query.authorize != null }))
    ];
}
