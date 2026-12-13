// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { describe, it } from 'vitest';
import { propertyChoiceDefinition } from '../../index';
import { parseForAuthoring } from '../../ScreenplayCompiler';

const path = 'screen.play';
const toolbar = readFileSync(new URL('../../Conformance/property-choices.play', import.meta.url), 'utf8');
const outletChoice = 'choose orderId from query AllOrders show orderId';
const outlet = readFileSync(new URL('../../Conformance/feature-toolbars.play', import.meta.url), 'utf8').replace(
    '        outlet stats overrides',
    `        outlet actions extends
          button retry title "Retry" slice CancelOrder opens drawer
            ${outletChoice}
        outlet stats overrides`,
);
const item = 'choose itemId from query PickerRows show name';
const missingQuery = 'choose itemId from query MissingRows show name';
const lineOf = (source: string, declaration: string) => source.split('\n').findIndex(line => line.trim() === declaration) + 1;

describe('when resolving a toolbar choice definition', () => {
    it.each([
        ['property', toolbar, 'choose related from query PickerRows show name', 'related', 'related ItemId[]'],
        ['query', outlet, outletChoice, 'AllOrders', 'query AllOrders => OrderRow[]'],
        ['show', toolbar, item, 'name', 'name String'],
    ] as const)('should resolve the %s to its declaration', (member, source, choice, name, declaration) => {
        const application = parseForAuthoring(source, path).value;
        const target = propertyChoiceDefinition(application, { path, line: lineOf(source, choice), column: 13 }, member);
        [target?.name, target?.location.path, target?.location.line].should.deep.equal([name, path, lineOf(source, declaration)]);
    });

    it.each([
        ['the query is unresolved', toolbar.replace(item, missingQuery), missingQuery, path],
        ['the position belongs to a different document', toolbar, item, 'other.play'],
    ] as const)('should not resolve the display field when %s', (_reason, source, choice, choicePath) => {
        const application = parseForAuthoring(source, path).value;
        const target = propertyChoiceDefinition(application, { path: choicePath, line: lineOf(source, choice), column: 13 }, 'show');
        (target === undefined).should.equal(true);
    });
});
