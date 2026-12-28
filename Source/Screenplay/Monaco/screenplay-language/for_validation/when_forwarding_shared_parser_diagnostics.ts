// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import vectors from '../../../Compiler/Conformance/diagnostics.json';
import { diagnosticCodes } from '../diagnostic-codes';
import { compileApplication, parseForAuthoring } from '@cratis/screenplay-compiler';
import { validateLines } from '../validation';

const sharedCodes = new Set(['PLAY0351', 'PLAY0661', 'PLAY0662', 'PLAY0721', 'PLAY0700', 'PLAY0701', 'PLAY0465', 'PLAY0560', 'PLAY0561', 'PLAY0562', 'PLAY0563', 'PLAY0564', 'PLAY0514', 'PLAY0515', 'PLAY0518', 'PLAY0519', 'PLAY0341', 'PLAY0342', 'PLAY0343', 'PLAY0344', 'PLAY0391', 'PLAY0453', 'PLAY0478', 'PLAY1206', 'PLAY1207', 'PLAY1209', 'PLAY1210', 'PLAY0666',
    'PLAY0195', 'PLAY0245', 'PLAY0247', 'PLAY0248', 'PLAY0251', 'PLAY0252', 'PLAY0290', 'PLAY0326', 'PLAY0442', 'PLAY0443', 'PLAY0444', 'PLAY0450', 'PLAY0468', 'PLAY0888', 'PLAY0889', 'PLAY0942', 'PLAY0943']);
const cases = (vectors as { cases: { name: string; source: string[]; diagnostics: string[]; validate?: boolean; files?: Record<string, string[]>; roots?: string[]; registeredTriggers?: string[] }[] }).cases.filter(vector => vector.diagnostics.some(diagnostic => sharedCodes.has(diagnostic.split('@')[0])));

describe('when forwarding shared parser diagnostics', () => {
    it.each(cases)('should preserve the shared diagnostics in $name', vector => {
        // A vector without validation records syntax findings only, while the editor also resolves the commands its actions name.
        const syntaxOnly = vector.validate !== true && !vector.diagnostics.some(diagnostic => diagnostic.startsWith(`${diagnosticCodes.unknownCommand}@`));
        const expected = vector.diagnostics.filter(diagnostic => sharedCodes.has(diagnostic.split('@')[0]));
        const registrations = 'registeredTriggers' in vector ? new Map(vector.registeredTriggers?.map(name => [name, null] as const)) : undefined;
        const path = vector.roots?.[0];
        const lines = path === undefined ? vector.source : vector.files![path];
        const compilerDiagnostics = vector.files === undefined
            ? registrations === undefined ? undefined : parseForAuthoring(lines.join('\n'), undefined, undefined, true, undefined, undefined, registrations).diagnostics
            : compileApplication(new Map(Object.entries(vector.files).map(([file, source]) => [file, source.join('\n')])), vector.roots).diagnostics.filter(diagnostic => diagnostic.location.path === path);
        const reported = validateLines(lines, { compilerDiagnostics, path }).filter(issue => sharedCodes.has(issue.code ?? '') && !(syntaxOnly && issue.code === diagnosticCodes.unknownCommand)).map(issue => `${issue.code}@${issue.line + 1}`);
        reported.should.deep.equal(expected);
    });
    it('should register every shared forwarded code', () => {
        [...sharedCodes].every(code => Object.values(diagnosticCodes).some(registered => registered === code)).should.be.true;
    });
});

const nativeOnly = ['PLAY0530', 'PLAY0531', 'PLAY0532', 'PLAY0533', 'PLAY0534', 'PLAY0535', 'PLAY0536', 'PLAY0537',
    'PLAY0345', 'PLAY0346', 'PLAY0347', 'PLAY0348', 'PLAY0540', 'PLAY0541', 'PLAY0542', 'PLAY0544', 'PLAY0546', 'PLAY0690', 'PLAY1211', 'PLAY1212'];

describe('when receiving C#-only diagnostics from a Monaco host', () => {
    it.each(nativeOnly)('should preserve supplied %s without synthesizing it', code => {
        const source = ['module M'];
        validateLines(source).filter(issue => issue.code === code).should.deep.equal([]);
        const supplied = { code, severity: 'warning' as const, message: 'Native compiler finding', location: { line: 1, column: 1 } };
        validateLines(source, { compilerDiagnostics: [supplied] }).filter(issue => issue.code === code).map(issue => issue.message).should.deep.equal([supplied.message]);
        Object.values(diagnosticCodes).some(registered => registered === code).should.be.true;
    });
});
