// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse } from '../ScreenplayCompiler';
import { toSyntaxJson } from '../Syntax/SyntaxJson';

const model = 'module M\n  feature F\n    slice StateChange S\n      command Submit\n        value String\n';

describe('when parsing a default locale', () => {
    it.each([
        'en', 'nb', 'nb-NO', 'en-GB', 'zh-Hant-TW', 'en-US-u-ca-gregory', 'de-CH-1996',
        'x-internal', 'en-X-acme', 'en-x-acme', 'en-aaa-bbb-ccc-419-0-aa-x-a'
    ])('should keep the declared tag %s as written', tag => {
        const result = parse(`default locale ${tag}\n${model}`);
        expect(result.diagnostics).toEqual([]);
        expect(result.value.defaultLocale).toMatchObject({ kind: 'DefaultLocaleSyntax', tag });
        expect(JSON.parse(JSON.stringify(toSyntaxJson(result.value))).defaultLocale).toMatchObject({ kind: 'DefaultLocaleSyntax', tag });
    });

    it('should leave a silent model without a default locale', () => {
        const result = parse(model);
        expect(result.diagnostics).toEqual([]);
        expect(result.value.defaultLocale).toBeUndefined();
        expect(JSON.parse(JSON.stringify(toSyntaxJson(result.value)))).not.toHaveProperty('defaultLocale');
    });

    it.each([
        'default locale',
        'default locale "nb"',
        'default locale n',
        'default locale nb_NO',
        'default locale nb-',
        'default locale 12',
        'default locale nb en',
        'default locale en-US-GB',
        'default locale en--US',
        'default locale toolonglanguage',
        'default locale i-klingon',
        'default locale ZH-Min-nan',
        'default locale en-a',
        'default locale en-a-bb-a-cc',
        'default locale en-a-bb-A-cc',
        'default locale de-1996-1996',
        'default locale sl-rozaj-Rozaj',
        'default locale en-aaa-bbb-ccc-ddd',
        'default locale x',
        'default locale nb\ndefault locale en'
    ])('should refuse the malformed or repeated declaration %j where it stands', source => {
        const refusals = parse(source).diagnostics.filter(diagnostic => diagnostic.code === 'PLAY1173');
        expect(refusals).toHaveLength(1);
        expect(refusals[0].location).toMatchObject({ line: source.split('\n').length, column: 1 });
    });

    it.each(['default\u0085locale nb', 'default locale\u0085nb', 'default\tlocale\tnb', 'default locale nb\u0085'])(
        'should accept directive whitespace in %j', source => {
            const result = parse(source);
            expect(result.diagnostics).toEqual([]);
            expect(result.value.defaultLocale?.tag).toBe('nb');
        });

    it.each([
        ['default\uFEFFlocale nb', 'PLAY0001'],
        ['default locale\uFEFFnb', 'PLAY0001'],
        ['default locale nb\uFEFF', 'PLAY1173']
    ])('should not treat FEFF as whitespace in %j', (source, code) => {
        const result = parse(source);
        expect(result.diagnostics.map(diagnostic => diagnostic.code)).toEqual([code]);
        expect(result.value.defaultLocale).toBeUndefined();
    });

    it.each(['  unexpected', '\u0085unexpected', ' \uFEFF'])('should refuse the indented body %j without consuming the next declaration', body => {
        const result = parse(`default locale nb\n${body}\nconcept Title : String\n`);
        expect(result.diagnostics).toHaveLength(1);
        expect(result.diagnostics[0]).toMatchObject({ code: 'PLAY1173', location: { line: 1 } });
        expect(result.value.defaultLocale).toBeUndefined();
        expect(result.value.concepts.map(concept => concept.name)).toEqual(['Title']);
    });
});
