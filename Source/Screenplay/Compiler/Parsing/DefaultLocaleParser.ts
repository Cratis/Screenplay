// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { dotNetWhitespace } from '../Text/patterns';
import type { LineReader } from './LineReader';
import type { SourceLine } from './SourceLine';
import { commentStart } from './SourceLineSplitter';

const declarationWords = `default${dotNetWhitespace}+locale`;
const declarationStart = new RegExp(`^${dotNetWhitespace}*${declarationWords}`, 'u');
const declarationPrefix = new RegExp(`^${declarationWords}(?:${dotNetWhitespace}|$)`, 'u');
const leadingWhitespace = new RegExp(`^${dotNetWhitespace}+`, 'u');
const trailingWhitespace = new RegExp(`${dotNetWhitespace}+$`, 'u');

const language = '(?:[A-Za-z]{2,3}(?:-[A-Za-z]{3}){0,3}|[A-Za-z]{4,8})';
const script = '(?:-[A-Za-z]{4})?';
const region = '(?:-(?:[A-Za-z]{2}|[0-9]{3}))?';
const variants = '(?<variants>(?:-(?:[A-Za-z0-9]{5,8}|[0-9][A-Za-z0-9]{3}))*)';
const extensions = '(?<extensions>(?:-[0-9A-WY-Za-wy-z](?:-[A-Za-z0-9]{2,8})+)*)';
const privateUse = '[Xx](?:-[A-Za-z0-9]{1,8})+';
const langtag = `${language}${script}${region}${variants}${extensions}(?:-${privateUse})?`;
const declaration = new RegExp(`^${declarationWords}${dotNetWhitespace}+(?<tag>${langtag}|${privateUse})$`, 'u');

// The irregular grandfathered tags already fail the grammar. Refuse its regular grandfathered subset too.
const grandfathered = new Set(['art-lojban', 'cel-gaulish', 'no-bok', 'no-nyn', 'zh-guoyu', 'zh-hakka', 'zh-min', 'zh-min-nan', 'zh-xiang']);

// Re-read the raw line only for this root directive; the rest of the TS grammar keeps its existing trimming.
export function readDefaultLocaleDeclaration(line: SourceLine): SourceLine | undefined {
    const raw = line.raw.slice(line.contentOffset ?? 0);
    if (!declarationStart.test(raw)) return undefined;
    const text = readLine(raw);
    return declarationPrefix.test(text.content) ? { ...line, ...text } : undefined;
}

export function skipDefaultLocaleBody(reader: LineReader, parentIndent: number): boolean {
    const lookahead = reader.fork();
    let hasBody = false;
    for (let line = lookahead.takeRaw(); line !== undefined; line = lookahead.takeRaw()) {
        const { content, indent } = readLine(line.raw);
        if (content.length !== 0) {
            if (indent <= parentIndent) break;
            hasBody = true;
        }
        reader.takeRaw();
    }
    return hasBody;
}

function readLine(raw: string): Pick<SourceLine, 'indent' | 'content'> {
    const indent = leadingWhitespace.exec(raw)?.[0].length ?? 0;
    const body = raw.substring(indent);
    const comment = commentStart(body);
    const content = (comment < 0 ? body : body.slice(0, comment)).replace(trailingWhitespace, '');
    return { indent, content };
}

export function parseDefaultLocaleTag(content: string): string | undefined {
    const groups = declaration.exec(content)?.groups;
    if (groups === undefined || grandfathered.has(groups.tag.toLowerCase())) return undefined;
    const variants = subtags(groups.variants);
    const singletons = subtags(groups.extensions).filter(subtag => subtag.length === 1);
    return areUnique(variants) && areUnique(singletons) ? groups.tag : undefined;
}

const subtags = (group: string | undefined): string[] => (group ?? '').split('-').filter(Boolean);
const areUnique = (values: string[]): boolean => new Set(values.map(value => value.toLowerCase())).size === values.length;
