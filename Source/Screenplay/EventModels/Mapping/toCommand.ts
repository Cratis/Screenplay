// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { dependencySourcesOf, AuthoringProductionKind, OperationPhaseSyntax, OperationSyntax, CommandSyntax, ValidationRuleSyntax } from '@cratis/screenplay-compiler';
import { CommandItemDocument, CommandRuleDocument } from '../Document/EventModelDocument';
import { SchemaSynthesizer } from '../Schemas/SchemaSynthesizer';
import { SliceScope } from './SliceScope';
import { EventOwners } from './EventOwners';
import { expressionText } from './expressionText';
import { proseOf } from './proseOf';

// The rule kinds the board has an equivalent for, by the name it shows. Equal, NotEqual, the element-wise
// rules and named rules have none and are left out rather than mapped onto their nearest neighbor - the
// same choice Studio makes. A rule whose operand is not a literal is left out too: it names something
// resolved while the application runs, and a board rule holds a fixed value.
const ruleTypes: Partial<Record<ValidationRuleSyntax['rule'], string>> = {
    NotEmpty: 'NotEmpty',
    Min: 'MinLength',
    Max: 'MaxLength',
    Length: 'Length',
    GreaterThan: 'GreaterThan',
    GreaterThanOrEqual: 'GreaterThanOrEqual',
    LessThan: 'LessThan',
    LessThanOrEqual: 'LessThanOrEqual',
    Matches: 'Matches',
    Contains: 'Contains',
    NotContains: 'NotContains',
    StartsWith: 'StartsWith',
    EndsWith: 'EndsWith',
};

const commandHandlerDetails = 'Command handler: ESM v23 requires unconditional produces. Pending intent reports PLAY0695; a resolved nonempty, language-tagged attached body does not. Result contract v1; reference execution is Unsupported (ImplementationBody), not body execution. Target admission is separate. Unconstrained or unresolved attachments remain unadmitted.';

export function toCommand(command: CommandSyntax, scope: SliceScope, schemas: SchemaSynthesizer, owners?: EventOwners): CommandItemDocument {
    return {
        id: scope.idOf('command', command.name),
        name: command.name,
        ...proseOf(command),
        schema: schemas.forProperties(command.properties.filter(property => !property.isGenerated)),
        stateSchema: {},
        logicDescription: [detailsOf(command), command.handler && !command.stream ? commandHandlerDetails : '', readsDetails(command), routeDetails(command, owners), operationDetails(command, owners)].filter(Boolean).join('\n\n'),
        rules: rulesOf(command),
    };
}

function operationDetails(command: CommandSyntax, owners?: EventOwners): string {
    const slice = owners?.productions?.slices.find(entry => entry.slice.commands.includes(command))?.slice;
    if (!slice || !owners?.productions) return '';
    const productions = command.produces.map((production, index) => ({ production, index, resolution: owners.productions!.resolve(production.event, slice) }));
    const operations = productions.filter(entry => entry.production.inlineOperation != null || entry.resolution.kind === AuthoringProductionKind.Operation ||
        entry.resolution.candidates.some(candidate => candidate.kind === AuthoringProductionKind.Operation));
    const specs = slice.specifications.filter(specification => specification.when?.commandType === command.name)
        .flatMap(specification => [
            ...(specification.givenOperationFailures ?? []).map(step => `${specification.name}: given operation ${step.operation} fails`),
            ...(specification.thenOperations ?? []).map(step => `${specification.name}: then operation ${step.operation}${step.values.map(value => `\n  ${value.property} = ${expressionText(value.source)}`).join('')}`),
            ...(specification.thenCompensated ?? []).map(step => `${specification.name}: then compensated ${step.operation}`)
        ]);
    if (operations.length === 0 && specs.length === 0) return '';
    const phase = (name: string, value: OperationPhaseSyntax | null) => `${name}: ${!value ? 'not declared' : value.file ? `file ${value.file.path}` : value.code ? `inline ${value.code.language}` : 'pending'}${value?.description ? ` — ${value.description}` : ''}${value?.implementation?.hints.map(hint => `\n  hint: ${hint.text}`).join('') ?? ''}`;
    return ['Syntax-only operation intent: not admitted by any supported executable model (ESM) version yet (PLAY0268) (#301).',
        'Authored productions\n' + productions.map(entry => `${entry.index + 1}. ${entry.resolution.kind[0].toUpperCase() + entry.resolution.kind.slice(1)}: ${entry.production.event}`).join('\n'),
        ...operations.map(entry => {
            const operation = entry.production.inlineOperation ?? (entry.resolution.kind === AuthoringProductionKind.Operation ? entry.resolution.declaration?.node as OperationSyntax : undefined);
            if (!operation) return `${entry.production.event}: ambiguous declaration kind; no operation selected.`;
            const systems = owners.systems.filter(system => system.name === operation.uses);
            return [`Operation ${operation.name}`, operation.description ?? '', `Uses ${operation.uses}${systems.length === 1 && systems[0].description ? ` — ${systems[0].description}` : ''}`,
                ...operation.inputs.map(input => `${input.name}: ${input.type.name}${input.type.isCollection ? '[]' : ''}${input.type.isOptional ? ' optional' : ''}`),
                ...entry.production.mappings.map(mapping => `${mapping.property} = ${expressionText(mapping.source)}`),
                phase('execute', operation.execute), phase('compensate', operation.compensate)].filter(Boolean).join('\n');
        }), ...specs].join('\n\n').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
}

