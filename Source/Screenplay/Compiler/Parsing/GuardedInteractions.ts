// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { ApplicationSyntax } from '../Syntax/Structure';
import { ActionSubjectData } from './ActionSubjectVisibility';
import { comparisons, validateArguments, validateItemPath, viewProperties } from './GuardedActionInputs';
import { validateAlternativeShadowing } from './GuardedActionShadowing';
import { GuardedInteractionBinding } from './InteractionAlternatives';
import { effectiveStructuralInteractions, sameInteractionLocation } from './StructuralInteractionSites';
import { InteractionUse } from './InteractionUse';
import { ParserContext } from './ParserContext';
import { RefusalDeclarations } from './RefusalDeclarations';

// Subject-dependent interaction checks share the guarded screen-action path and input validators.
export class GuardedInteractions {
    constructor(private readonly declarations: RefusalDeclarations, private readonly context: ParserContext) {}

    structural(application: ApplicationSyntax): void {
        for (const site of effectiveStructuralInteractions(application)) {
            if ('behavior' in site) this.validateUse(site, [], []);
            else if (site.ancestors.some(ancestor => ancestor.keyword === 'behavior')) validateAlternativeShadowing(site.alternatives, this.context);
            else this.validate(site, [], [], this.context);
        }
    }

    at(location: SourceLocation, subjects: readonly ActionSubjectData[], scope: readonly string[], container = false): void {
        for (const binding of this.context.guardedInteractions) {
            const attachment = container ? binding.ancestors.at(-1)?.location : binding.location;
            if (attachment !== undefined && sameInteractionLocation(attachment, location)) this.validate(binding, subjects, scope, this.context);
        }
        if (container) {
            for (const uses of this.context.interactionUses) {
                const attachment = uses.ancestors.at(-1)?.location;
                if (attachment !== undefined && sameInteractionLocation(attachment, location)) this.validateUse(uses, subjects, scope);
            }
        }
    }

    useAt(location: SourceLocation, subjects: readonly ActionSubjectData[], scope: readonly string[]): void {
        for (const uses of this.context.interactionUses.filter(uses => sameInteractionLocation(uses.location, location))) this.validateUse(uses, subjects, scope);
    }

    private validateUse(uses: InteractionUse, subjects: readonly ActionSubjectData[], scope: readonly string[]): void {
        const matches = this.context.interactionBehaviors.filter(behavior => behavior.name === uses.behavior);
        if (matches.length !== 1) return;
        const site = new ParserContext(this.context.reader);
        for (const binding of this.context.guardedInteractions) {
            if (binding.ancestors.some(ancestor => ancestor.keyword === 'behavior' && sameInteractionLocation(ancestor.location, matches[0].location))) {
                this.validate(binding, subjects, scope, site, uses.location);
            }
        }
        for (const diagnostic of site.diagnostics) {
            if (!this.context.diagnostics.some(existing => existing.code === diagnostic.code && existing.message === diagnostic.message && existing.severity === diagnostic.severity && sameInteractionLocation(existing.location, diagnostic.location))) {
                this.context.warning(diagnostic.code, diagnostic.message, diagnostic.location, diagnostic.arguments);
            }
        }
    }

    // A need's contract includes the fields its screen reads, so only query-backed data has a closed set of fields to check.
    private subjectProperties(subjects: readonly ActionSubjectData[], scope: readonly string[]) {
        if (subjects.length !== 1 || subjects[0].kind === 'ScreenNeedSyntax') return null;
        const name = subjects[0].type.name;
        return viewProperties(name, scope, this.declarations) ?? this.declarations.types.get(name)?.properties ?? null;
    }

    private validate(binding: GuardedInteractionBinding, subjects: readonly ActionSubjectData[], scope: readonly string[], context: ParserContext, attachment?: SourceLocation): void {
        const properties = this.subjectProperties(subjects, scope);
        if (subjects.length !== 1) {
            context.warning(DiagnosticCodes.UnresolvedActionSubject, "A guarded interaction requires exactly one nearest 'data' subject; component context and selection do not supply 'item'", attachment ?? binding.location);
        }
        for (const alternative of binding.alternatives) {
            for (const comparison of comparisons(alternative.condition)) validateItemPath(comparison.left, comparison.location, properties, scope, this.declarations, context);
            for (const execution of alternative.executions) validateArguments(execution.command, execution.arguments, properties, scope, this.declarations, context);
        }
        for (const execution of binding.otherwise) validateArguments(execution.command, execution.arguments, properties, scope, this.declarations, context);
        if (attachment === undefined) validateAlternativeShadowing(binding.alternatives, context);
    }
}
