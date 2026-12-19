// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeEach, describe, it } from 'vitest';
import type { editor } from 'monaco-editor';
import { aProjectionValidator, modelFor } from '../given/a_projection_validator';

describe('when leaving nested projection contexts and siblings have equal indentation', () => {
    let markers: editor.IMarkerData[];

    beforeEach(() => {
        markers = aProjectionValidator().validate(modelFor(`projection Orders => Root
  children children identified by id
    from Known
  rootOnly = value
  from Known
  from Known`));
    });

    it('should resolve the parent property and report only the repeated parent event', () => {
        markers.should.have.length(1);
        markers[0].should.include({ severity: 8, startLineNumber: 6, startColumn: 8, endLineNumber: 6, endColumn: 13 });
    });
});
