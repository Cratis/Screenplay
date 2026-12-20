// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it } from 'vitest';
import { parse } from '@cratis/screenplay-compiler';
import { readEventModelDocument, type SliceSpecification } from '@cratis/event-models';
import { toEventModelDocument } from '../EventModelDocumentVisitor';

const source = `time zone configurable default "UTC"
concept Reference : Uuid
module Sales
  feature Customers
    slice StateChange Registration
      command Register
        reference Reference generated
      event Registered
      event Welcomed
      specification NoChange
        given clock "2026-10-05T08:00:00Z"
        given time zone "Europe/Oslo"
        given capture LegacyCustomers
          name = "Ada"
        given generated Register.reference = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
        given identity
          subject "operator-1"
          name "Operator"
        when Register
        then no events
      specification OrderDoesNotMatter
        when Register
        then events in any order
        then Registered
        then Welcomed
    slice Translate ImportCustomers
      direction inbound
      event CustomerImported
        name String
      capture LegacyCustomers
        source api
          api LegacyCustomersApi
          route /customers
          poll 5m
        key name
        append CustomerImported
          name = $.name
`;

describe('when mapping specification context and event expectations', () => {
    let specifications: SliceSpecification[];
    beforeAll(() => {
        const parsed = parse(source);
        parsed.diagnostics.should.be.empty;
        const board = readEventModelDocument(toEventModelDocument(parsed.value, 'Sales'));
        specifications = board.collections[0].modules[0].features[0].slices[0].specifications;
    });

    it.each([
        [0, 'thenNoEvents'],
        [1, 'thenEventsInAnyOrder'],
    ] as const)('should carry specification %i’s %s expectation into the board', (index, field) => {
        specifications[index][field]!.should.be.true;
    });

    it('should preserve the authored clock, capture, generated and identity context in the header', () => {
        specifications[0].name.should.contain('given clock 2026-10-05T08:00:00Z');
        specifications[0].name.should.contain('given time zone Europe/Oslo');
        specifications[0].name.should.contain('given capture LegacyCustomers { name = "Ada" }');
        specifications[0].name.should.contain('given generated Register.reference = "3fa85f64-5717-4562-b3fc-2c963f66afa6"');
        specifications[0].name.should.contain('given identity { subject = "operator-1", name = "Operator" }');
    });
});
