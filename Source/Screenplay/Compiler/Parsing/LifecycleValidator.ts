// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { ApplicationSyntax } from '../Syntax/Structure';
import { validateStateMachine } from './LifecycleStateValidator';
import { LifecycleNames } from './LifecycleValidation';
import { validateWorkflow } from './LifecycleWorkflowValidator';
import { ParserContext } from './ParserContext';

// Port of the C# LifecycleValidator. Validate once against the complete declaration inventory.
export function validateLifecycles(application: ApplicationSyntax, context: ParserContext): void {
    const machines = application.stateMachines ?? [];
    const workflows = application.workflows ?? [];
    if (machines.length === 0 && workflows.length === 0) return;
    const names = new LifecycleNames(application);
    for (const machine of duplicatesByName(machines)) {
        context.error(DiagnosticCodes.InvalidStateMachineDeclaration, `State machine '${machine.name}' is declared more than once.`, machine.location);
    }
    for (const workflow of duplicatesByName(workflows)) {
        context.error(DiagnosticCodes.InvalidWorkflowDeclaration, `Workflow '${workflow.name}' is declared more than once.`, workflow.location);
    }
    for (const machine of machines) validateStateMachine(machine, names, context);
    for (const workflow of workflows) validateWorkflow(workflow, names, context);
}

function duplicatesByName<T extends { readonly name: string }>(entries: readonly T[]): T[] {
    // C# GroupBy reports duplicates in order of each name's first declaration, not in duplicate order.
    const grouped = new Map<string, T[]>();
    for (const entry of entries) {
        const group = grouped.get(entry.name);
        if (group === undefined) grouped.set(entry.name, [entry]);
        else group.push(entry);
    }
    return [...grouped.values()].flatMap(group => group.slice(1));
}
