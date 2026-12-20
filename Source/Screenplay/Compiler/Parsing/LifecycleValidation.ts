// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { ConditionSyntax } from '../Syntax/Conditions';
import { ReadModelSyntax } from '../Syntax/Declarations';
import { dependencySourcesOf } from '../Syntax/DependencySources';
import { eventDeclarations } from '../Syntax/EventDeclarations';
import { ApplicationSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';

// The lifecycle name inventory follows C# DocumentNames: names are document-wide and imports
// contribute their short name. Only an explicit read model supplies a shape for property checks.
export class LifecycleNames {
    readonly readModels: ReadonlySet<string>;
    readonly events: ReadonlySet<string>;
    readonly commands: ReadonlySet<string>;
    readonly shapes: ReadonlyMap<string, ReadModelSyntax>;
    readonly approvers: ReadonlySet<string>;

    constructor(readonly application: ApplicationSyntax) {
        const slices = new AuthoringProductionResolver(application).slices.map(({ slice }) => slice);
        const imported = application.imports.map(entry => shortName(entry.qualifiedName));
        this.shapes = firstByName(slices.flatMap(slice => slice.readModels));
        this.readModels = new Set([
            ...this.shapes.keys(),
            ...slices.flatMap(slice => slice.projections.flatMap(projection => {
                const variants = projection.blocks.filter(block => block.kind === 'ProjectionVariantSyntax');
                return variants.length > 0 ? variants.map(variant => variant.name) : [projection.readModel ?? projection.name];
            })),
            ...slices.flatMap(slice => (dependencySourcesOf(slice).reducers ?? []).map(reducer => reducer.readModel)),
            ...imported,
        ]);
        this.events = new Set([...slices.flatMap(slice => eventDeclarations(slice).map(event => event.name)), ...imported]);
        this.commands = new Set([...slices.flatMap(slice => slice.commands.map(command => command.name)), ...imported]);
        this.approvers = new Set([...application.personas.map(persona => persona.name), ...(application.policies ?? []).map(policy => policy.name)]);
    }

    checkCondition(condition: ConditionSyntax, model: string, location: SourceLocation, context: ParserContext, resultNodes?: ReadonlySet<string>): void {
        const shape = this.shapes.get(model);
        if (shape === undefined) return;
        const known = new Set(shape.properties.map(property => property.name));
        for (const property of new Set(propertiesOf(condition))) {
            if (known.has(property) || resultNodes?.has(property)) continue;
            context.error(DiagnosticCodes.UnknownConditionProperty, `Condition reads '${property}', which read model '${model}' does not have.`, location);
        }
    }
}

export function firstByName<T extends { readonly name: string }>(entries: readonly T[]): Map<string, T> {
    const first = new Map<string, T>();
    for (const entry of entries) if (!first.has(entry.name)) first.set(entry.name, entry);
    return first;
}

const shortName = (name: string): string => name.slice(name.lastIndexOf('.') + 1);

export const knowsShortOrFullName = (names: ReadonlySet<string>, name: string): boolean => names.has(name) || names.has(shortName(name));

export function reachableFrom(starts: Iterable<string>, successors: (name: string) => Iterable<string>): ReadonlySet<string> {
    const reached = new Set(starts);
    // A Set iterator also visits newly added entries, giving breadth-first discovery without a second queue.
    for (const name of reached) for (const target of successors(name)) reached.add(target);
    return reached;
}

function* propertiesOf(condition: ConditionSyntax): Iterable<string> {
    if (condition.kind === 'LogicalConditionSyntax') {
        yield* propertiesOf(condition.left);
        yield* propertiesOf(condition.right);
        return;
    }
    for (const operand of [condition.left, condition.right.kind === 'PathExpressionSyntax' ? condition.right.path : '']) {
        // C# uses char.IsLetter / IsLetterOrDigit on individual UTF-16 code units.
        if (/^[\p{L}_]/u.test(operand) && !/[^\p{L}\p{Nd}_.]/u.test(operand) && !/[\uD800-\uDFFF]/.test(operand)) {
            yield operand.split('.')[0];
        }
    }
}
