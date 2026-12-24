// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { parse } from '../ScreenplayCompiler';

const sites = ['application', 'module', 'feature', 'slice'];
const compile = (site: string, directives: readonly string[]) => {
    const screen = (level: string, depth: number) => level === site ? ['screen Shared', ...directives.map(line => `  ${line}`)].map(line => ' '.repeat(depth) + line) : [];
    return [
        'shape Entry', '  name String',
        'behavior Pick', '  on click', '    when item.unlisted == null', '      notify info "Missing"',
        ...screen('application', 0),
        'module Work', ...screen('module', 2),
        '  feature Items', ...screen('feature', 4),
        '    slice StateView List',
        '      readmodel Row', '        name String',
        '      command Retry', '        name String',
        '      query Rows => Row[]',
        ...screen('slice', 6),
    ].join('\n');
};
const findings = (source: string) => parse(source).diagnostics
    .filter(diagnostic => /^PLAY034[5-8]$/.test(diagnostic.code))
    .map(diagnostic => [diagnostic.code, diagnostic.location.line]);

describe.each(sites)('when validating interactions over data needs on a screen in the %s', site => {
    it.each([
        ['an inline binding', ['data Entry[]', 'on click', '  when item.unlisted == null', '    execute Retry', '      with name from item.unlisted']],
        ['a used behavior', ['data Entry[]', 'uses Pick']],
        ['a table', ['data Entry[]', 'table Entry', '  column name', '  on click', '    when item.unlisted == null', '      execute Retry', '        with name from item.unlisted']],
        ['a table using a behavior', ['data Entry[]', 'table Entry', '  column name', '  uses Pick']],
        ['an aliased table', ['data Entry[] as open', 'table open', '  column name', '  on click', '    when item.unlisted == null', '      execute Retry', '        with name from item.unlisted']],
        ['a table that names one of two needs', ['data Entry[] as open', 'data Entry[] as overdue', 'table open', '  column name', '  on click', '    when item.unlisted == null', '      execute Retry', '        with name from item.unlisted']],
        ['a table over a nested collection', ['data Entry', 'table lines', '  column name', '  on click', '    when item.unlisted == null', '      execute Retry', '        with name from item.unlisted']],
        ['a component', ['data Entry[]', 'component App.Panel panel', '  on click', '    when item.unlisted == null', '      execute Retry', '        with name from item.unlisted']],
        ['a need nearer than query data', ['data Row[] via query Rows', 'section nested', '  data Entry[]', '  on click', '    when item.unlisted == null', '      execute Retry', '        with name from item.unlisted']],
    ])('should resolve the need without checking its fields for %s', (_, directives) => {
        findings(compile(site, directives)).should.deep.equal([]);
    });

    it.each([
        ['two equally near needs', 'PLAY0346', 'on click', ['data Entry[] as open', 'data Entry[] as overdue', 'on click', '  when item.unlisted == null', '    execute Retry', '      with name from item.unlisted']],
        ['a need beside a query', 'PLAY0346', 'on click', ['data Entry[]', 'data Row[] via query Rows', 'on click', '  when item.unlisted == null', '    execute Retry', '      with name from item.unlisted']],
        ['a used behavior over two needs', 'PLAY0346', 'uses Pick', ['data Entry[] as open', 'data Entry[] as overdue', 'uses Pick']],
        ['an unknown argument over a need', 'PLAY0348', 'with absent', ['data Entry[]', 'on click', '  when item.name == null', '    execute Retry', '      with absent from item.name']],
        ['a shadowed alternative over a need', 'PLAY0347', 'and item.other', ['data Entry[]', 'on click', '  when item.name == null', '    notify info "First"', '  when item.name == null and item.other == null', '    notify info "Second"']],
    ])('should report %s once', (_, code, text, directives) => {
        const source = compile(site, directives);
        const screen = source.split('\n').findIndex(line => line.trim() === 'screen Shared');
        const line = source.split('\n').findIndex((candidate, index) => index > screen && candidate.includes(text)) + 1;
        findings(source).should.deep.equal([[code, line]]);
    });
});
