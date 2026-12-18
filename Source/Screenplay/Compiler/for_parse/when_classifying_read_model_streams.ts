// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse } from '../ScreenplayCompiler';

const source = `eventsource Ledger
  stream Balances
    streamId String
module Accounting
  feature Ledger
    slice StateView Balances
      readmodel Balance
        account String key
        stream `;

const importedType = (namespace: string) => `import ${namespace}.Balances\ntype Balances\n  amount Decimal\n`;

describe('when classifying read model streams', () => {
    it('should keep a qualified member when its namespace is not an event source', () => {
        const result = parse(importedType('External') + source + 'External.Balances');
        expect(result.diagnostics.map(diagnostic => [diagnostic.code, diagnostic.severity])).toEqual([['PLAY0290', 'warning']]);
        const model = result.value.modules[0].features[0].slices[0].readModels[0];
        expect(model.stream).toBeUndefined();
        expect(model.properties).toContainEqual(expect.objectContaining({ name: 'stream', type: expect.objectContaining({ name: 'External.Balances' }) }));
    });

    it('should refuse an instance id mapping on a read model stream kind', () => {
        const result = parse(source + 'Ledger.Balances\n          streamId = "period"');
        expect(result.diagnostics.map(diagnostic => diagnostic.code)).toEqual(['PLAY0504', 'PLAY0860']);
    });

    it('should retain both meanings of an ambiguous stream without choosing one', () => {
        const result = parse(importedType('Ledger') + source + 'Ledger.Balances');
        expect(result.diagnostics.map(diagnostic => diagnostic.code)).toEqual(['PLAY0505', 'PLAY0290']);
        const model = result.value.modules[0].features[0].slices[0].readModels[0];
        expect(model.stream).toBeUndefined();
        expect(model.properties.map(property => property.name)).toEqual(['account']);
        expect(model.streamCandidates).toMatchObject([
            { eventSource: 'Ledger', stream: 'Balances', propertyCandidate: { name: 'stream', type: { name: 'Ledger.Balances' } } },
        ]);
    });
});
