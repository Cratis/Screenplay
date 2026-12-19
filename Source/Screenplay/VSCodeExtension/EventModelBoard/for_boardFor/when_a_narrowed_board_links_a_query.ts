// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it } from 'vitest';
import { parse } from '@cratis/screenplay-compiler';
import { EventModelDocument, SliceDocument } from '@cratis/screenplay-event-models';
import { boardFor } from '../compileBoard';

// The slice that declares the query is in the same feature, but not on the narrowed board; another feature
// declares a query of the same name.
const source = `module Sales
  feature Customers
    slice StateView Directory
      readmodel Customer
        name String
      query GetCustomer => Customer optional
        by name String
    slice StateView Orders
      readmodel OrderView
        name String
      specification LookingUpTheCustomer
        when query GetCustomer
          name = "Ada"
        then no result
  feature Archive
    slice StateView Old
      readmodel OldCustomer
        name String
      query GetCustomer => OldCustomer optional
        by name String
`;

const slicesOf = (document: EventModelDocument): SliceDocument[] =>
    document.collections.flatMap(collection => collection.modules).flatMap(module => module.features).flatMap(feature => feature.slices);

describe('when a narrowed board links a query', () => {
    let full: string;
    let narrowed: string;

    beforeAll(() => {
        const compilation = parse(source, 'sales.play');
        const whole = compilation.value;
        const onlyOrders = {
            ...whole,
            modules: whole.modules.map(module => ({
                ...module,
                features: module.features
                    .map(feature => ({ ...feature, slices: feature.slices.filter(slice => slice.name === 'Orders') }))
                    .filter(feature => feature.slices.length > 0),
            })),
        };
        const queryOf = (document: EventModelDocument) => slicesOf(document).find(slice => slice.name === 'Orders')!.specifications[0].whenQuery!.queryItemId;
        full = queryOf(boardFor(compilation, 'Sales').document as EventModelDocument);
        narrowed = queryOf(boardFor({ ...compilation, value: onlyOrders }, 'Orders', whole).document as EventModelDocument);
    });

    it('should link the specification to the same query as the full board', () => narrowed.should.equal(full));
});
