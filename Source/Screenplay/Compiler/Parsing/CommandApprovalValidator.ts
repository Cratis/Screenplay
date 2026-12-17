// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { CommandSyntax } from '../Syntax/Commands';
import type { ApplicationSyntax, FeatureSyntax } from '../Syntax/Structure';
import type { ParserContext } from './ParserContext';

export function validateCommandApprovals(application: ApplicationSyntax, context: ParserContext, deferImportedReferences = false): void {
    if (deferImportedReferences && application.fileImports.length > 0) return;
    for (const module of application.modules) {
        for (const command of commandsIn(module.features)) validateApprover(application, context, command);
    }
}

function* commandsIn(features: readonly FeatureSyntax[]): Iterable<CommandSyntax> {
    for (const feature of features) {
        for (const slice of feature.slices) yield* slice.commands;
        yield* commandsIn(feature.features);
    }
}

function validateApprover(application: ApplicationSyntax, context: ParserContext, command: CommandSyntax): void {
    const approval = command.approve;
    if (approval === undefined) return;
    const policies = application.policies ?? [];
    const persona = application.personas.find(candidate => candidate.name === approval.by);
    const policy = policies.find(candidate => candidate.name === approval.by);
    if (persona === undefined && policy === undefined) {
        context.error(DiagnosticCodes.UnknownCommandApprover, `Command '${command.name}' names approver '${approval.by}', which is not a declared policy or persona.`, approval.location);
        return;
    }
    const roleBased = persona === undefined
        ? policy?.condition?.kind === 'RoleConditionSyntax'
        : policy === undefined && policies.some(candidate => candidate.condition?.kind === 'RoleConditionSyntax' && persona.policies.includes(candidate.name));
    if (!roleBased) {
        context.error(DiagnosticCodes.CommandApproverRequiresRole, `Approver '${approval.by}' of command '${command.name}' must name one policy requiring a role or one persona with such a policy.`, approval.location);
    }
}
