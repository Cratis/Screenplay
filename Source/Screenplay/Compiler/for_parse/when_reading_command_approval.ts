// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { formatSource } from '../Formatting/formatSource';
import { parse } from '../ScreenplayCompiler';
import { decodeExactSyntaxJson } from '../Syntax/StrictSyntaxJson';
import { toSyntaxJson } from '../Syntax/SyntaxJson';
import type { ApplicationSyntax } from '../Syntax/Structure';

const command = (syntax: ApplicationSyntax) => syntax.modules[0].features[0].slices[0].commands[0];
const source = (name: string, authorizedBy: string) => [
    'numbers exact', 'concept by : String', 'policy SignedIn', '  require authenticated', 'policy Reviewers', '  require role "reviewer"',
    'policy identifier', '  require role "approver"', 'persona Clerk', '  policy Reviewers',
    'module Ledger', '  feature Settlements', '    slice StateChange Releases', '      command Release',
    '        identifier String', '        @approve by identifier', `        authorize ${authorizedBy}`, `        approve by ${name}`, '        produces event Released', ''
].join('\n');

describe('command approval', () => {
    it.each([['Reviewers', 'SignedIn'], ['Clerk', 'SignedIn'], ['identifier', 'Reviewers']])('retains %s while formatting and transporting the command', (name, authorizedBy) => {
        const formatted = formatSource(source(name, authorizedBy));
        expect(formatted.success).toBe(true);
        if (!formatted.success) return;
        const parsed = parse(formatted.text);
        expect(parsed.success).toBe(true);
        const transported = decodeExactSyntaxJson(JSON.stringify(toSyntaxJson(parsed.value))) as ApplicationSyntax;
        expect(command(transported).approve?.by).toBe(name);
        expect(command(transported).authorize).not.toBeNull();
        expect(command(transported).properties.map(property => property.name)).toEqual(['identifier', 'approve']);
        expect(command(transported).properties[1]).toMatchObject({ type: { name: 'by' }, isIdentifier: true });
    });

    it.each([' ', '\u0085'])('keeps the legacy approve property and its wire bytes with separator %j', separator => {
        const parsed = parse(['module M', '  feature F', '    slice StateChange S', '      command Release', `        approve${separator}String`].join('\n'));
        expect(parsed.success).toBe(true);
        expect(JSON.stringify(toSyntaxJson(command(parsed.value)))).toBe(
            '{"kind":"CommandSyntax","authorize":null,"description":null,"handler":null,"name":"Release","produces":[],' +
            '"properties":[{"kind":"PropertySyntax","isGenerated":false,"isIdentifier":false,"name":"approve",' +
            '"type":{"kind":"TypeRefSyntax","isCollection":false,"isOptional":false,"name":"String"}}],' +
            '"response":null,"stream":null,"streamCandidates":[],"validations":[]}');
    });

    it('points agent authors at the command clause without accepting approval in the allowlist', () => {
        const parsed = parse('agents\n  tokens personal\n  approval by Reviewer\n');
        expect(parsed.success).toBe(false);
        expect(parsed.diagnostics).toEqual([expect.objectContaining({ code: 'PLAY0974', message: expect.stringContaining("'approve by'") })]);
    });
});
