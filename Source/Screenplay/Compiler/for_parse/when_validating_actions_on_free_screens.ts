// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { parse } from '../ScreenplayCompiler';

const declarationSites = ['application', 'module', 'feature', 'nested feature'];
const indent = (lines: readonly string[], depth: number) => lines.map(line => ' '.repeat(depth) + line);
const findings = (source: string) => parse(source).diagnostics
    .filter(diagnostic => /^PLAY034[5-8]$/.test(diagnostic.code))
    .map(diagnostic => [diagnostic.code, diagnostic.location.line, diagnostic.location.column]);
const at = (source: string, code: string, text: string) => {
    const lines = source.split('\n');
    const index = lines.findIndex(line => line.includes(text));
    return [code, index + 1, lines[index].search(/\S/) + 1];
};

const adopted = (site: string, directives: readonly string[]) => {
    const screen = (level: string, depth: number) => level === site ? indent(['screen Shared', ...indent(directives, 2)], depth) : [];
    return [
        'shape Entry', '  name String',
        'behavior Pick', '  on click', '    when item.unseen == null', '      notify info "Missing"',
        ...screen('application', 0),
        'module Work', ...screen('module', 2),
        '  feature Items', ...screen('feature', 4),
        '    feature Open', ...screen('nested feature', 6),
        '      slice StateView List',
        '        readmodel Row', '          itemId Uuid key', '          name String', '          tags String[]',
        '        command Retry', '          itemId Uuid', '          name String',
        '        query Rows => Row[]',
        '        uses screen Shared',
        '      slice StateView Again',
        '        uses screen Shared',
    ].join('\n');
};

describe.each(declarationSites)('when validating actions on a free screen declared in the %s', site => {
    it.each([
        ['an unknown field in an action input', 'PLAY0345', 'item.missing', ['action Retry for item', '  with name from item.missing']],
        ['an unknown field in a guard', 'PLAY0345', 'item.missing', ['action "Again"', '  when item.missing == null execute Retry']],
        ['a shadowed alternative', 'PLAY0347', 'and item.itemId', ['action "Again"', '  when item.name == null execute Retry', '  when item.name == null and item.itemId == null execute Retry']],
        ['an unknown command argument', 'PLAY0348', 'with missing', ['action Retry for item', '  with missing from item.name']],
        ['an argument with another cardinality', 'PLAY0348', 'item.tags', ['action Retry for item', '  with name from item.tags']],
        ['an unknown field in a guarded interaction', 'PLAY0345', 'item.missing', ['on click', '  when item.missing == null', '    notify info "Missing"']],
        ['an unknown field in a used behavior', 'PLAY0345', 'item.unseen', ['uses Pick']],
    ])('should report %s once however many slices adopt it', (_, code, text, directives) => {
        const source = adopted(site, ['data Row[] via query Rows', ...directives]);
        findings(source).should.deep.equal([at(source, code, text)]);
    });

    it('should accept declared fields and arguments', () =>
        findings(adopted(site, ['data Row[] via query Rows', 'action Retry for item', '  with name from item.name', 'on click', '  when item.name == null', '    notify info "Missing"'])).should.deep.equal([]));

    it('should accept any field read from a data need', () =>
        findings(adopted(site, ['data Entry[]', 'action Retry for item', '  with name from item.missing'])).should.deep.equal([]));
});

describe('when the adopter of a free screen declares the same names', () => {
    const source = (site: string, field: string) => {
        const screen = (level: string, depth: number) => level === site
            ? indent(['screen Shared', '  data Row[] via query Rows', '  action Retry for item', `    with ${field} from item.${field}`], depth) : [];
        const slice = (name: string, own: string, ...uses: string[]) => [
            `    slice StateView ${name}`, '      readmodel Row', '        itemId Uuid key', `        ${own} String`,
            '      command Retry', '        itemId Uuid', `        ${own} String`, '      query Rows => Row[]', ...uses];
        return [
            ...screen('application', 0),
            'module Work', ...screen('module', 2),
            '  feature Items', ...screen('feature', 4), ...slice('List', 'declared'),
            'module Other', '  feature Adopters', ...slice('Adopter', 'adopting', `      uses screen ${{ application: 'Shared', module: 'Work.Shared' }[site] ?? 'Work.Items.Shared'}`),
        ].join('\n');
    };

    it.each(['module', 'feature'])('should resolve names in the declaring %s', site => {
        findings(source(site, 'declared')).should.deep.equal([]);
        const adopting = source(site, 'adopting');
        findings(adopting).should.deep.equal([at(adopting, 'PLAY0348', 'item.adopting'), at(adopting, 'PLAY0345', 'item.adopting')]);
    });

    it('should stay silent when the names are ambiguous in the application', () =>
        findings(source('application', 'missing')).should.deep.equal([]));
});
