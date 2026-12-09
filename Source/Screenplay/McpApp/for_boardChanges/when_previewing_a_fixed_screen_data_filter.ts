// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';
import { compileBoards } from '../compileBoards';

it('should accept a fixed filter without introducing a control', () => {
    const source = `module Projects
  feature Tracking
    slice StateView List
      readmodel Project
        archived Bool
      query ListProjects => Project[]
        filter archived Bool optional
      screen Projects
        data Project[] via query ListProjects`;
    const { current, proposed } = compileBoards({
        application: 'Projects',
        documents: [{ path: 'projects.play', source }],
        changes: [{ path: 'projects.play', source: `${source}\n          filter archived = false` }],
    });
    proposed!.errors.should.equal(0);
    proposed!.document.should.deep.equal(current.document);
});
