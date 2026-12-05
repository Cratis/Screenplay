// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse } from '../ScreenplayCompiler';
import { toSyntaxJson } from '../Syntax/SyntaxJson';

const model = 'module M\n  feature F\n    slice StateChange S\n      command Submit\n        value String\n';

describe('when parsing a default locale', () => {
    it.each(['nb', 'en-GB', 'zh-Hant-TW'])('should keep the declared tag %s as written', tag => {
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
        'default locale nb\ndefault locale en'
    ])('should refuse the malformed or repeated declaration %j where it stands', source => {
        const refusals = parse(source).diagnostics.filter(diagnostic => diagnostic.code === 'PLAY1173');
        expect(refusals).toHaveLength(1);
        expect(refusals[0].location).toMatchObject({ line: source.split('\n').length, column: 1 });
    });
});
