// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { SourceLocation } from '../Diagnostics/SourceLocation';
import { RefusalDeclarations } from '../Parsing/RefusalDeclarations';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import { PropertyChoiceSyntax, ToolbarButtonSyntax, ToolbarItemSyntax } from '../Syntax/Screens';
import { ApplicationSyntax, SliceSyntax } from '../Syntax/Structure';
import { SyntaxNode } from '../Syntax/SyntaxNode';

type Invoker = ToolbarButtonSyntax | ToolbarItemSyntax;
type ChoiceMember = 'property' | 'query' | 'show';

const queries = (slice: SliceSyntax) => slice.queries;
const readModels = (slice: SliceSyntax) => slice.readModels ?? [];
const commands = (slice: SliceSyntax) => slice.commands;

/** Resolves a choice's input, query, or display field from the owning invoker, not by global name. */
export function propertyChoiceDefinition(application: ApplicationSyntax, location: SourceLocation, member: ChoiceMember) {
    const declarations = new RefusalDeclarations(application);
    const matches: { name: string; location: SourceLocation }[] = [];
    for (const { slice, scope } of declarations.slices) {
        class ChoiceWalker extends ScreenplaySyntaxWalker {
            override visitNode(node: SyntaxNode): void {
                if (!isInvoker(node)) return;
                const choice = node.choices?.find(choice => choice.location.line === location.line && choice.location.path === location.path);
                if (choice === undefined) return;
                const target = resolveMember(declarations, scope, node, choice, member);
                if (target !== undefined) matches.push(target);
            }
        }
        new ChoiceWalker().visitSlice(slice);
    }
    return unique(matches);
}

function isInvoker(node: SyntaxNode): node is Invoker {
    return node.kind === 'ToolbarButtonSyntax' || node.kind === 'ToolbarItemSyntax';
}

function resolveMember(declarations: RefusalDeclarations, scope: readonly string[], host: Invoker, choice: PropertyChoiceSyntax, member: ChoiceMember) {
    if (member === 'property') {
        const command = resolveCommand(declarations, scope, host);
        return unique(command?.properties.filter(input => !input.isGenerated && input.name === choice.property) ?? []);
    }
    const query = declarations.resolveInScope(choice.query, scope, queries);
    if (member === 'query' || query === null) return query?.node;
    const view = declarations.resolve(query.node.returnType.name, query.slice, readModels);
    return unique(view?.node.properties.filter(field => field.name === choice.show) ?? []);
}

function resolveCommand(declarations: RefusalDeclarations, scope: readonly string[], host: Invoker) {
    if (host.kind === 'ToolbarItemSyntax') return declarations.resolveInScope(host.target, scope, commands)?.node;
    if (host.slice == null) return undefined;
    const reference = host.slice;
    const length = reference.split('.').length;
    const target = unique(declarations.slices.filter(entry => entry.scope.slice(-length).join('.') === reference))?.slice;
    return target?.type === 'StateChange' ? unique(target.commands) : undefined;
}

function unique<T>(items: readonly T[]): T | undefined {
    return items.length === 1 ? items[0] : undefined;
}
