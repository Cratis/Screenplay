// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse } from '../../ScreenplayCompiler';
import { parseFolder } from '../../Files/PlayApplicationAssembly';
import { mergeDocuments } from '../../Files/PlayFolderMerge';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { decodeExactSyntaxJson } from '../../Syntax/StrictSyntaxJson';
import { ApplicationSyntax } from '../../Syntax/Structure';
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

    it('should keep the mappings when a deserialized gate and a parsed gate combine', () => {
        const first = parse('numbers exact\nmodule Directory\n  authorize InRegion\n    region = homeRegion', 'home.play');
        const restored = decodeExactSyntaxJson(JSON.stringify(toSyntaxJson(first.value))) as ApplicationSyntax;
        const second = parse('numbers exact\nmodule Directory\n  authorize InRegion\n    region = workRegion', 'work.play');

        const gate = mergeDocuments([{ ...first, value: restored }, second]).value.modules[0].authorize!;

        expect(gate.requirement).toMatchObject({
            left: { mappings: [{ property: 'homeRegion' }] },
            right: { mappings: [{ property: 'workRegion' }] },
        });
        expect(gate.mappings?.map(mapping => mapping.property)).toEqual(['homeRegion', 'workRegion']);
    });

    it.each([
        ['mapped', '\n    region = homeRegion'],
        ['unmapped', ''],
    ])('should keep an identical %s gate once when merging decoded and parsed documents', (_kind, mapping) => {
        const source = `numbers exact\nmodule Directory\n  authorize InRegion${mapping}`;
        const first = parse(source, 'home.play');
        const restored = decodeExactSyntaxJson(JSON.stringify(toSyntaxJson(first.value))) as ApplicationSyntax;
        const second = parse(source, 'work.play');

        const merged = mergeDocuments([{ ...first, value: restored }, second]);

        expect(merged.diagnostics.filter(diagnostic => diagnostic.code === DiagnosticCodes.DuplicateAuthorizationAcrossFiles)).toHaveLength(1);
        const gate = merged.value.modules[0].authorize!;
        expect(gate.requirement).toMatchObject({ kind: 'PolicyReferenceSyntax', name: 'InRegion' });
        expect(gate.mappings?.map(item => item.property) ?? []).toEqual(mapping ? ['homeRegion'] : []);
    });

    it('should keep the mapped reference when a decoded gate with a null flat list combines with it', () => {
        const first = parse('numbers exact\nmodule Directory\n  authorize Staff', 'home.play');
        const wire = JSON.stringify(toSyntaxJson(first.value), (_key, value: unknown) =>
            typeof value === 'object' && value !== null && 'kind' in value && value.kind === 'AuthorizeSyntax'
                ? { ...value, mappings: null }
                : value);
        const restored = decodeExactSyntaxJson(wire) as ApplicationSyntax;
        const second = parse('numbers exact\nmodule Directory\n  authorize InRegion\n    region = workRegion', 'work.play');

        const gate = mergeDocuments([{ ...first, value: restored }, second]).value.modules[0].authorize!;

        expect(gate.requirement).toMatchObject({
            left: { name: 'Staff' },
            right: { name: 'InRegion', mappings: [{ input: 'region', property: 'workRegion' }] },
        });
        expect(gate.mappings?.map(item => item.property)).toEqual(['workRegion']);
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
