// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { AuthoringProductionKind } from '../Syntax/AuthoringProductionResolver';
import { CommandSyntax } from '../Syntax/Commands';
import { EventSyntax, PropertySyntax } from '../Syntax/Declarations';
import { dependencySourcesOf } from '../Syntax/DependencySources';
import { ProducesSyntax } from '../Syntax/Reactions';
import { SpecificationEventSyntax, SpecificationQueryResultSyntax, SpecificationQuerySyntax, SpecificationSyntax, SpecificationTriggerSyntax } from '../Syntax/Specifications';
import { SliceSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';
import { ProjectionShapes } from './ProjectionShapes';
import { RefusalDeclarations } from './RefusalDeclarations';
import { SpecificationAssignmentValidator } from './SpecificationAssignmentValidator';
import { SpecificationCommandValues } from './SpecificationCommandValues';
import { commandsOf, SpecificationOccurrenceReachability } from './SpecificationOccurrenceReachability';
import { scenarioBodies, validateScenarioReferences } from './ScenarioReferenceValidator';

const queriesOf = (slice: SliceSyntax) => slice.queries;
const hostTriggers = new Set(['Startup', 'Shutdown']);

/** Validate specification consistency using only statically known declarations and values. */
export function validateSpecificationConsistency(declarations: RefusalDeclarations, shapes: ProjectionShapes, context: ParserContext, deferImportedExampleTypes: boolean): void {
    const validator = new SpecificationConsistencyValidator(declarations, shapes, context);
    const { application } = declarations;
    // Editor fragments may not contain the imported declarations. Resolved assertions still get
    // type-checked; negative proofs that require the entire declaration inventory wait for assembly.
    const incomplete = deferImportedExampleTypes && (application.fileImports.length > 0 || application.modules.some(module => module.fileImports.length > 0 || hasFeatureImports(module.features)));
    validateScenarioReferences(declarations, shapes, context, incomplete);
    validator.validateValues();
    if (!incomplete) validator.validateOutcomes();
    validator.validateActions(incomplete);
}

function hasFeatureImports(features: RefusalDeclarations['application']['modules'][number]['features']): boolean {
    return features.some(feature => feature.fileImports.length > 0 || hasFeatureImports(feature.features));
}

class SpecificationConsistencyValidator {
    private readonly assignments: SpecificationAssignmentValidator;

    constructor(private readonly declarations: RefusalDeclarations, private readonly shapes: ProjectionShapes, private readonly context: ParserContext) {
        this.assignments = new SpecificationAssignmentValidator(declarations, shapes, context);
    }

    validateValues(): void {
        for (const { slice, scope } of this.declarations.slices) {
            for (const specification of slice.specifications) this.validateValuesOf(specification, slice, scope);
        }
        for (const { body, scope } of scenarioBodies(this.declarations.application)) {
            for (const query of body.thenQueries ?? []) this.validateQueryValues(scope, query, query.results);
        }
    }

    private validateValuesOf(specification: SpecificationSyntax, slice: SliceSyntax, scope: readonly string[]): void {
        if (specification.when !== null) {
            const command = this.declarations.resolve(specification.when.commandType, slice, commandsOf);
            this.assignments.validate(specification.when.values, command?.node.properties ?? null);
        }
        for (const step of [...specification.given, ...specification.thenEvents]) {
            this.assignments.validate(step.values, this.declarations.event(step.eventType, slice)?.properties ?? null);
        }
        for (const step of [...specification.givenReadModels, ...specification.thenReadModels]) {
            this.assignments.validate(step.properties, this.shapes.viewProperties(step.name, scope));
        }
        for (const query of specification.thenQueries ?? []) this.validateQueryValues(scope, query, query.results);
    }

    validateOutcomes(): void {
        for (const { slice } of this.declarations.slices) {
            this.validateInvocations(slice);
            for (const specification of slice.specifications) this.validateCommandOutcomes(slice, specification);
        }
    }

    private validateInvocations(slice: SliceSyntax): void {
        if (!slice.specifications.some(specification => (specification.thenInvocations?.length ?? 0) > 0)) return;
        const triggers = slice.reactions.flatMap(reaction => reaction.triggers);
        if (triggers.some(trigger => dependencySourcesOf(trigger).implementation)) return;
        const invoked = new Set(triggers.flatMap(trigger => trigger.invokes.map(invocation => this.declarations.resolve(invocation.command, slice, commandsOf)?.node)));
        for (const specification of slice.specifications) for (const expected of specification.thenInvocations ?? []) {
            const command = this.declarations.resolve(expected.command, slice, commandsOf);
            if (command === null || invoked.has(command.node)) continue;
            this.context.error(DiagnosticCodes.UnreachableSpecificationInvocation, `Specification '${specification.name}' states 'then invokes ${expected.command}', but no reaction of its slice '${slice.name}' invokes '${command.node.name}'`, expected.location);
        }
    }

    validateActions(incomplete: boolean): void {
        const { application, slices } = this.declarations;
        const triggers = new Map((application.declaredTriggers ?? []).map(trigger => [trigger.name, trigger]));
        const captures = new Set(slices.flatMap(({ slice }) => slice.captures.map(capture => capture.name)));
        const specifications = slices.flatMap(({ slice, scope }) => slice.specifications.map(body => ({ body, scope })));
        for (const { body: specification, scope } of [...specifications, ...scenarioBodies(application)]) {
            if (specification.whenQuery !== null) this.validateQueryValues(scope, specification.whenQuery, specification.thenResults);
            if (specification.whenTrigger != null) {
                const trigger = triggers.get(specification.whenTrigger.trigger);
                const values = trigger === undefined ? undefined : [...trigger.data.map(property => property.name), ...(trigger.untypedValues ?? [])];
                this.validateTrigger(specification.whenTrigger, values, incomplete);
            }
            if (!incomplete) this.validateCaptures(specification, captures);
        }
    }

    private validateCaptures(specification: SpecificationSyntax, captures: ReadonlySet<string>): void {
        for (const step of [...(specification.givenCaptures ?? []), specification.whenCapture]) {
            if (step == null || captures.has(step.capture)) continue;
            this.context.warning(DiagnosticCodes.UnknownSpecificationCapture, `Unknown capture '${step.capture}' - declare it with 'capture ${step.capture}' in a slice`, step.location);
        }
    }

    private validateQueryValues(from: readonly string[], step: Pick<SpecificationQuerySyntax, 'query' | 'arguments'>, results: readonly SpecificationQueryResultSyntax[]): void {
        const resolved = this.declarations.resolveInScope(step.query, from, queriesOf);
        if (resolved === null) return;
        const query = resolved.node;
        const parameters = [...(query.by === null ? [] : [query.by]), ...(query.byParts ?? []), ...query.filters];
        this.assignments.validate(step.arguments, parameters.map((parameter): PropertySyntax => ({ ...parameter, kind: 'PropertySyntax', isIdentifier: false })));
        const scope = this.declarations.scopeOf(resolved.slice);
        for (const result of results) this.assignments.validate(result.properties, this.shapes.viewProperties(query.returnType.name, scope));
    }

    private validateCommandOutcomes(slice: SliceSyntax, specification: SpecificationSyntax): void {
        if (specification.when === null || specification.thenEvents.length === 0) return;
        const resolved = this.declarations.resolve(specification.when.commandType, slice, commandsOf);
        if (resolved === null || resolved.node.handler != null || resolved.node.produces.length === 0) return;
        const { node: command, slice: owner } = resolved;
        const roots = this.commandRoots(command, owner);
        if (roots === null) return;
        const values = new SpecificationCommandValues(command, specification.when, this.declarations);
        for (const assertion of specification.thenEvents) this.validateOutcome(assertion, slice, owner, values, roots);
    }

    private commandRoots(command: CommandSyntax, owner: SliceSyntax): ReadonlyMap<ProducesSyntax, EventSyntax> | null {
        const { productions } = this.declarations;
        const roots = new Map<ProducesSyntax, EventSyntax>();
        for (const producer of command.produces) {
            if (productions.resolve(producer.event, owner).kind === AuthoringProductionKind.Ambiguous) return null;
            if (!productions.isEventProduction(producer, owner)) continue;
            const event = this.declarations.event(producer.event, owner);
            if (event === null) return null;
            roots.set(producer, event);
        }
        return roots;
    }

    private validateOutcome(assertion: SpecificationEventSyntax, slice: SliceSyntax, owner: SliceSyntax, values: SpecificationCommandValues, roots: ReadonlyMap<ProducesSyntax, EventSyntax>): void {
        const event = this.declarations.event(assertion.eventType, slice);
        if (event === null) return;
        if ([...roots].some(([producer, root]) => root === event && !values.contradicts(producer, assertion, event))) return;
        if (new SpecificationOccurrenceReachability(owner, event, this.declarations).mayFollowCommand(values, roots)) return;
        this.context.error(DiagnosticCodes.UnreachableSpecificationOutcome, `Specification outcome '${assertion.eventType}' cannot be produced by '${values.command.name}' from the stated 'when' values under its declared mappings`, assertion.location);
    }

    private validateTrigger(action: SpecificationTriggerSyntax, names: readonly string[] | undefined, incomplete: boolean): void {
        const values = names ?? (hostTriggers.has(action.trigger) ? [] : undefined);
        if (values === undefined) {
            if (!incomplete) this.context.warning(DiagnosticCodes.UnknownSpecificationTrigger, `Unknown trigger '${action.trigger}' - declare it with 'trigger ${action.trigger}'`, action.location);
            return;
        }
        for (const value of action.values) {
            if (!values.includes(value.property)) this.context.warning(DiagnosticCodes.UnknownSpecificationTrigger, `Trigger '${action.trigger}' carries no value '${value.property}'`, value.location);
        }
    }
}
