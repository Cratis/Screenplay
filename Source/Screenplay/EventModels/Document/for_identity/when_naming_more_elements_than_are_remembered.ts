// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it } from 'vitest';
import { guidFor } from '../identity';

// The board keys what it remembers by these ids, so forgetting recent ids must never change one.
describe('when naming more elements than are remembered', () => {
    let first: string;
    let again: string;
    beforeAll(() => {
        first = guidFor('Deliveries.DeliveriesInTransit');
        for (let index = 0; index < 70000; index++) guidFor(`element ${index}`);
        again = guidFor('Deliveries.DeliveriesInTransit');
    });
    it('should give the element the same id', () => again.should.equal(first));
});
