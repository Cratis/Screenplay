// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { validateLines } from '@cratis/screenplay-language';
import { WorkspaceApplication } from '../WorkspaceApplication';

const cases = [
    { code: 'PLAY0466', source: ['slice Automation S', '  specification FiresExternal', '    when trigger External', '      unknown = true', '    then error'] },
    { code: 'PLAY0515', source: ['slice StateChange S', '  command C', '    id SecretId identifier'] },
    { code: 'PLAY0514', source: ['slice StateView S', '  event E', '  readmodel V', '    value String', '  projection P => V', '    from E', '      missing = "recorded"'] },
    { code: 'PLAY0515', source: ['slice Automation S', '  event E', '  reaction R', '    when External', '      produces E', '        for patient'] },
    { code: 'PLAY0515', source: ['slice Automation S', '  event E', '  reaction R', '    when External', '      patient PatientId', '      produces E', '        for patient'] },
    { code: 'PLAY0166', source: ['slice StateView S', '  projection P', '    remove with Missing'] },
    { code: 'PLAY0166', source: ['slice Translate S', '  capture C', '    source api', '      api LegacyApi', '    key id', '    append Missing', '      when added'] },
    { code: 'PLAY1263', source: ['slice StateView S', '  readmodel V', '    name String', '  query ListV => V[]', '    available when $context.region == "Nordics"', '    performer', '      file ListV.cs'] },
];

describe('when surfacing compiler consistency diagnostics across files', () => {
    it.each(cases)('should surface $code once in an imported fragment', ({ code, source }) => {
        const application = new WorkspaceApplication();
        application.set('application.play', 'import "types.play"\nmodule M\n  feature F\n    import "slice.play"');
        application.set('types.play', 'concept PatientId : Uuid pii\nconcept SecretId : Uuid secret\ntrigger External\n  patient PatientId');
        application.set('slice.play', source.join('\n'));
        const diagnostics = application.diagnosticsFor('slice.play');
        expect(diagnostics.filter(diagnostic => diagnostic.code === code)).toHaveLength(1);
        expect(validateLines(source, { application: application.symbolsExcept('slice.play'), placement: application.placementOf('slice.play'), path: 'slice.play', compilerDiagnostics: diagnostics }).filter(issue => issue.code === code)).toHaveLength(1);
    });

    it('should report the second of two forms with the same name in both editors', () => {
        const source = ['module M', '  form Entry for C', '  form Entry for C'];
        const application = new WorkspaceApplication();
        application.set('application.play', source.join('\n'));
        const compilerDiagnostics = application.diagnosticsFor('application.play');

        expect(validateLines(source, { application: application.symbolsExcept('application.play'), path: 'application.play', compilerDiagnostics })
            .filter(issue => issue.code === 'PLAY0209').map(issue => [issue.line, issue.severity])).toEqual([[2, 'error']]);
    });

    it('should report a rehearsal policy that needs a subject when the policy is imported', () => {
        const source = ['import "policies.play"', 'rehearsal Staging', '  authorize OwnsSubject'];
        const application = new WorkspaceApplication();
        application.set('application.play', source.join('\n'));
        application.set('policies.play', 'policy OwnsSubject\n  require claim "owner" matches subject');
        const path = 'application.play';
        const compilerDiagnostics = application.diagnosticsFor(path);

        expect(compilerDiagnostics.filter(diagnostic => diagnostic.code === 'PLAY1259')).toHaveLength(1);
        expect(validateLines(source, { application: application.symbolsExcept(path), path, compilerDiagnostics })
            .filter(issue => issue.code === 'PLAY1259').map(issue => [issue.line, issue.severity])).toEqual([[2, 'error']]);
    });
});
