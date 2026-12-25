// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { installVsix, type CliResult, type HostProfile } from '../tests/installVsix';

const expected = 'cratis.screenplay@0.1.0';
const first: HostProfile = { userData: 'u', extensions: 'extensions' };
const clean: HostProfile = { userData: 'u2', extensions: 'extensions2' };
const timedOut: CliResult = { status: null, error: Object.assign(new Error('spawnSync code ETIMEDOUT'), { code: 'ETIMEDOUT' }) };
const listing = (stdout: string): CliResult => ({ status: 0, stdout });

const install = (installs: CliResult[], listings: CliResult[]) => {
    const installedInto: HostProfile[] = [];
    const cli = {
        install: (profile: HostProfile) => { installedInto.push(profile); return installs[installedInto.length - 1]; },
        list: () => listings[installedInto.length - 1],
    };
    let used: HostProfile | undefined;
    let failure = '';
    try { used = installVsix(cli, expected, { first, createClean: () => clean }, () => { }); }
    catch (error) { failure = (error as Error).message; }
    return { used, failure, installedInto };
};

describe('when the install CLI does not finish cleanly', () => {
    it('should keep the profile when it timed out but the exact version is listed', () => {
        const result = install([timedOut], [listing(`${expected}\n`)]);
        result.used!.should.equal(first);
        result.installedInto.should.deep.equal([first]);
    });

    it('should use a clean profile when the first attempt installed nothing', () => {
        const result = install([timedOut, { status: 0 }], [listing(''), listing(expected)]);
        result.used!.should.equal(clean);
        result.installedInto.should.deep.equal([first, clean]);
    });

    for (const [name, stdout] of [['missing', ''], ['another version', 'cratis.screenplay@0.1.01']]) {
        it(`should fail after one retry when the extension is ${name}`, () => {
            const result = install([timedOut, timedOut], [listing(stdout), listing(stdout)]);
            result.failure.should.contain(`expected ${expected}`);
            result.installedInto.should.deep.equal([first, clean]);
        });
    }
});