function routeDetails(command: CommandSyntax, owners?: EventOwners): string {
    const prefixOf = (target: { readonly eventSource: string; readonly stream: string }) => owners?.streamIdPrefixOf(target.eventSource, target.stream);
    const escape = (text: string) => text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
    if ((command.streamCandidates ?? []).some(candidate => candidate.propertyCandidate != null)) return 'Ambiguous stream/property authoring: no route selected (PLAY0505).';
    if ((command.streamCandidates ?? []).length > 0) return 'Conflicting authored stream routes: no effective route selected.';
    const route = command.stream;
    const overrides = command.produces.filter(production => production.stream != null).map(production => {
        const override = production.stream!;
        const id = override.streamId ? expressionText(override.streamId.source) : override.streamIdParts.map(part => `${part.property} = ${expressionText(part.source)}`).join(', ');
        const prefix = prefixOf(override);
        return `Produces ${production.event}: ${override.eventSource}.${override.stream}${id ? `; stream id: ${id}` : ''}${prefix === undefined ? '' : `; stream id prefix: ${JSON.stringify(prefix)}`} (ESM ${prefix === undefined ? 'v10' : 'v89'}, replaces the whole route)`;
    });
    if (!route) return escape(overrides.join('\n'));
    const prefix = prefixOf(route);
    return escape([`Authored stream: ${route.eventSource}.${route.stream}`,
        route.streamId ? `Stream id: ${expressionText(route.streamId.source)}` : route.streamIdParts.length > 0 ? `Stream id: ${route.streamIdParts.map(part => `${part.property} = ${expressionText(part.source)}`).join(', ')}` : '',
        prefix === undefined ? '' : `Stream id prefix: ${JSON.stringify(prefix)}`,
        command.handler ? commandHandlerDetails :
            [route.streamId?.source, ...route.streamIdParts.map(part => part.source)].some(source => source?.kind === 'PathExpressionSyntax' && source.path.includes('.')) ?
                'Property paths remain unadmitted (PLAY0268).' :
                `Admitted by ESM ${prefix === undefined ? 'v8' : 'v89'}: direct required, non-generated properties or literals. Other unadmitted constructs still prevent binding.`,
        'This classification does not supply an identity destination.',
        ...overrides
    ].filter(Boolean).join('\n'));
}

function readsDetails(command: CommandSyntax): string {
    return (dependencySourcesOf(command).reads ?? []).filter(read => (read.byParts?.length ?? 0) > 0 || read.message !== undefined).map(read => `Reads ${read.readModel}${read.alias ? ` as ${read.alias}` : ''}${(read.byParts?.length ?? 0) > 0 ? ` by ${read.byParts!.map(part => `${part.property} = ${expressionText(part.source)}`).join(', ')}` : ''}${read.message === undefined ? '' : ` message ${read.message.startsWith('$strings.') ? read.message : JSON.stringify(read.message)}`}`).join('\n');
}

function detailsOf(command: CommandSyntax): string {
    const generated = command.properties.filter(property => property.isGenerated);
    if (generated.length === 0 && command.response == null) return command.description ?? '';
    const sections = [command.description ?? '', 'Generated values and responses: executable as ESM v7. Generated values require fixtures in reference execution; other unadmitted constructs still prevent binding.'];
    if (generated.length > 0) sections.push(`Generated values (not request inputs)\n${generated.map(property => `${property.name}: ${property.type.name}${property.isIdentifier ? ' (identifier)' : ''}`).join('\n')}`);
    const response = command.response;
    if (response?.kind === 'ScalarCommandResponseSyntax') sections.push(`Returns\n${response.source.property}`);
    if (response?.kind === 'RecordCommandResponseSyntax') {
        const properties = new Map(command.properties.map(property => [property.name, property]));
        sections.push(`Returns\n${response.fields.map(field => {
            const type = field.type ?? properties.get(field.source.property)?.type;
            return `${field.name}${type ? `: ${type.name}${type.isOptional ? ' optional' : ''}` : ''} = ${field.source.property}`;
        }).join('\n')}`);
    }
    return sections.filter(Boolean).join('\n\n');
}

function rulesOf(command: CommandSyntax): CommandItemDocument['rules'] {
    const byProperty = new Map<string, CommandRuleDocument[]>();
    for (const validate of command.validations) {
        if (validate.kind !== 'DeclarativeValidateSyntax') {
            continue;
        }
        for (const rule of validate.rules) {
            const carried = toRule(rule);
            if (carried !== undefined && rule.property.trim().length > 0) {
                byProperty.set(rule.property, [...(byProperty.get(rule.property) ?? []), carried]);
            }
        }
    }
    return [...byProperty].map(([propertyName, rules]) => ({ propertyName, rules }));
}

function toRule(rule: ValidationRuleSyntax): CommandRuleDocument | undefined {
    const ruleType = ruleTypes[rule.rule];
    if (ruleType === undefined || (rule.rule !== 'NotEmpty' && rule.value?.kind !== 'LiteralExpressionSyntax')) {
        return undefined;
    }
    return { errorMessage: rule.message ?? '', ruleType };
}
