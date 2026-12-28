// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/** The host directories one installation attempt owns. */
export interface HostProfile {
    readonly userData: string;
    readonly extensions: string;
}

/** What a finished or timed out VS Code CLI process left behind. */
export interface CliResult {
    readonly status: number | null;
    readonly stdout?: string | null;
    readonly stderr?: string | null;
    readonly error?: NodeJS.ErrnoException;
}

/** Runs the VS Code CLI against a profile. */
export interface VSCodeCli {
    install(profile: HostProfile): CliResult;
    list(profile: HostProfile): CliResult;
}

const listingAttempts = 3;

/**
 * Install the packaged VSIX and return the profile that holds it. The CLI can crash or hang after a completed
 * installation, so the listing of the exact version decides. Anything else gets one more attempt in a clean profile.
 */
export function installVsix(cli: VSCodeCli, expected: string, profiles: { first: HostProfile; createClean: () => HostProfile }, warn: (message: string) => void): HostProfile {
    const failure = attemptInstall(cli, expected, profiles.first, warn);
    if (!failure) return profiles.first;

    warn(`${failure}\nRetrying the VSIX installation once in a clean profile.`);
    const clean = profiles.createClean();
    const retryFailure = attemptInstall(cli, expected, clean, warn);
    if (!retryFailure) return clean;

    throw new Error(`${retryFailure}\nFirst attempt: ${failure}`);
}

function attemptInstall(cli: VSCodeCli, expected: string, profile: HostProfile, warn: (message: string) => void): string | undefined {
    const installed = cli.install(profile);
    const listed = listExtensions(cli, profile, warn);
    const timedOut = installed.error?.code === 'ETIMEDOUT';
    const verified = !listed.error && listed.status === 0 && (listed.stdout ?? '').split(/\r?\n/).some(line => line.trim() === expected);
    if (!verified || (installed.error && !timedOut)) {
        return `VSIX installation failed: ${installed.status}; expected ${expected}; verification exit: ${listed.status}; install error: ${installed.error?.message ?? 'none'}; verification error: ${listed.error?.message ?? 'none'}; extension listing:\n${outputOf(listed)}`;
    }

    if (timedOut) warn(`VSIX installation CLI timed out, but verified ${expected} is installed.`);
    else if (installed.status !== 0) warn(`VSIX installation CLI exited ${installed.status}, but verified ${expected} is installed.`);
    return undefined;
}

function listExtensions(cli: VSCodeCli, profile: HostProfile, warn: (message: string) => void): CliResult {
    for (let attempt = 1; ; attempt++) {
        const listed = cli.list(profile);
        if (listed.status === 0 || !outputOf(listed).includes('FATAL ERROR: v8::ToLocalChecked Empty MaybeLocal') || attempt === listingAttempts) return listed;
        warn(`Extension listing crashed with exit ${listed.status}; retrying verification (${attempt}/${listingAttempts - 1}).`);
    }
}

function outputOf(result: CliResult): string {
    return `${result.stdout ?? ''}\n${result.stderr ?? ''}`;
}
