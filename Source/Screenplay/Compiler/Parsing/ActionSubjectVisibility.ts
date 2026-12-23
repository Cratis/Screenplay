// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { ScreenActionSyntax, ScreenDataSyntax, ScreenDirectiveSyntax, ScreenNeedSyntax } from '../Syntax/Screens';

export type ActionSubjectData = ScreenDataSyntax | ScreenNeedSyntax;

export interface ActionSubjectVisibility {
    readonly data: readonly ActionSubjectData[];
    readonly tables: readonly string[];
    readonly interactionData: readonly ScreenDataSyntax[];
}

function subjectName(data: ActionSubjectData): string {
    return data.kind === 'ScreenNeedSyntax' ? data.alias ?? data.type.name : data.type.name;
}

// The data and tables inside a container: its own where it has any, otherwise those it inherits.
export function visibleWithin<T extends ActionSubjectVisibility>(directives: readonly ScreenDirectiveSyntax[], inherited: T): T {
    const local = directives.filter((node): node is ActionSubjectData => node.kind === 'ScreenDataSyntax' || node.kind === 'ScreenNeedSyntax');
    const queries = local.filter((node): node is ScreenDataSyntax => node.kind === 'ScreenDataSyntax');
    const tables = directives.filter((node): node is Extract<ScreenDirectiveSyntax, { kind: 'ScreenTableSyntax' }> => node.kind === 'ScreenTableSyntax').map(node => node.target);
    return { ...inherited, data: local.length > 0 ? local : inherited.data, tables: tables.length > 0 ? tables : inherited.tables,
        interactionData: queries.length > 0 ? queries : inherited.interactionData };
}

// An explicit 'for item' acts on the one collection data a table in scope shows; anything else keeps the nearest data.
export function itemSubjects(authored: ScreenActionSyntax['subject'], data: readonly ActionSubjectData[], tables: readonly string[]): readonly ActionSubjectData[] {
    if (authored !== 'Item' || data.length <= 1) return data;
    const shown = data.filter(entry => entry.type.isCollection && tables.includes(subjectName(entry)));
    return shown.length === 1 ? shown : data;
}

export function unresolvedSubjectMessage(subjects: readonly ActionSubjectData[], guarded: boolean): string {
    if (guarded) return "A guarded action requires exactly one nearest 'data' subject; no data or equally near data bindings leave 'item' unresolved";
    if (subjects.length <= 1) return "Action 'for item' requires one resolvable data subject - no item binding is inferred";
    const candidates = subjects.map(data => `${subjectName(data)}${data.type.isCollection ? '[]' : ''}`).join(', ');
    return `Action 'for item' is ambiguous between data ${candidates} - keep exactly one data (or a table over exactly one collection data) in the action's container, or move the action into a section beside the data it acts on`;
}
