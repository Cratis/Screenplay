// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { AuthoringProductionKind } from '../Syntax/AuthoringProductionResolver';
import { CommandSyntax } from '../Syntax/Commands';
import { EventSyntax } from '../Syntax/Declarations';
import { dependencySourcesOf } from '../Syntax/DependencySources';
import { ProducesSyntax, ReactionTriggerSyntax } from '../Syntax/Reactions';
import { SliceSyntax } from '../Syntax/Structure';
import { RefusalDeclarations } from './RefusalDeclarations';
import { SpecificationCommandValues } from './SpecificationCommandValues';

export const commandsOf = (slice: SliceSyntax) => slice.commands;

// A specification runs only the command's owning slice. Opaque effects on a reachable
// path defeat the proof, but unrelated reactions and external signals do not.
export class SpecificationOccurrenceReachability {
    private readonly pending = new Set<EventSyntax>();
    private readonly invoked = new Set<CommandSyntax>();

    constructor(private readonly owner: SliceSyntax, private readonly expected: EventSyntax, private readonly declarations: RefusalDeclarations) { }

    mayFollowCommand(values: SpecificationCommandValues, roots: ReadonlyMap<ProducesSyntax, EventSyntax>): boolean {
        for (const [producer, event] of roots) {
            if (values.condition(producer.when) !== false) this.pending.add(event);
        }
        for (const occurrence of this.pending) {
            if (this.mayPublish(occurrence) || this.mayReact(occurrence)) return true;
        }
        return false;
    }

    private mayPublish(occurrence: EventSyntax): boolean {
        for (const projection of this.owner.projections) {
            if (projection.readModel === null || !projection.blocks.some(block => block.kind === 'FromSyntax' && block.events.some(event => this.declarations.event(event.event, this.owner) === occurrence))) continue;
            const published = this.declarations.event(projection.readModel, this.owner);
            if (published === this.expected) return true;
            if (published !== null) this.pending.add(published);
        }
        return false;
    }

    private mayReact(occurrence: EventSyntax): boolean {
        return this.owner.reactions.some(reaction => reaction.triggers.some(trigger => trigger.source.kind === 'NamedTriggerSourceSyntax' &&
            this.declarations.event(trigger.source.name, this.owner) === occurrence && this.mayFollowTrigger(trigger)));
    }

    private mayFollowTrigger(trigger: ReactionTriggerSyntax): boolean {
        return dependencySourcesOf(trigger).implementation === true || trigger.produces.some(producer => this.mayProduce(producer.event)) ||
            trigger.invokes.some(invocation => [...(invocation.onRefused ?? []), ...(invocation.branches ?? [])].some(branch => branch.produces.some(producer => this.mayProduce(producer.event)))) ||
            trigger.invokes.some(invocation => this.mayInvoke(invocation.command));
    }

    private mayInvoke(command: string): boolean {
        const target = this.declarations.resolve(command, this.owner, commandsOf);
        if (target === null || target.node.handler != null) return true;
        if (this.invoked.has(target.node)) return false;
        this.invoked.add(target.node);
        const { productions } = this.declarations;
        return target.slice === this.owner && target.node.produces.some(producer =>
            productions.resolve(producer.event, this.owner).kind === AuthoringProductionKind.Ambiguous ||
            productions.isEventProduction(producer, this.owner) && this.mayProduce(producer.event));
    }

    private mayProduce(name: string): boolean {
        const produced = this.declarations.event(name, this.owner);
        if (produced === null || produced === this.expected) return true;
        this.pending.add(produced);
        return false;
    }
}
