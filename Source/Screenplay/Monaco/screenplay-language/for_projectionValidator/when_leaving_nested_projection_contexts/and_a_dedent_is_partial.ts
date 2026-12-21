// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeEach, describe, it } from 'vitest';
import type { editor } from 'monaco-editor';
import { aProjectionValidator, modelFor } from '../given/a_projection_validator';

describe('when leaving nested projection contexts and a dedent is partial', () => {
    let markers: editor.IMarkerData[];

    beforeEach(() => {
        markers = aProjectionValidator().validate(modelFor('projection Orders => Root\n  children children identified by id\n      childOnly = value\n    rootOnly = value\n  rootOnly = value'));
    });

    it('should resolve properties against the child schema only while inside the scope', () => {
        markers.should.have.length(1);
        markers[0].should.include({ severity: 4, startLineNumber: 4, startColumn: 5, endLineNumber: 4, endColumn: 13 });
    });
});
