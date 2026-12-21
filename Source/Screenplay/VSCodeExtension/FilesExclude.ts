// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.


// Matches a path, relative to a workspace folder, against the globs of VS Code's files.exclude setting. A glob
// that matches a folder leaves out everything beneath it, as VS Code's own search does. An entry whose value is
// a condition on sibling files (the object form, { "when": "$(basename).ts" }) leaves out what it matches only
// while that sibling exists; siblingExists says whether a path, relative to the same folder, exists. Without it
// such an entry leaves nothing out.
export function matchesFilesExclude(
    relativePath: string,
    exclude: Readonly<Record<string, unknown>> | undefined,
    siblingExists?: (relativePath: string) => boolean,
): boolean {
    if (exclude === undefined) return false;
    const segments = relativePath.split('/');
    const candidates = segments.map((_, index) => segments.slice(0, index + 1).join('/'));
    return Object.entries(exclude)
        .filter(([, enabled]) => enabled === true || whenOf(enabled) !== undefined)
        .some(([glob, enabled]) => {
            const expression = expressionOf(glob);
            const when = enabled === true ? undefined : whenOf(enabled);
            return candidates.some(candidate => expression.test(candidate) && (when === undefined || hasSibling(candidate, when, siblingExists)));
        });
}

function whenOf(value: unknown): string | undefined {
    const when = typeof value === 'object' && value !== null ? (value as { when?: unknown }).when : undefined;
    return typeof when === 'string' ? when : undefined;
}

function hasSibling(candidate: string, when: string, siblingExists: ((relativePath: string) => boolean) | undefined): boolean {
    if (siblingExists === undefined) return false;
    const slash = candidate.lastIndexOf('/');
    const name = candidate.slice(slash + 1);
    const dot = name.lastIndexOf('.');
    const sibling = when.replace(/\$\(basename\)/g, dot > 0 ? name.slice(0, dot) : name);
    return siblingExists(slash < 0 ? sibling : `${candidate.slice(0, slash)}/${sibling}`);
}

const expressions = new Map<string, RegExp>();

function expressionOf(glob: string): RegExp {
    let expression = expressions.get(glob);
    if (expression === undefined) {
        expression = new RegExp(`^${translate(glob)}$`);
        expressions.set(glob, expression);
    }
    return expression;
}

function translate(glob: string): string {
    let result = '';
    let braces = 0;
    for (let index = 0; index < glob.length; index++) {
        const character = glob[index];
        if (glob.startsWith('**/', index)) {
            result += '(?:.*/)?';
            index += 2;
        } else if (glob.startsWith('/**', index) && index + 3 === glob.length) {
            result += '(?:/.*)?';
            index += 2;
        } else if (glob.startsWith('**', index)) {
            result += '.*';
            index += 1;
        } else if (character === '*') {
            result += '[^/]*';
        } else if (character === '?') {
            result += '[^/]';
        } else if (character === '{') {
            braces++;
            result += '(?:';
        } else if (character === '}' && braces > 0) {
            braces--;
            result += ')';
        } else if (character === ',' && braces > 0) {
            result += '|';
        } else if (character === '[') {
            const end = glob.indexOf(']', index + 2);
            if (end === -1) {
                result += '\\[';
            } else {
                const body = glob.slice(index + 1, end);
                result += body.startsWith('!') ? `[^${body.slice(1)}]` : `[${body}]`;
                index = end;
            }
        } else {
            result += character.replace(/[.+^$()|\\\]}]/g, '\\$&');
        }
    }
    return result;
}
