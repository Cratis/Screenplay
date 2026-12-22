// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { parse } from '../../ScreenplayCompiler';
import { CommandReadMode } from '../../Syntax/CommandReadMode';
import { mergeDocuments } from '../PlayFolderMerge';

describe('when composing command reads', () => {
    it.each([['protected', CommandReadMode.Protected], ['legacy', CommandReadMode.Legacy]])('should inherit %s mode without redeclaring it in fragments', (spelling, mode) => {
        const merged = mergeDocuments([
            parse(`command reads ${spelling}`, 'application.play'),
            parse('module M\n  feature F\n    slice StateChange S\n      command Submit\n        value String', 'module.play'),
        ]);
        merged.success.should.be.true;
        merged.value.commandReadMode!.should.equal(mode);
    });

    it.each([
        ['protected', 'protected', CommandReadMode.Protected],
        ['protected', 'legacy', CommandReadMode.Protected],
        ['legacy', 'protected', CommandReadMode.Legacy],
        ['legacy', 'legacy', CommandReadMode.Legacy],
    ])('should refuse a second declaration across files (%s then %s)', (first, second, mode) => {
        const merged = mergeDocuments([
            parse(`command reads ${first}`, 'application.play'),
            parse(`command reads ${second}`, 'other.play'),
        ]);
        merged.success.should.be.false;
        merged.diagnostics.map(({ code, severity, location }) => [code, severity, location.path])
            .should.deep.equal([[DiagnosticCodes.InvalidCommandReadsDeclaration, 'error', 'other.play']]);
        merged.value.commandReadMode!.should.equal(mode);
    });

    it('should refuse a preamble in a placed fragment', () => {
        const merged = mergeDocuments([
            parse('module M', 'application.play'),
            parse('command reads protected', 'fragment.play', ['M']),
        ]);
        merged.success.should.be.false;
        merged.diagnostics.some(diagnostic => diagnostic.code === DiagnosticCodes.InvalidCommandReadsDeclaration && diagnostic.location.path === 'fragment.play').should.be.true;
    });
});
