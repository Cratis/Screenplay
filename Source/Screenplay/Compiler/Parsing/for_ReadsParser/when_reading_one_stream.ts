// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { assert, describe, it } from 'vitest';
import { parse } from '../../ScreenplayCompiler';
import { dependencySourcesOf } from '../../Syntax/DependencySources';

const readSource = `command reads protected
eventsource Ledger
  stream Balances
    streamId
      year String
      period String
module M
  feature F
    slice StateChange Post
      readmodel Balance
        id String
      command Post
        id String identifier
        year String
        period String
        reads Balance`;

const singleStream = `
          stream Ledger.Balances
            streamId
              year = year
              period = period`;
const source = readSource + singleStream;

describe('when a protected read selects a stream', () => {
    it('supplies a composite stream id to authoring consumers', () => {
        const outcome = parse(source);
        outcome.diagnostics.should.deep.equal([]);
        const command = outcome.value!.modules[0].features[0].slices[0].commands[0];
        const stream = dependencySourcesOf(command).reads?.[0]?.stream;
        assert.isDefined(stream);
        [stream.eventSource, stream.stream, ...stream.streamIdParts.map(part => part.property)].should.deep.equal(['Ledger', 'Balances', 'year', 'period']);
    });

    it('reports an unresolved stream at the read route', () => {
        const outcome = parse(source.replace('stream Ledger.Balances', 'stream Ledger.Missing'));
        outcome.diagnostics.map(diagnostic => diagnostic.code).should.deep.equal(['PLAY0504']);
    });
});

const sourceWideRead = `${readSource}
          stream Ledger`;

describe('when a protected read selects all streams of one source', () => {
    it.each([
        ['without a child mapping or second route', '', []],
        ['when a second route is refused', singleStream, ['PLAY0504']],
        ['when a stream id mapping is refused', '\n            streamId = year', ['PLAY0451']],
    ] as const)('should retain the source-wide scope %s', (_case, suffix, codes) => {
        const outcome = parse(sourceWideRead + suffix);
        outcome.diagnostics.map(diagnostic => diagnostic.code).should.deep.equal(codes);
        const command = outcome.value.modules[0].features[0].slices[0].commands[0];
        const read = dependencySourcesOf(command).reads?.[0];
        assert.isDefined(read);
        assert.equal(read.allStreams, 'Ledger');
        assert.isUndefined(read.stream);
    });
});
