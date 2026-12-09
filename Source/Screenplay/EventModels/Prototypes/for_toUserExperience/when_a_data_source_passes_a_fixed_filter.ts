// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { parse } from '@cratis/screenplay-compiler';
import { it } from 'vitest';
import { toUserExperience } from '../toUserExperience';

it('should keep the filtered list a data view, not a control', () => {
    const source = `module Projects
  feature Tracking
    slice StateView List
      readmodel Project
        archived Bool
      query ListProjects => Project[]
        filter archived Bool optional
      screen Projects
        data Project[] via query ListProjects`;
    const prototype = (text: string) => {
        const { value, diagnostics } = parse(text);
        diagnostics.should.be.empty;
        const screen = value.modules[0].features[0].slices[0].screens[0];
        return toUserExperience([screen], 'projects.play');
    };
    prototype(`${source}\n          filter archived = false`).should.deep.equal(prototype(source));
});
