// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeEach, describe, it } from 'vitest';
import { FileReference, fileReferences } from '../../file-references';

describe('when scanning a quoted file directive', () => {
    let result: FileReference[];
    const authoredPath = String.raw`"Code\\Access Policy.cs"`;

    beforeEach(() => {
        result = fileReferences([`  file ${authoredPath}`]);
    });

    it('should give the editor the decoded path to resolve', () => {
        result[0].path.should.equal('Code\\Access Policy.cs');
    });

    it('should span the complete authored path for the editor link', () => {
        [result[0].startColumn, result[0].endColumn].should.deep.equal([8, 8 + authoredPath.length]);
    });
});
