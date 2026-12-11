// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { parseForAuthoring } from '../ScreenplayCompiler';
import { ScreenComponentSyntax, ScreenDataSyntax, ScreenTableSyntax, ScreenToolbarSyntax } from '../Syntax/Screens';

const at = (line: number, column: number) => ({ line, column, path: 'Document.play' });

function parseScreen(...body: string[]) {
    const result = parseForAuthoring(['screen Catalog', ...body].join('\n'), 'Document.play', undefined, false);
    return {
        directives: result.value.screens![0].directives,
        diagnostics: result.diagnostics.map(({ code, location }) => [code, location]),
    };
}

describe('when recovering from invalid screen directives', () => {
    it('should keep the first button opening and confirmation but the last item confirmation', () => {
        const { directives, diagnostics } = parseScreen(
            '  toolbar actions',
            '    button details title $strings.details opens in slot detail opens drawer',
            '      confirm "First?"',
            '      confirm "Second?"',
            '        runs',
            '    item browse navigate to Details',
            '      confirm "First?"',
            '      confirm "Second?"',
        );
        const toolbar = directives[0] as ScreenToolbarSyntax;
        ({ buttons: toolbar.buttons, items: toolbar.items, diagnostics }).should.deep.equal({
            buttons: [{ kind: 'ToolbarButtonSyntax', id: 'details', title: '$strings.details', opens: 'Slot', opensSlot: 'detail', confirm: 'First?', location: at(3, 5) }],
            items: [{ kind: 'ToolbarItemSyntax', name: 'browse', syntaxKind: 'Navigate', target: 'Details', label: null, icon: null, confirm: 'Second?', parameters: [], presentation: [], location: at(7, 5) }],
            diagnostics: [[DiagnosticCodes.InvalidToolbarButton, at(3, 5)], [DiagnosticCodes.InvalidToolbarButton, at(5, 7)]],
        });
    });

    it('should retain valid filters and leave the next non-filter directive to the screen', () => {
        const { directives, diagnostics } = parseScreen(
            '  data Product[] via query Products',
            '    filter stock = 3',
            '    filter broken',
            '    filter tags = "one", "two"',
            '    title "Products"',
        );
        const filters = (directives[0] as ScreenDataSyntax).filters;
        ({ filters, remainder: directives.slice(1), diagnostics }).should.deep.equal({
            filters: [
                { kind: 'ScreenDataFilterSyntax', argument: 'stock', value: { kind: 'LiteralExpressionSyntax', value: 3, location: at(3, 20) }, location: at(3, 5) },
                { kind: 'ScreenDataFilterSyntax', argument: 'tags', value: { kind: 'RawExpressionSyntax', text: '"one", "two"', location: at(5, 19) }, location: at(5, 5) },
            ],
            remainder: [{ kind: 'ScreenTitleSyntax', text: 'Products', location: at(6, 5) }],
            diagnostics: [[DiagnosticCodes.InvalidDataDirective, at(4, 5)]],
        });
    });

    it('should keep the first table search and skip unknown component and screen blocks', () => {
        const { directives, diagnostics } = parseScreen(
            '  table Product',
            '    search sets Products.search',
            '    search missing',
            '    column name',
            '  component Catalog.Card card',
            '    unexpected',
            '      id "hidden"',
            '    id "visible"',
            '  unexpected',
            '    title "Hidden"',
        );
        const [table, component] = directives as readonly [ScreenTableSyntax, ScreenComponentSyntax];
        ({ kinds: directives.map(directive => directive.kind), search: table.search, columns: table.columns, id: component.stableId, diagnostics }).should.deep.equal({
            kinds: ['ScreenTableSyntax', 'ScreenComponentSyntax'],
            search: { kind: 'ScreenTableSearchSyntax', query: 'Products', parameter: 'search', label: null, location: at(3, 5) },
            columns: [{ kind: 'ScreenColumnSyntax', property: 'name', label: null, location: at(5, 5) }],
            id: 'visible',
            diagnostics: [
                [DiagnosticCodes.DuplicateTableSearch, at(4, 5)],
                [DiagnosticCodes.UnknownScreenDirective, at(7, 5)],
                [DiagnosticCodes.UnknownScreenDirective, at(10, 3)],
            ],
        });
    });
});
