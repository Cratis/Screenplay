// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeEach, describe, it } from 'vitest';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { a_parsed_document } from './given/a_parsed_document';

const catalog = (condition: string) => [
    'module Catalog',
    '  feature Browsing',
    '    slice StateView BrowseBooks',
    '      readmodel Book',
    '        bookId String key',
    '        title String',
    '      query SearchBooks => Book[]',
    `        filter search String optional matching ${condition}`,
];

const screen = (search: string) => [
    'screen Books',
    '  data Book[] via query Catalog.Browsing.BrowseBooks.SearchBooks',
    '  table Book',
    `    ${search}`,
    '    column title',
];

describe('when parsing query text search', () => {
    describe.each([
        {
            name: 'an incomplete matching condition',
            source: catalog('title contains'),
            code: DiagnosticCodes.MatchingFilterComparisonUnsupported,
        },
        {
            name: 'a search binding without a filter name',
            source: [...catalog('title contains search'), ...screen('search sets SearchBooks')],
            code: DiagnosticCodes.UnknownTableDirective,
        },
    ])('with $name', ({ source, code }) => {
        let result: ReturnType<typeof a_parsed_document>;

        beforeEach(() => {
            result = a_parsed_document(...source);
        });

        it('should diagnose the malformed search syntax', () => {
            result.diagnostics.filter(diagnostic => diagnostic.severity !== 'information').map(diagnostic => diagnostic.code).should.deep.equal([code]);
        });
    });
});

describe('when resolving a table search binding', () => {
    describe.each([
        { reference: 'MissingBooks', diagnostics: [DiagnosticCodes.UnknownQuery] },
        { reference: 'SearchBooks', diagnostics: [DiagnosticCodes.AmbiguousReference] },
        { reference: 'Catalog.Browsing.BrowseBooks.SearchBooks', diagnostics: [] },
    ])('with $reference as the search query', ({ reference, diagnostics }) => {
        let result: ReturnType<typeof a_parsed_document>;

        beforeEach(() => {
            result = a_parsed_document(
                ...catalog('title contains search'),
                '  feature Archive',
                '    slice StateView BrowseArchive',
                '      readmodel ArchivedBook',
                '        bookId String key',
                '        title String',
                '      query SearchBooks => ArchivedBook[]',
                '        filter search String optional matching title starts with search',
                ...screen(`search sets ${reference}.search`),
            );
        });

        it('should report only the applicable search binding diagnostic', () => {
            result.diagnostics.filter(diagnostic => diagnostic.severity !== 'information').map(diagnostic => diagnostic.code).should.deep.equal(diagnostics);
        });
    });
});
