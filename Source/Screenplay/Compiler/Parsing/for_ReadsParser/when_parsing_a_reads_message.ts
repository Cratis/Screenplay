// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { should } from 'chai';
import { parse } from '../../ScreenplayCompiler';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { dependencySourcesOf } from '../../Syntax/DependencySources';

should();
const prefix = 'command reads protected\nmodule M\n  feature F\n    slice StateChange S\n      readmodel View\n        id String\n      command C\n        id String identifier\n';

for (const [line, expected] of [
    ['reads View message "No such view"', 'No such view'],
    ['reads View as row by id message "Say \\"no\\""', 'Say "no"'],
    ['reads View message $strings.views.missing', '$strings.views.missing'],
]) {
    describe(`when parsing the reads line '${line}'`, () => {
        const result = parse(prefix + `        ${line}`);
        const read = dependencySourcesOf(result.value!.modules[0].features[0].slices[0].commands[0]).reads![0];
        it('should keep the authored message', () => { read.message!.should.equal(expected); });
        it('should report nothing', () => { result.diagnostics.should.have.lengthOf(0); });
    });
}

describe('when parsing a reads line without a message', () => {
    const result = parse(prefix + '        reads View as row');
    it('should leave the message out of the syntax', () => {
        ('message' in dependencySourcesOf(result.value!.modules[0].features[0].slices[0].commands[0]).reads![0]).should.be.false;
    });
});

for (const line of ['reads View message', 'reads View message ""', 'reads View message unquoted', 'reads View message $strings.']) {
    describe(`when parsing the malformed reads line '${line}'`, () => {
        it('should report an invalid reads message', () => {
            parse(prefix + `        ${line}`).diagnostics.map(diagnostic => diagnostic.code).should.include(DiagnosticCodes.InvalidReadsMessage);
        });
    });
}

describe('when a reaction read carries a message', () => {
    it('should report a message nothing can show', () => {
        parse('module M\n  feature F\n    slice Automation S\n      reaction R\n        when E\n          reads View message "Gone"').diagnostics.map(diagnostic => diagnostic.code).should.include(DiagnosticCodes.ReadsMessageWithoutRefusal);
    });
});
