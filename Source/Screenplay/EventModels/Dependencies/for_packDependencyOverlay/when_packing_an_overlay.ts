// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it } from 'vitest';
import { dependencyOverlayFor } from '../dependencyOverlayFor';
import type { DependencyOverlay } from '../DependencyOverlay';
import { packDependencyOverlay } from '../packDependencyOverlay';
import type { PackedDependencyOverlay } from '../PackedDependencyOverlay';
import { unpackDependencyOverlay } from '../unpackDependencyOverlay';
import { sampleApplication } from '../for_DependencyMap/given/a_sample';

describe('when packing the overlay of the invoicing sample', () => {
    let overlay: DependencyOverlay;
    let packed: PackedDependencyOverlay;
    beforeAll(() => {
        overlay = dependencyOverlayFor(sampleApplication('Invoicing'));
        packed = packDependencyOverlay(overlay);
    });

    it('should unpack to the same overlay, in the same order', () => JSON.stringify(unpackDependencyOverlay(packed)).should.equal(JSON.stringify(overlay)));
    it('should survive being sent as JSON', () => JSON.stringify(unpackDependencyOverlay(JSON.parse(JSON.stringify(packed)))).should.equal(JSON.stringify(overlay)));
    it('should write every board id once', () => new Set(packed.ids).size.should.equal(packed.ids.length));
    it('should be smaller than the overlay it packs', () => JSON.stringify(packed).length.should.be.lessThan(JSON.stringify(overlay).length));
});
