// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it } from 'vitest';
import { parse } from '@cratis/screenplay-compiler';
import { readEventModelDocument, type Slice } from '@cratis/event-models';
import { SliceDocument } from '../../Document/EventModelDocument';
import { emptyGuid } from '../../Document/identity';
import { toEventModelDocument } from '../EventModelDocumentVisitor';

const source = `module Sales
  feature Customers
    slice StateView Directory
      readmodel Customer
        name String
      query ListCustomers => Customer[]
        filter name String
    slice StateView Orders
      readmodel OrderCustomer
        name String
      query GetCustomer => OrderCustomer optional
      specification Found
        when query GetCustomer
        then result
          name = "Ada"
      specification NotFound
        when query GetCustomer
        then no result
      specification NotAuthorized
        then query GetCustomer
        then denied
      specification Listed
        when query Directory.ListCustomers
        then result exactly
          name = "Ada"
        then result
          name = "Grace"
    slice StateChange Registration
      command Register
      specification Registered
        when Register
        then query Directory.ListCustomers exactly
          arguments
            name = "Ada"
          result
            name = "Ada"
          result
            name = "Grace"
        then query Orders.GetCustomer
`;

describe('when mapping query outcomes', () => {
    let orders: SliceDocument;
    let boardOrders: Slice;
    let registration: SliceDocument;
    beforeAll(() => {
        const parsed = parse(source);
        parsed.diagnostics.should.be.empty;
        const document = toEventModelDocument(parsed.value, 'Sales');
        [, orders, registration] = document.collections[0].modules[0].features[0].slices;
        [, boardOrders] = readEventModelDocument(document).collections[0].modules[0].features[0].slices;
    });

    it.each([
        [0, 'OrderCustomer', ['Ada']],
        [3, 'Customer', ['Ada', 'Grace']],
    ] as const)('should give the board ordered result rows for specification %i', (index, name, customers) => {
        const rows = boardOrders.specifications[index].thenReadModels!;
        rows.map(row => ({ name: row.name, values: row.values, readModelItemId: row.readModelItemId.toString() })).should.deep.equal(
            customers.map(customer => ({ name, values: { name: customer }, readModelItemId: index === 0 ? orders.readModel!.id : emptyGuid })),
        );
        new Set(rows.map(row => row.id.toString())).size.should.equal(customers.length);
        if (index === 3) boardOrders.specifications[index].name.should.contain('then result exactly { name = "Ada" }');
    });

    it('should distinguish an explicit empty result from an unspecified result', () => {
        orders.specifications[1].screenplay!.thenNoResult!.should.be.true;
        orders.specifications[1].name.should.contain('then no result');
    });

    it('should report a denied query as denied, not as returning nothing', () => {
        orders.specifications[2].name.should.contain('then query GetCustomer is denied');
    });

    it('should show all post-command query expectations without replacing the command', () => {
        const specification = registration.specifications[0];
        specification.when!.name.should.equal('Register');
        specification.name.should.contain('then query Directory.ListCustomers exactly (name = "Ada") returns { name = "Ada" }, { name = "Grace" }');
        specification.name.should.contain('then query Orders.GetCustomer returns nothing');
    });
});
