// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it } from 'vitest';
import { parse } from '@cratis/screenplay-compiler';
import { readEventModelDocument } from '@cratis/event-models';
import { EventModelDocument, SliceDocument } from '../../Document/EventModelDocument';
import { toEventModelDocument } from '../EventModelDocumentVisitor';
import { problems_the_board_finds_in } from './given/the_board_schema';
import { slice_named } from './given/the_constructs_document';

const source = `module Sales
  feature Orders
    slice StateChange Place
      event OrderPlaced
        total Decimal
    slice StateView Order
      readmodel OrderTimeline
        description "Which steps an order has been through"
        placed Bool
      readmodel OrderDetail
        description "The order as the page shows it"
        total Decimal
      projection Details => OrderDetail
        from OrderPlaced
          total = total
      projection Totals => OrderTotals
        from OrderPlaced
          total = total
      specification PlacingAnOrder
        when append OrderPlaced
          total = 10
        then readmodel OrderTimeline
          placed = true
      specification PlacingAnotherOrder
        when append OrderPlaced
          total = 20
        then readmodel OrderTimeline
          placed = true
        then readmodel OrderDetail
          total = 20
`;

describe('when mapping several read models', () => {
    let document: EventModelDocument;
    let slice: SliceDocument;

    beforeAll(() => {
        document = toEventModelDocument(parse(source).value, 'Sales');
        slice = slice_named(document, 'Order');
    });

    it('should show the read model of the first projection as the main one', () => slice.readModel!.name.should.equal('OrderDetail'));
    it('should show the other projected and declared read models once each', () =>
        slice.additionalReadModels!.map(({ name, description }) => [name, description]).should.deep.equal([['OrderTotals', undefined], ['OrderTimeline', 'Which steps an order has been through']]));
    it('should shape a projected read model nothing declares', () => Object.keys(slice.additionalReadModels![0].schema.properties as object).should.deep.equal(['total']));
    it('should put an expectation of another read model on its card', () => slice.specifications[0].thenReadModel!.readModelItemId.should.equal(slice.additionalReadModels![1].id));
    it('should prefer the main read model when a specification expects both', () => slice.specifications[1].thenReadModel!.readModelItemId.should.equal(slice.readModel!.id));
    it('should conform to the board schema', () => problems_the_board_finds_in(document).should.deep.equal([]));
    it('should be read by the board', () =>
        readEventModelDocument(document).collections[0].modules[0].features[0].slices[1].additionalReadModels!.map(({ name }) => name).should.deep.equal(['OrderTotals', 'OrderTimeline']));
});
