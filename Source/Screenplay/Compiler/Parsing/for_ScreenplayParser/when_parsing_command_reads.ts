// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { parse } from '../../ScreenplayCompiler';
import { CommandReadMode } from '../../Syntax/CommandReadMode';
import { toSyntaxJson } from '../../Syntax/SyntaxJson';

describe('when parsing command reads', () => {
    for (const [source, mode] of [
        ['command reads protected', CommandReadMode.Protected],
        ['command  reads  protected // decision consistency', CommandReadMode.Protected],
        ['command reads legacy', CommandReadMode.Legacy],
        ['command  reads  legacy // explicit opt-out', CommandReadMode.Legacy],
    ] as const) {
        it(`should parse the explicit root mode in ${source}`, () => {
            const parsed = parse(source);
            parsed.success.should.be.true;
            parsed.value.commandReadMode!.should.equal(mode);
            (toSyntaxJson(parsed.value) as Record<string, unknown>).commandReadMode!.should.equal(mode);
        });
    }

    for (const [first, second, mode] of [
        ['protected', 'protected', CommandReadMode.Protected],
        ['protected', 'legacy', CommandReadMode.Protected],
        ['legacy', 'protected', CommandReadMode.Legacy],
        ['legacy', 'legacy', CommandReadMode.Legacy],
    ] as const) {
        it(`should refuse the second declaration (${first} then ${second})`, () => {
            const parsed = parse(`command reads ${first}\ncommand reads ${second}`);
            parsed.success.should.be.false;
            parsed.diagnostics.map(({ code, severity, location }) => [code, severity, location.line, location.column])
                .should.deep.equal([[DiagnosticCodes.InvalidCommandReadsDeclaration, 'error', 2, 1]]);
            parsed.value.commandReadMode!.should.equal(mode);
        });
    }

    for (const source of ['command reads unknown', 'command reads protected extra', 'command reads']) {
        it(`should refuse unknown or incomplete modes in ${source}`, () => {
            const parsed = parse(source);
            parsed.success.should.be.false;
            parsed.diagnostics.map(diagnostic => diagnostic.code).should.contain(DiagnosticCodes.InvalidCommandReadsDeclaration);
        });
    }

    it.each([
        ['protected', ['M']],
        ['protected', ['M', 'F']],
        ['legacy', ['M']],
        ['legacy', ['M', 'F']],
    ] satisfies [string, string[]][])('should refuse the %s preamble in %j', (mode, scope) => {
        const parsed = parse(`command reads ${mode}`, 'fragment.play', scope);
        parsed.success.should.be.false;
        parsed.diagnostics.map(diagnostic => diagnostic.code).should.contain(DiagnosticCodes.InvalidCommandReadsDeclaration);
        ('commandReadMode' in parsed.value).should.be.false;
    });

    for (const name of ['Submit', 'reads']) {
        it(`should not mistake the command ${name} for the preamble`, () => {
            const parsed = parse(`module M\n  feature F\n    slice StateChange S\n      command ${name}\n        value String`);
            parsed.success.should.be.true;
            ('commandReadMode' in parsed.value).should.be.false;
            parsed.value.modules[0].features[0].slices[0].commands[0].name.should.equal(name);
            ('commandReadMode' in (toSyntaxJson(parsed.value) as Record<string, unknown>)).should.be.false;
        });
    }
});
