// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { beforeAll, describe, it } from 'vitest';
import { parse } from '@cratis/screenplay-compiler';
import { SliceSpecificationDocument } from '../../Document/EventModelDocument';
import { toEventModelDocument } from '../EventModelDocumentVisitor';
import { slice_named } from '../for_EventModelDocumentVisitor/given/the_constructs_document';

const source = readFileSync(new URL('../../../Compiler/Conformance/query-validation.play', import.meta.url), 'utf8');

describe('when mapping query rejection specifications', () => {
    let specifications: SliceSpecificationDocument[];
    beforeAll(() => {
        const parsed = parse(source);
        parsed.diagnostics.should.be.empty;
        specifications = slice_named(toEventModelDocument(parsed.value, 'Billing'), 'Lookup').specifications;
    });
    it('should draw the when-query as the query card with its malformed argument', () => {
        specifications[0].whenQuery!.name.should.equal('GetInvoice');
        specifications[0].whenQuery!.arguments.should.deep.equal({ number: 'A' });
    });
    it('should draw the then-query as the query card with its malformed argument', () => {
        specifications[1].whenQuery!.name.should.equal('GetInvoice');
        specifications[1].whenQuery!.arguments.should.deep.equal({ number: 'A' });
    });
    it('should point the query card at the slice query', () => specifications[0].whenQuery!.queryItemId.should.equal(slice_named(toEventModelDocument(parse(source).value, 'Billing'), 'Lookup').queries![0].id));
    it('should not draw the query as a command', () => (specifications[0].when === undefined).should.be.true);
    it('should retain the named rejection', () => specifications[0].thenErrors[0].message!.should.equal('Invoice number is too short'));
    it('should retain a bare rejection without inventing its message', () => (specifications[1].thenErrors[0].message === undefined).should.be.true);
    it('should keep genuine absence separate from rejection', () => specifications[2].thenErrors.should.be.empty);
});
