// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { parseFolder } from '../PlayApplicationAssembly';

const application = { path: 'application.play', source: 'context\n  businessTimeZone time zone' };

describe('when merging an application context', () => {
    it('should keep the context member when another file contributes declarations', () => {
        const result = parseFolder([application, { path: 'concept.play', source: 'concept Id : Uuid' }]);

        [result.success, result.value.context?.members.map(member => member.name)].should.deep.equal([true, ['businessTimeZone']]);
    });

    it('should keep the first block and report a second block in another file', () => {
        const result = parseFolder([{ path: 'second.play', source: 'context\n  customerTimeZone time zone' }, application]);

        [result.success, result.value.context?.members.map(member => member.name), result.diagnostics.map(({ code, location }) => [code, location.path])]
            .should.deep.equal([false, ['businessTimeZone'], [[DiagnosticCodes.RepeatedSingularDeclarationAcrossFiles, 'second.play']]]);
    });
});
