// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it } from 'vitest';
import { parse } from '@cratis/screenplay-compiler';
import { emptyGuid } from '../../Document/identity';
import { EventModelDocument } from '../../Document/EventModelDocument';
import { toEventModelDocument } from '../EventModelDocumentVisitor';
import { slice_named } from '../for_EventModelDocumentVisitor/given/the_constructs_document';

const source = `module Sales
  feature Customers
    slice StateView Directory
      readmodel Customer
        name String
      query GetCustomer => Customer optional
        by name String
    slice StateView Orders
      readmodel OrderCustomer
        name String
      query GetCustomer => OrderCustomer optional
        by name String
      specification LookingUpTheDirectory
        when query Directory.GetCustomer
          name = "Ada"
        then no result
      specification LookingUpTheOrderCustomer
        when query GetCustomer
          name = "Ada"
        then no result
      specification LookingUpAnUnknownQuery
        when query Elsewhere.GetCustomer
          name = "Ada"
        then no result
`;

describe('when mapping a query declared in another slice', () => {
    let document: EventModelDocument;
    beforeAll(() => document = toEventModelDocument(parse(source).value, 'Sales'));
    const specification = (name: string) => slice_named(document, 'Orders').specifications.find(candidate => candidate.name.startsWith(name))!;
    const queryOf = (slice: string) => slice_named(document, slice).queries![0].id;

    it('should point a qualified query at the card of its declaring slice', () => specification('LookingUpTheDirectory').whenQuery!.queryItemId.should.equal(queryOf('Directory')));
    it('should keep the qualified name as written', () => specification('LookingUpTheDirectory').whenQuery!.name.should.equal('Directory.GetCustomer'));
    it('should keep the arguments', () => specification('LookingUpTheDirectory').whenQuery!.arguments.should.deep.equal({ name: 'Ada' }));
    it('should point an unqualified query at the query of its own slice', () => specification('LookingUpTheOrderCustomer').whenQuery!.queryItemId.should.equal(queryOf('Orders')));
    it('should not link a query no slice declares', () => specification('LookingUpAnUnknownQuery').whenQuery!.queryItemId.should.equal(emptyGuid));
    it('should keep the name of a query no slice declares', () => specification('LookingUpAnUnknownQuery').whenQuery!.name.should.equal('Elsewhere.GetCustomer'));
});
