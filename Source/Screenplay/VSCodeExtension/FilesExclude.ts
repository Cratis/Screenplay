// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.


// Matches a path, relative to a workspace folder, against the globs of VS Code's files.exclude setting. A glob
// that matches a folder leaves out everything beneath it, as VS Code's own search does. An entry whose value is
// a condition on sibling files (the object form) is not evaluated here.
export function matchesFilesExclude(relativePath: string, exclude: Readonly<Record<string, unknown>> | undefined): boolean {
    if (exclude === undefined) return false;
    const segments = relativePath.split('/');
    const candidates = segments.map((_, index) => segments.slice(0, index + 1).join('/'));
    return Object.entries(exclude)
        .filter(([, enabled]) => enabled === true)
        .some(([glob]) => {
            const expression = expressionOf(glob);
            return candidates.some(candidate => expression.test(candidate));
        });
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
