// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/** Returns the published reference entry for a PLAY diagnostic, if it has a PLAY code. */
export function diagnosticDocumentationUrl(code: string | undefined): string | undefined {
    if (code === undefined || !/^PLAY[0-9]{4}$/.test(code)) return undefined;
    return `https://www.cratis.io/screenplay/diagnostics/#${code.toLowerCase()}`;
}
