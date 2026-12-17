// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { parse } from '../../ScreenplayCompiler';

const prefix = 'module M\n  feature F\n    slice StateView S\n      readmodel R\n';

describe('when naming reserved read model subject properties', () => {
    it.each(['_subject', '__subject', '__subjects'])('should report the reserved name at the property: %s', name => {
        const result = parse(prefix + `        ${name} String`);
        result.success.should.be.false;
        result.diagnostics.should.have.lengthOf(1);
        result.diagnostics[0].should.include({
            code: DiagnosticCodes.ReservedReadModelSubjectProperty,
            severity: 'error',
            message: `Read model 'R' declares '${name}', which Chronicle reserves for compliance-subject tracking (CHR0035); rename the property.`,
        });
        result.diagnostics[0].location.should.include({ line: 5, column: 9 });
    });

    it('should report a reserved name in a reachable composite even with a cycle', () => {
        const result = parse(prefix + [
            '        children Child[]', 'type Child', '  details Details', 'type Details',
            '  parent Child optional', '  __subjects String', 'type Unused', '  _subject String',
        ].join('\n'));
        result.success.should.be.false;
        const diagnostics = result.diagnostics.filter(diagnostic => diagnostic.code === DiagnosticCodes.ReservedReadModelSubjectProperty);
        diagnostics.should.have.lengthOf(1);
        diagnostics[0].location.should.include({ line: 10, column: 3 });
    });

    it.each(['subject', '_Subject', '__Subject', '___subject', 'subjects'])('should accept other names ordinally: %s', name => {
        const result = parse(prefix + `        ${name} String`);
        result.success.should.be.true;
        result.diagnostics.should.deep.equal([]);
    });

    it('should leave event and command properties alone', () => {
        const result = parse('module M\n  feature F\n    slice StateChange S\n      event Changed\n        _subject String\n      command Change\n        _subject String');
        result.diagnostics.some(diagnostic => diagnostic.code === DiagnosticCodes.ReservedReadModelSubjectProperty).should.be.false;
    });
});
