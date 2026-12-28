// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { PropertySyntax, ReadModelSyntax } from '../Syntax/Declarations';
import { QuerySyntax } from '../Syntax/Queries';
import { SliceSyntax } from '../Syntax/Structure';
import { ordinalIgnoreCaseKey } from '../Text/ordinalIgnoreCaseKey';

export function identifierNames(model: ReadModelSyntax, owner: SliceSyntax): readonly string[] {
    const explicit = model.properties.filter(property => property.isKey).map(property => property.name);
    if (explicit.length > 0) return explicit;
    const queries = queriesReturning(model, owner);
    const identifiers = queryIdentifiers(queries, false);
    if (identifiers.length > 0) return identifiers;
    return queries.some(isAdmittedListQuery) ? conventionalIdentifiers(model, queries) : [];
}

/**
 * Finds an identifier inferred only because lists are looked up by the other '*Id' properties, when the read model's name does not support the choice.
 */
export function doubtfulIdentifier(model: ReadModelSyntax, owner: SliceSyntax): { chosen: PropertySyntax; leftOut: readonly string[] } | undefined {
    const names = identifierNames(model, owner);
    if (names.length !== 1 || model.properties.some(property => property.isKey)) return undefined;
    if (queryIdentifiers(queriesReturning(model, owner), false).length > 0) return undefined;
    const leftOut = conventionalNames(model).filter(name => name !== names[0]);
    if (leftOut.length === 0 || (isNamedAfter(model, names[0]) && !leftOut.some(name => isNamedAfter(model, name)))) return undefined;
    return { chosen: model.properties.find(property => property.name === names[0])!, leftOut };
}

function isNamedAfter(model: ReadModelSyntax, identifier: string): boolean {
    return ordinalIgnoreCaseKey(model.name).includes(ordinalIgnoreCaseKey(identifier.slice(0, -2)));
}

function queriesReturning(model: ReadModelSyntax, owner: SliceSyntax): readonly QuerySyntax[] {
    return owner.queries.filter(query => query.returnType.name.split('.').at(-1) === model.name);
}

function conventionalNames(model: ReadModelSyntax): readonly string[] {
    return [...new Set(model.properties.map(property => property.name).filter(name => name.endsWith('Id')))];
}

function queryIdentifiers(queries: readonly QuerySyntax[], collection: boolean): readonly string[] {
    return [...new Set(queries.filter(query => query.by !== null)
        .filter(query => query.returnType.isCollection === collection).map(query => query.by!.name))];
}

function isAdmittedListQuery(query: QuerySyntax): boolean {
    return query.returnType.isCollection && query.by?.source == null && query.filters.every(filter => filter.source === null) && query.scope == null;
}

function conventionalIdentifiers(model: ReadModelSyntax, queries: readonly QuerySyntax[]): readonly string[] {
    const collectionKeys = new Set(queryIdentifiers(queries, true));
    const conventional = conventionalNames(model);
    const outsideCollectionKeys = conventional.filter(name => !collectionKeys.has(name));
    return outsideCollectionKeys.length === 1 ? outsideCollectionKeys : conventional;
}
