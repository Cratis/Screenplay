// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';
import { validateLines } from '../validation';

it.each([
    ['filter missing = false', 'PLAY1196'],
    ['filter archived = null', 'PLAY1197'],
    ['filter archived = false\n          filter archived = true', 'PLAY1198'],
])('should surface the actual compiler diagnostic for %s', (filter, code) => {
    const source = `module Projects
  feature Tracking
    slice StateView Catalog
      readmodel Project
        archived Bool
      query ListProjects => Project[]
        filter archived Bool optional
      screen Catalog
        data Project[] via query ListProjects
          ${filter}`;
    validateLines(source.split('\n')).some(marker => marker.code === code).should.equal(true);
});
