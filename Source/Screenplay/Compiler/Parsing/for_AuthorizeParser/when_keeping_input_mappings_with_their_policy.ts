// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse } from '../../ScreenplayCompiler';
import { parseFolder } from '../../Files/PlayApplicationAssembly';
import { toSyntaxJson } from '../../Syntax/SyntaxJson';

describe('when keeping input mappings with their policy', () => {
    it.each([
        ['InRegion', 'workRegion'], ['InRegion', undefined], ['InTerritory', 'workRegion'],
    ])('should keep each mapping with its own reference (%s, %s)', (secondPolicy, secondProperty) => {
        const source = `module Directory
  authorize InRegion
    region = homeRegion
  authorize ${secondPolicy}${secondProperty === undefined ? '' : `\n    region = ${secondProperty}`}`;
        const gate = parse(source).value.modules[0].authorize!;
        const json = toSyntaxJson(gate);

        expect(json).toMatchObject({ requirement: {
            left: { name: 'InRegion', mappings: [{ input: 'region', property: 'homeRegion' }] },
            right: { name: secondPolicy },
        } });
        if (secondProperty === undefined) expect(json).not.toHaveProperty('requirement.right.mappings');
        else expect(json).toHaveProperty('requirement.right.mappings', [{ kind: 'PolicyInputMappingSyntax', input: 'region', property: secondProperty }]);
    });

    it('should retain the existing wire form for a single mapped reference', () => {
        const gate = parse('module Directory\n  authorize InRegion\n    region = homeRegion').value.modules[0].authorize!;

        expect(toSyntaxJson(gate)).toEqual({
            kind: 'AuthorizeSyntax', mappings: [{ kind: 'PolicyInputMappingSyntax', input: 'region', property: 'homeRegion' }],
            requirement: { kind: 'PolicyReferenceSyntax', name: 'InRegion' },
        });
    });

    it('should retain mappings from separate declarations of one module', () => {
        const gate = parseFolder(['homeRegion', 'workRegion'].map(property => ({
            path: `${property}.play`, source: `module Directory\n  authorize InRegion\n    region = ${property}`,
        }))).value.modules[0].authorize!;

        expect(toSyntaxJson(gate)).toMatchObject({ requirement: {
            left: { name: 'InRegion', mappings: [{ input: 'region', property: 'homeRegion' }] },
            right: { name: 'InRegion', mappings: [{ input: 'region', property: 'workRegion' }] },
        } });
    });
});
