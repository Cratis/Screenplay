// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { dotNetWhitespace } from '../Text/patterns';

const declarationWords = `default${dotNetWhitespace}+locale`;
export const defaultLocalePrefix = new RegExp(`^${declarationWords}(?:${dotNetWhitespace}|$)`, 'u');
// At the lexer boundary, recognize FEFF too so JS trimming cannot erase it and make the declaration valid.
export const defaultLocaleLine = new RegExp(`^(?:${dotNetWhitespace}|\\uFEFF)*${declarationWords}(?:${dotNetWhitespace}|\\uFEFF|$)`, 'u');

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

export function parseDefaultLocaleTag(content: string): string | undefined {
    const groups = declaration.exec(content)?.groups;
    if (groups === undefined || grandfathered.has(groups.tag.toLowerCase())) return undefined;
    const variants = subtags(groups.variants);
    const singletons = subtags(groups.extensions).filter(subtag => subtag.length === 1);
    return areUnique(variants) && areUnique(singletons) ? groups.tag : undefined;
}

const subtags = (group: string | undefined): string[] => (group ?? '').split('-').filter(Boolean);
const areUnique = (values: string[]): boolean => new Set(values.map(value => value.toLowerCase())).size === values.length;
