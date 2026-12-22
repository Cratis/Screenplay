// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { diagnosticText } from '../Diagnostics/DiagnosticArgument';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { AgentOperationSyntax, AgentsSyntax } from '../Syntax/Agents';
import type { ApplicationSyntax } from '../Syntax/Structure';
import { agentOperationCatalog, recommendedAgentToolMaximum, resolveAgentOperation, type AgentOperationTarget } from './AgentOperationCatalog';
import type { ParserContext } from './ParserContext';

export function validateAgents(application: ApplicationSyntax, context: ParserContext, deferImportedReferences = false): void {
    const agents = application.agents;
    if (agents == null) return;
    validateTokens(agents, context);
    const targets = agentOperationCatalog(application);
    const exposed = new Set<string>();
    const deferred = deferImportedReferences && application.fileImports.length > 0;
    for (const operation of agents.operations) {
        validateFields(operation, context);
        if (!deferred) validateReference(operation, targets, exposed, context);
    }
    if (deferred || context.diagnostics.some(diagnostic => diagnostic.severity === 'error')) return;
    reportExposureCount(agents, exposed.size, context);
    reportUnexposed(agents, targets, exposed, context);
}

function validateTokens(agents: AgentsSyntax, context: ParserContext): void {
    if (agents.tokens === null) context.error(DiagnosticCodes.AgentTokensMissing, "An agents block requires exactly one 'tokens personal' declaration", agents.location);
    else if (agents.tokens.syntaxKind !== 'Personal') context.error(DiagnosticCodes.UnsupportedAgentTokenKind, "Only 'tokens personal' is supported for agents", agents.tokens.location);
}

function reportExposureCount(agents: AgentsSyntax, count: number, context: ParserContext): void {
    if (count > recommendedAgentToolMaximum) {
        context.warning(DiagnosticCodes.AgentToolCountExceedsRecommendation, `The agents block exposes ${count} operations; expose at most ${recommendedAgentToolMaximum} focused operations to keep agent tool selection effective`, agents.location, {
            ...diagnosticText('count', String(count)),
            ...diagnosticText('recommendedMaximum', String(recommendedAgentToolMaximum))
        });
    }
}

function reportUnexposed(agents: AgentsSyntax, targets: readonly AgentOperationTarget[], exposed: ReadonlySet<string>, context: ParserContext): void {
    if (agents.operations.length === 0) context.warning(DiagnosticCodes.AgentsExposeNothing, 'The agents block exposes no operations', agents.location);
    const unexposed = targets.filter(target => !exposed.has(targetKey(target))).map(target => target.name).sort();
    if (unexposed.length > 0) {
        const suffix = unexposed.length > 10 ? `, and ${unexposed.length - 10} more` : '';
        context.information(DiagnosticCodes.UnexposedAgentOperations, `${unexposed.length} of ${targets.length} queries and commands are not exposed to agents: ${unexposed.slice(0, 10).join(', ')}${suffix}`, agents.location);
    }
}

function targetKey(target: AgentOperationTarget): string {
    return `${target.kind}:${target.name}`;
}

function validateFields(operation: AgentOperationSyntax, context: ParserContext): void {
    if (operation.description === null || operation.description.trim().length === 0) context.error(DiagnosticCodes.AgentOperationMissingDescription, 'An exposed operation requires a nonempty literal description', operation.location);
    if (operation.scope === null) context.error(DiagnosticCodes.AgentOperationMissingScope, "An exposed operation requires exactly one 'scope read' or 'scope write'", operation.location);
    else if (operation.syntaxKind === 'Command' && operation.scope !== 'Write') context.error(DiagnosticCodes.AgentCommandRequiresWriteScope, "An exposed command requires 'scope write'", operation.location);
}

function validateReference(operation: AgentOperationSyntax, targets: readonly AgentOperationTarget[], exposed: Set<string>, context: ParserContext): void {
    const candidates = resolveAgentOperation(targets, operation.syntaxKind, operation.reference);
    if (candidates.length === 0) {
        context.error(DiagnosticCodes.UnknownAgentOperation, `Unknown agent ${operation.syntaxKind.toLowerCase()} '${operation.reference}'`, operation.location);
        return;
    }
    if (candidates.length > 1) {
        context.error(DiagnosticCodes.AmbiguousAgentOperation, `Ambiguous agent operation '${operation.reference}' - qualify one of: ${candidates.map(target => target.name).join(', ')}`, operation.location);
        return;
    }
    const target = candidates[0];
    const key = targetKey(target);
    if (exposed.has(key)) context.error(DiagnosticCodes.DuplicateAgentOperation, `Agent operation '${target.name}' is exposed more than once`, operation.location);
    exposed.add(key);
    validateTarget(operation, target, context);
}

function validateTarget(operation: AgentOperationSyntax, target: AgentOperationTarget, context: ParserContext): void {
    if (target.global === true) context.error(DiagnosticCodes.AgentGlobalQueryRefused, `Global query '${target.name}' cannot be exposed to agents`, operation.location);
    if (!target.authorized) context.warning(DiagnosticCodes.UngatedAgentOperation, `Exposed ${operation.syntaxKind.toLowerCase()} '${target.name}' has no authorization - any token holder can call it`, operation.location);
}
