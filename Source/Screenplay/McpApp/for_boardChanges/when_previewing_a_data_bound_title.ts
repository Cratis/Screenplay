// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';
import { compileBoards } from '../compileBoards';

it('should mark the bound heading in a proposed board without changing the current heading', () => {
    const source = `module Projects
  feature Tracking
    slice StateView Details
      readmodel ProjectView
        name String
      query GetProject => ProjectView optional
      screen Project
        title "Project"
        data ProjectView via query GetProject`;
    const { current, proposed } = compileBoards({
        application: 'Projects',
        documents: [{ path: 'projects.play', source }],
        changes: [{ path: 'projects.play', source: source.replace('title "Project"', 'title "Project" from data ProjectView.name') }],
    });
    const currentActor = current.document.collections[0].modules[0].features[0].slices[0].actors[0];
    const proposedActor = proposed!.document.collections[0].modules[0].features[0].slices[0].actors[0];
    currentActor.elements[0].name.should.equal('Project');
    proposedActor.elements[0].name.should.equal('Project · {ProjectView.name}');
});
