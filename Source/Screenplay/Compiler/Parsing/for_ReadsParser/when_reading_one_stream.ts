// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { assert, describe, it } from 'vitest';
import { parse } from '../../ScreenplayCompiler';
import { dependencySourcesOf } from '../../Syntax/DependencySources';

const source = `command reads protected
eventsource Ledger
  stream Balances
    streamId
      year String
      period String
module M
  feature F
    slice StateChange Post
      command Post
        id String identifier
        year String
        period String
        reads Balance
          stream Ledger.Balances
            streamId
              year = year
              period = period`;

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
