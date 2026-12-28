// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { primitiveMemberType } from '../Diagnostics/DiagnosticGuidance';
import { nameSuggestionSuffix, suggestName } from '../Diagnostics/NameSuggestions';
import { dependencySourcesOf } from '../Syntax/DependencySources';
import { ApplicationSyntax } from '../Syntax/Structure';
import { CommandSyntax } from '../Syntax/Commands';
import { ParserContext } from './ParserContext';
import { primitiveTypeNames, primitiveTypeNamesIn } from './PrimitiveNames';

const primitives = new Set(primitiveTypeNames);

// A read model has an identity; only primitives, concepts, top-level types and imported names
// belong to the reusable value-type namespace. Validate after file composition.
export function validateReadModelMemberTypes(application: ApplicationSyntax, context: ParserContext): void {
    const types = new Set([
        ...primitives,
        ...application.concepts.map(concept => concept.name),
        ...application.types.map(type => type.name),
        ...application.imports.map(imported => imported.qualifiedName.split('.').at(-1)!),
    ]);
    const slices = context.productions(application).slices.map(({ slice }) => slice);
    const models = slices.flatMap(slice => slice.readModels);
    validateCommandPropertyTypes(slices.flatMap(slice => slice.commands), types, context);
    const readModels = new Set([
        ...models.map(model => model.name),
        ...slices.flatMap(slice => (dependencySourcesOf(slice).reducers ?? []).map(reducer => reducer.readModel)),
        ...slices.flatMap(slice => slice.projections.flatMap(projection => {
            const variants = projection.blocks.filter(block => block.kind === 'ProjectionVariantSyntax');
            return variants.length > 0 ? variants.map(variant => variant.name) : [projection.readModel ?? projection.name];
        })),
    ]);
    for (const model of models) {
        for (const property of model.properties.filter(property => !types.has(property.type.name) && readModels.has(property.type.name))) {
            const name = property.type.name;
            const suggestion = suggestName(name, types);
            const punctuation = suggestion === undefined ? '.' : `; did you mean '${suggestion}'?`;
            const guidance = memberGuidance(property.name, suggestion, primitiveTypeNamesIn(application));
            context.report({
                severity: 'error', code: DiagnosticCodes.InvalidSemanticBinding,
                message: `Read model '${model.name}' member '${property.name}' references unsupported type '${name}'${punctuation} Use a primitive, concept or top-level 'type'; read-model shapes and slice-local 'type' declarations are not member types.`,
                location: property.type.location, arguments: {}, ...guidance,
            });
        }
    }
}

function memberGuidance(member: string, suggestion: string | undefined, available: readonly string[]): { guidance?: ReturnType<typeof primitiveMemberType> } {
    return suggestion !== undefined && available.includes(suggestion) ? { guidance: primitiveMemberType(member, suggestion) } : {};
}

function validateCommandPropertyTypes(commands: readonly CommandSyntax[], types: ReadonlySet<string>, context: ParserContext): void {
    for (const command of commands) {
        for (const property of command.properties) {
            const name = property.type.name;
            if (types.has(name)) continue;
            const message = name === 'optional'
                ? `Unknown type 'optional' on '${property.name}' of command '${command.name}' - did you forget the type before 'optional'?`
                : `Unknown type '${name}' on '${property.name}' of command '${command.name}' - declare it with 'concept ${name} : <Primitive>' or 'type ${name}'${nameSuggestionSuffix(name, types)}`;
            context.warning(DiagnosticCodes.UnknownType, message, property.location);
        }
    }
}
