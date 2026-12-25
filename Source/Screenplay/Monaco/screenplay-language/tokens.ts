// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { languages } from 'monaco-editor';
import {
    clauseKeywords,
    designKeywords,
    codeBlockTags,
    constructKeywords,
    primitiveTypes,
    sliceTypes,
} from './language';
import { MonarchTokenRules, SubLanguage } from './sub-language-registry';
import { bmpWordCharacters } from './bmp-word-characters';

const clockRules: MonarchTokenRules = [
    [/^(default)(\s+)(locale)(?=\s+[A-Za-z])/, ['keyword', 'white', 'keyword']],
    [/^(time)(\s+)(zone)(\s+)(configurable\s+default\s+)?(?=")/, ['keyword', 'white', 'keyword', 'white', 'keyword']],
    [/^(\s*)(calendar)(\s+)(?="|from\s+\$context\.)/, ['white', 'keyword', 'white']],
    [/^(\s*)(given)(\s+)(time)(\s+)(zone)(?=\s+")/, ['white', 'keyword', 'white', 'keyword', 'white', 'keyword']],
    [/^(\s*)(given)(\s+)(clock)(?=\s+")/, ['white', 'keyword', 'white', 'keyword']],
    [/\b(date)(\s+)(of)(\s+)(today|now)\b/, ['keyword', 'white', 'keyword', 'white', 'keyword']],
    [/\b(today|now)(\s*)([+-])(\s*)(\d+)(\s+)(days?|hours?|minutes?)\b/, ['keyword', 'white', 'operator', 'white', 'number', 'white', 'keyword']],
    [/\b(today|now)(\s*)([+-])(\s*)([A-Za-z_][\w]*(?:\.[A-Za-z_][\w]*)?)(\s+)(days?|hours?|minutes?)\b/, ['keyword', 'white', 'operator', 'white', 'identifier', 'white', 'keyword']],
    [/([<>=!]=?\s+)(now|today)\b/, ['operator', 'keyword']],
];

// Maps a Screenplay inline code tag to the Monaco language id used for embedded highlighting.
// Declaration registration must not globally reserve existing property names.
// Ambiguous standalone operation headers are supplied by typed semantic tokens.
const contextualConstructs = new Set(['operation', 'system', 'ability', 'eventsource', 'purpose', 'context', 'runs', 'time', 'statemachine', 'workflow', 'agents', 'platform', 'extension', 'setting', 'activation', 'scenario', 'step']);

const embeddedLanguages: Record<string, string> = {
    csharp: 'csharp',
    java: 'java',
    typescript: 'typescript',
    react: 'typescript',
    html: 'html',
    sql: 'sql',
};

function subLanguageState(keyword: string): string {
    return `subLanguage_${keyword}`;
}

// A construct keyword at the start of a line ends any indented sub-language block.
function subLanguageExitRule(subLanguages: SubLanguage[]): MonarchTokenRules[number] {
    const exitKeywords = [...constructKeywords.filter(keyword => !contextualConstructs.has(keyword)), ...subLanguages.map((subLanguage) => subLanguage.keyword)];
    return [
        new RegExp(`^\\s*(?:${exitKeywords.join('|')})\\b`),
        { token: '@rematch', next: '@pop' },
    ];
}

// Shared across the composite `.play` tokenizer and every standalone sub-language tokenizer
// (comments, `$`-prefixed context variables, strings, numbers, operators, delimiters, whitespace).
export const commonTokenRules: MonarchTokenRules = [
    [/\/\/.*$/, 'comment'],
    [/\$(?:context|identity|eventContext|eventSourceId|causedBy|refusal|result|failure|eventContent)(?:\.\w+)*/, 'variable.predefined'],
    [/\$(?:env|secrets|strings)\.[\w.]+/, 'variable.predefined'],
    [/\$\.[\w.]*/, 'variable.predefined'],
    [/"(?:[^"\\]|\\.)*"/, 'string'],
    [/"(?:[^"\\]|\\.)*$/, 'string.invalid'],
    [/\d+(?:ms|s|m|h|d)\b/, 'number'],
    [/-?\d+\.\d+/, 'number.float'],
    [/-?\d+/, 'number'],
    [/=>|==|!=|>=|<=|[><=:?+-]/, 'operator'],
    [/[[\](),.]/, 'delimiter'],
    [/\s+/, 'white'],
];

export function createTokensProvider(subLanguages: SubLanguage[]): languages.IMonarchLanguage {
    const tokenizer: Record<string, MonarchTokenRules> = {
        // Monarch starts in the first declared state.
        root: [
            [new RegExp(`^(\\s*)(example)(\\s+)([A-Z][${bmpWordCharacters}]*)(\\s*)(:)(\\s*)([A-Z][${bmpWordCharacters}.]*)(?=\\s*(?://.*)?$)`),
                ['white', 'keyword', 'white', 'type.identifier', 'white', 'operator', 'white', 'type.identifier']],
            [/^(\s*)(scenario)(\s+)([A-Za-z_]\w*)(?=\s*(?:\/\/.*)?$)/,
                ['white', 'keyword', 'white', { token: 'type.identifier', next: '@scenarioBody.$1' }]],
            ...clockRules,
            [/^(\s*)(choose)(\s+)([a-z_]\w*)(\s+)(from)(\s+)(query)(\s+)([\w.]+)(\s+)(show)(\s+)([a-z_]\w*)\b/,
                ['white', 'keyword', 'white', 'identifier', 'white', 'keyword', 'white', 'keyword', 'white', 'type.identifier', 'white', 'keyword', 'white', 'identifier']],
            [/^(\s*)(search)(?=\s+sets\s+)/, ['white', 'keyword']],
            [/^(\s*)(tone)(?=\s+[a-z_]\w*\s*(?:\/\/.*)?$)/, ['white', 'keyword']],
            [/^(\s*(?:otherwise\s+)?)(success|warning|danger)(?=\s+")/, ['keyword', 'keyword']],
            [/^(\s*filter\s+\w+\s+\S+(?:\s+optional)?\s+)(matching)(?=\s+)/, ['keyword', 'keyword']],
            [/^(\s*)(direction)(\s+)(inbound|outbound)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'keyword']],
            [new RegExp(`^()(purpose)(\\s+)([A-Za-z_][${bmpWordCharacters}]*)(?=\\s*(?://.*)?$)`), ['white', 'keyword', 'white', { token: 'type.identifier', next: '@purposeBody.$1' }]],
            [/^(\s*)(parameter)(\s+)([a-z_]\w*)(\s+)([\w.]+(?:\[\])?(?:\s+optional)?)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'identifier', 'white', 'type.identifier']],
            [/^(\s*)(case)(\s+)([A-Za-z_]\w*)(?=\s*(?:[a-z_]\w*\s*=|\/\/|$))/, ['white', 'keyword', 'white', 'type.identifier']],
            [/\b(case)(\.)([a-z_]\w*)\b/, ['keyword', 'delimiter', 'identifier']],
            [/^(\s*)(concept)(\s+)([^\s:]+)(\s*:\s*)(\w+)((?:\s+(?:@?pii|personal|@?sensitive|secret))*)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'type.identifier', 'operator', { token: 'type.identifier', next: '@conceptBody.$1' }, 'keyword']],
            [/^()(context)(?=\s*(?:\/\/.*)?$)/, ['white', { token: 'keyword', next: '@applicationContextBody.$1' }]],
            [/^()(agents)(?=\s*(?:\/\/.*)?$)/, ['white', { token: 'keyword', next: '@agentsBody.$1' }]],
            [/^(\s*)(context)(\s+)(from)\b/, ['white', 'keyword', 'white', 'keyword']],
            [/^(platform)(\s+)(standard(?:-oauth)?)\b/, ['keyword', 'white', 'keyword']],
            [/^(command)(\s+)(reads)(\s+)(protected)(?=\s*(?:\/\/.*)?$)/, ['keyword', 'white', 'keyword', 'white', 'keyword']],
            [/^(reaction)(\s+)(batches)(\s+)(atomic)(?=\s*(?:\/\/.*)?$)/, ['keyword', 'white', 'keyword', 'white', 'keyword']],
            [/^(numbers)([ \t]+)(exact)(?=[ \t]*(?:(?:\/\/|#).*)?$)/, ['keyword', 'white', 'keyword']],
            [/^(eventsource)(\s+)([A-Za-z_]\w*)(?=\s*(?:\/\/.*)?$)/, ['keyword', 'white', 'type.identifier']],
            [/^([ \t]+)(prefix)(?=[ \t]+")/, ['white', 'keyword']],
            [/^(system)(\s+)([A-Z]\w*)(?=\s*(?:\/\/.*)?$)/, ['keyword', 'white', 'type.identifier']],
            // An ability sits under a system. Its effect class is a keyword; 'answers later' is contextual, so an input called answers keeps its name.
            [/^(\s*)(ability)(\s+)([A-Z]\w*)(\s+)(safe|idempotent|once)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'type.identifier', 'white', 'keyword']],
            [/^(\s*)(ability)(\s+)([A-Z]\w*)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'type.identifier']],
            // Extension contract lines are contextual: a property called icon or kind keeps its name.
            [/^(\s*)(display)(\s+)(name)(\s+)(".*?")(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'keyword', 'white', 'string']],
            [/^(\s*)(icon|image|caption|placeholder|frontend)(\s+)(".*?")(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'string']],
            [/^(\s*)(requires)(\s+)(stage|screenplay|platform|runtime)(\s+)(.+?)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'keyword', 'white', 'string']],
            [/^(\s*)(setting)(\s+)([A-Za-z_]\w*)(\s+)(public|secret)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'variable', 'white', 'keyword']],
            [/^(\s*)(component)(\s+)([A-Z]\w*)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'type.identifier']],
            [/^(\s*)(component)(\s+)([A-Za-z_]\w*)(\.)([A-Z]\w*)(\s+)([A-Za-z_]\w*)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'variable', 'delimiter', 'type.identifier', 'white', 'variable']],
            [/^(\s*)(with)(\s+)([A-Za-z_]\w*)(\s+)(from)(\s+)(signal)(\.)([A-Za-z_]\w*)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'variable', 'white', 'keyword', 'white', 'keyword', 'delimiter', 'variable']],
            [/^(\s*)(kind)(\s+)(react|mount|screenplay)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(backend)(\s+)(runtime)(\s+)(\S+)(\s+)(\S+)(\s+)(assembly)(\s+)(".*?")(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'keyword', 'white', 'identifier', 'white', 'number', 'white', 'keyword', 'white', 'string']],
            // System configuration lines are contextual, so a property called setting keeps its name.
            [/^(\s*)(extension)(\s+)(".*?")(?:(\s+)(version)(\s+)(\S+))?(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'string', 'white', 'keyword', 'white', 'number']],
            [/^(\s*)(setting)(\s+)([A-Za-z_]\w*)(\s+)(from)(\s+)(secret)(\s+)([A-Z]\w*)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'variable', 'white', 'keyword', 'white', 'keyword', 'white', 'type.identifier']],
            [/^(\s*)(activation)(\s+)(always|on)(?:(\s+)(demand)(?:(\s+)(idle)(\s+)(after)(\s+)(\d+)(\s+)(seconds?|minutes?|hours?|days?))?)?(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'keyword', 'white', 'keyword', 'white', 'keyword', 'white', 'keyword', 'white', 'number', 'white', 'keyword']],
            [/^(secret)(\s+)([A-Z]\w*)(?=\s*(?:\/\/.*)?$)/, ['keyword', 'white', 'type.identifier']],
            [/^(\s*)(answers)(\s+)(later)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'keyword']],
            // 'runs' is contextual: only a reaction's identity line is a keyword; a property called runs keeps its name.
            [/^(\s*)(runs)(\s+)(as)(\s+)(system)\b/, ['white', 'keyword', 'white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(produces\s+operation)(\s+)([A-Z]\w*)(?=\s*(?:\/\/.*)?$)/,
                ['white', 'keyword', 'white', { token: 'type.identifier', next: '@operationBody.$1' }]],
            [/^(\s*)(given\s+operation)(\s+)([\w.]+)(\s+)(fails)(?=\s*(?:\/\/.*)?$)/,
                ['white', 'keyword', 'white', 'type.identifier', 'white', 'keyword']],
            [/^(\s*)(then\s+(?:operation|compensated|invokes))(\s+)([\w.]+)(?=\s*(?:\/\/.*)?$)/,
                ['white', 'keyword', 'white', 'type.identifier']],
            [new RegExp(`^(\\s*)(command)(\\s+)([A-Za-z_][${bmpWordCharacters}]*)(?=\\s*(?://.*)?$)`), ['white', 'keyword', 'white', { token: 'type.identifier', next: '@commandBody.$1' }]],
            [/^(\s*)(handler)(?=\s*(?:\/\/.*)?$)/, ['white', { token: 'keyword', next: '@handlerBody.$1' }]],
            [/^(\s*@?[a-z_]\w*\s+)([\w.]+(?:\[\])?(?:\?|\s+optional)?)(\s+)(generated)(\s+identifier|)(?=\s*(?:\/\/.*)?$)/,
                ['identifier', 'type.identifier', 'white', 'keyword', 'keyword']],
            [/^(\s*)(generated)(\s+)([a-z_]\w*)(\s*=(?!=|>))/, ['white', 'keyword', 'white', 'identifier', 'operator']],
            [/^(\s*)(then)(\s+)(returns)\b/, ['white', 'keyword', 'white', 'keyword']],
            // Only unambiguous response headers: two-token property declarations keep their names.
            [/^(\s*)(returns)(?=\s*(?:\/\/.*)?$|\s+@\w+\s*(?:\/\/.*)?$)/, ['white', 'keyword']],
            [/^(\s*@?[a-z_]\w*\s+)([\w.]+)(\s+)(key)(?=\s*(?:\/\/.*)?$)/, ['identifier', 'type.identifier', 'white', 'keyword']],
            // A modifier only after a complete type; names called optional remain ordinary names.
            [/^(\s*(?:by|filter)\s+[a-z_]\w*\s+)([\w.]+(?:\[\])?)(\s+)(optional)\b(?=\s*(?:from\b|\/\/|$))/,
                ['identifier', 'type.identifier', 'white', 'keyword']],
            // Query prefixes cannot fall back to being property names.
            [/^(?!\s*(?:by|filter)\s+)(\s*@?[a-z_]\w*\s+)([\w.]+(?:\[\])?)(\s+)(optional)\b(?=\s*(?:identifier\b|from\b|=(?!=|>)|\/\/|$))/,
                ['identifier', 'type.identifier', 'white', 'keyword']],
            [/^(\s*query\s+[A-Za-z_]\w*\s*=>\s*(?!observable\s+optional\s*(?:\/\/.*)?$)(?:observable\s+)?)([\w.]+(?:\[\])?)(\s+)(optional)\b(?=\s*(?:\/\/.*)?$)/,
                ['keyword', 'type.identifier', 'white', 'keyword']],
            [new RegExp(`^(\\s*)(given)(\\s+)(caller)(\\s+)(as)(\\s+)([A-Za-z_][${bmpWordCharacters}]*)(?=\\s*(?://.*)?$)`),
                ['white', 'keyword', 'white', 'keyword', 'white', 'keyword', 'white', 'type.identifier']],
            [/^(\s*)(given)(\s+)(identity)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(userName)(?=\s+")/, ['white', 'keyword']],
            [/^(\s*)(?:(by)(\s+))?([a-z_]\w*)(\s+)([\w.]+)(\s+)(from)(\s+)(\$(?:context\.)?identity\.(?:id|userName))\b/,
                ['white', 'keyword', 'white', 'identifier', 'white', 'type.identifier', 'white', 'keyword', 'white', 'variable.predefined']],
            // A specification's clock, trigger, capture and query steps - matched before a sub-language keyword
            // can claim 'capture' and read the rest of the specification as change data capture.
            [/^(\s*)(given|when)(\s+)(clock|capture|trigger|query)\b/, ['white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(then)(\s+)(result|no\s+(?:result|events))\b/, ['white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(then)(\s+)(events)(\s+)(in any order)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(when)(\s+)(redelivered)(\s+)([\w.]+)(\s+)(to)(\s+)([\w.]+)(?=\s*(?:\/\/.*)?$)/,
                ['white', 'keyword', 'white', 'keyword', 'white', 'type.identifier', 'white', 'keyword', 'white', 'type.identifier']],
            // Action subjects are header clauses, not new reserved property names.
            [/^(\s*)(action)(\s+)("(?:[^"\\]|\\.)*"|\$strings\.[\w.]+)(\s+)(for)(\s+)(item|screen)\b/,
                ['white', 'keyword', 'white', 'string', 'white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(action)(\s+)([\w.]+)(\s+)(for)(\s+)(item|screen)\b/,
                ['white', 'keyword', 'white', 'type.identifier', 'white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(item)(\s+)(\w+)(\s+)(action)(\s+)([\w.]+)(\s+)(for)(\s+)(item|screen)\b/,
                ['white', 'keyword', 'white', 'identifier', 'white', 'keyword', 'white', 'type.identifier', 'white', 'keyword', 'white', 'keyword']],
            // Guarded-action words are contextual; property names keep their ordinary meaning.
            [/^(\s*)(otherwise)(\s+)(hidden)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(otherwise)(\s+)(execute)(\s+)([\w.]+)(?=\s*(?:\/\/.*)?$)/,
                ['white', 'keyword', 'white', 'keyword', 'white', 'type.identifier']],
            [/^(\s*)(when)(\s+)(?=.+\s+execute\s+[\w.]+\s*(?:\/\/.*)?$)/,
                ['white', 'keyword', { token: 'white', next: '@guardedActionCondition' }]],
            [/^(\s*)(behavior)(\s+)([A-Za-z_]\w*)(?=\s*(?:\/\/.*)?$)/,
                ['white', 'keyword', 'white', { token: 'type.identifier', next: '@behaviorBody.$1' }]],
            [/^(\s*)(on)(\s+)(refused)(\s+)(by)(\s+)(validation|constraint|authorization)\b/,
                ['white', 'keyword', 'white', 'keyword', 'white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(on)(\s+)(refused)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'keyword']],
            // An invocation's outcome branches: `on returned`, `on failed` or `on <Outcome>`.
            [/^(\s*)(on)(\s+)(returned|failed)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(on)(\s+)([A-Z]\w*)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'type.identifier']],
            // An ability's scripted answer in a specification: `given Sys.Ability returns|answers <Outcome>|fails`.
            [/^(\s*)(given)(\s+)([A-Z]\w*\.[A-Z]\w*)(\s+)(returns|answers|fails)\b/, ['white', 'keyword', 'white', 'type.identifier', 'white', 'keyword']],
            [/^(\s*)(compute)(\s+)([a-z_]\w*)(\s*)(=)(\s*)(days)(\s+)(from)(\s+)([A-Za-z_]\w*)(\s+)(to)(\s+)([A-Za-z_]\w*)\b/,
                ['white', 'keyword', 'white', 'identifier', 'white', 'operator', 'white', 'keyword', 'white', 'keyword', 'white',
                    { cases: { today: 'keyword', '@default': 'identifier' } }, 'white', 'keyword', 'white',
                    { cases: { today: 'keyword', '@default': 'identifier' } }]],
            // A workflow compute node and an approval answered through an ability.
            [/^(\s*)(compute)(\s+)([A-Z]\w*)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'type.identifier']],
            [/^(\s*)(on)(\s+)([\w-]+)\b/, ['white', 'keyword', 'white', { token: 'keyword', next: '@interactionBody.$1' }]],
            [/^(\s*)(acknowledge)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword']],
            // A quoted import names .play files rather than a qualified name - the path reads as a link.
            [/^(\s*)(import)(\s+)("[^"\\]*")/, ['white', 'keyword', 'white', 'string.link']],
            // Retain the header indent so event metadata stops at the enclosing block boundary.
            [/^(\s*)((?:(?:produces|public)\s+)?event)(\s+)([A-Za-z_]\w*)(\s+)(generation)(\s+)(\d+)(?=\s*(?:from\s+"(?:[^"\\]|\\.)*"\s*)?(?:\/\/.*)?$)/,
                ['white', 'keyword', 'white', 'type.identifier', 'white', 'keyword', 'white', { token: 'number', next: '@eventBody.$1' }]],
            [/^(\s*)((?:(?:produces|public)\s+)?event)(\s+)([A-Za-z_]\w*)(?=\s*(?:from\s+"(?:[^"\\]|\\.)*"\s*)?(?:\/\/.*)?$)/,
                ['white', 'keyword', 'white', { token: 'type.identifier', next: '@eventBody.$1' }]],
            // A tagged opening fence carries the embedded language; legacy tag lines still highlight.
            ...codeBlockTags.map(
                (tag): MonarchTokenRules[number] => [
                    new RegExp(`^\\s*\\x60\\x60\\x60${tag}\\s*$`),
                    { token: 'string.quote', next: `@codeBlock.${embeddedLanguages[tag]}`, nextEmbedded: embeddedLanguages[tag] },
                ],
            ),
            // Inline code block tags at end of line open an embedded code block.
            ...codeBlockTags.map(
                (tag): MonarchTokenRules[number] => [
                    new RegExp(`\\b${tag}\\b(?=\\s*$)`),
                    { token: 'keyword.tag', next: `@codeBlockPending.${embeddedLanguages[tag]}` },
                ],
            ),
            // Sub-language constructs switch to the registered sub-language's token rules.
            ...subLanguages.map(
                (subLanguage): MonarchTokenRules[number] => [
                    new RegExp(`\\b${subLanguage.keyword}\\b`),
                    { token: 'keyword', next: `@${subLanguageState(subLanguage.keyword)}` },
                ],
            ),
            // Typed documentation names are properties, not metadata directives.
            [/^(\s*)(documentation)(?=\s+[\w.]+(?:\[\])?(?:\?|\s+optional)?\s*(?:identifier\b|generated\b|=(?!=|>)|\/\/|$))/,
                ['white', 'identifier']],
            // A bare description or documentation keyword opens a fenced prose block.
            [/\b(?:description|documentation)\b(?=\s*(?:\/\/.*)?$)/, { token: 'keyword', next: '@descriptionBlockPending' }],
            [/\brow-click\b/, 'keyword'],
            // A leading @ escapes a name that collides with a directive keyword - it is a name, not an attribute.
            [/^\s*@[a-z_]\w*/, 'identifier'],
            [/@\w+/, 'annotation'],
            [
                new RegExp(`[A-Z][${bmpWordCharacters}]*`),
                {
                    cases: {
                        '@sliceTypes': 'keyword.type',
                        '@primitiveTypes': 'type',
                        '@default': 'type.identifier',
                    },
                },
            ],
            [
                new RegExp(`[a-z_][${bmpWordCharacters}]*`),
                {
                    cases: {
                        '@keywords': 'keyword',
                        '@default': 'identifier',
                    },
                },
            ],
            { include: '@common' },
        ],

        scenarioBody: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            [/^(\s*)(step)(\s+)([A-Za-z_]\w*)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'type.identifier']],
            { include: '@root' },
        ],

        guardedActionCondition: [
            [/(execute)(\s+)([\w.]+)(?=\s*(?:\/\/.*)?$)/, ['keyword', 'white', { token: 'type.identifier', next: '@pop' }]],
            { include: '@root' },
        ],

        behaviorBody: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            { include: '@root' },
        ],

        interactionBody: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            [/^(\s*)(otherwise)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword']],
            [/^(\s*)(when)(\s+)(?=item\.|\()/, ['white', 'keyword', 'white']],
            [/^(\s*)(execute)(\s+)([\w.]+)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'type.identifier']],
            { include: '@root' },
        ],

        agentsBody: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            [/^(\s*)(tokens)(\s+)(personal)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(command|query)(\s+)([\w.]+)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'type.identifier']],
            [/^(\s*)(scope)(\s+)(read|write|global)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(description)(?=\s+")/, ['white', 'keyword']],
            { include: '@root' },
        ],

        applicationContextBody: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            [/^(\s*)(@?[a-z_]\w*)(\s+)(time)(\s+)(zone)(?=\s*(?:\/\/.*)?$)/, ['white', 'identifier', 'white', 'type.identifier', 'white', 'type.identifier']],
            { include: '@root' },
        ],

        purposeBody: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            [/^(\s*)(basis|interest|condition|authorization|subjects|retention|recipient|transfer|erasure)(\s+)/, ['white', 'keyword', 'white']],
            [/\b(safeguard|exception)\b/, 'keyword'],
            { include: '@root' },
        ],

        generationLine: [
            [/^/, { token: '@rematch', next: '@pop' }],
            [/\b(prefix|case|alphabet|checksum|base64url|hex|base32|lower|upper|luhn|mod11|mod97)\b/, 'keyword'],
            { include: '@common' },
        ],

        conceptBody: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            [/^(\s*)(validate)(\s+)(checksum)(\s+)(luhn|mod11|mod97)\b/, ['white', 'keyword', 'white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(checksum)(\s+)(luhn|mod11|mod97)\b/, ['white', 'keyword', 'white', 'keyword']],
            [new RegExp(`^(\\s*)(@?[a-z_][${bmpWordCharacters}]*)(\\s*)(=)(\\s*)(-?(?:0|[1-9][0-9]*))(?=\\s*(?://.*)?$)`), ['white', 'identifier', 'white', 'operator', 'white', 'number']],
            [/^(\s*)(@?pii|personal|@?sensitive|secret)(\s+)(reason|scope|special|criminal)\b/, ['white', 'keyword', 'white', 'keyword']],
            [/^(\s*)(generate)(\s+)(uuidv7|uuid|ulid|typeid|nanoid|bytes|pattern|random|rule|sequence)\b/, ['white', 'keyword', 'white', { token: 'keyword', next: '@generationLine' }]],
            { include: '@root' },
        ],

        commandBody: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            [/^(\s*)(validate)(?=\s*(?:\/\/.*)?$)/, ['white', { token: 'keyword', next: '@commandValidation.$1' }]],
            { include: '@root' },
        ],

        commandValidation: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            [new RegExp(`^(\\s*)([${bmpWordCharacters}.]+)(\\s+)(rule)(\\s+)([A-Za-z_][${bmpWordCharacters}]*)(?=\\s*(?:severity\\s+\\w+|message\\s+.*|//.*|$))`),
                ['white', 'identifier', 'white', 'keyword', 'white', { token: 'type.identifier', next: '@namedRuleBody.$1' }]],
            { include: '@root' },
        ],

        namedRuleBody: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            [/^(\s*)(implementation)(?=\s*(?:\/\/.*)?$)/, ['white', { token: 'keyword', next: '@implementationBody.$1' }]],
            { include: '@root' },
        ],

        operationBody: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            [/^(\s*)(execute|compensate)(?=\s*(?:\/\/.*)?$)/, ['white', { token: 'keyword', next: '@operationPhase.$1' }]],
            [/^(\s*)(uses)(\s+)([A-Z]\w*)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword', 'white', 'type.identifier']],
            [/^(\s*)(@?[a-z_]\w*)(\s+)([\w.]+(?:\[\])?(?:\?|\s+optional)?)(?=\s*(?:=(?!=|>)|\/\/|$))/,
                ['white', 'identifier', 'white', 'type.identifier']],
            { include: '@root' },
        ],

        operationPhase: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            [/^(\s*)(implementation)(?=\s*(?:\/\/.*)?$)/, ['white', { token: 'keyword', next: '@implementationBody.$1' }]],
            { include: '@root' },
        ],

        handlerBody: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            [/^(\s*)(may\s+produce)(?=\s*(?:\/\/.*)?$)/, ['white', 'keyword']],
            [/^(\s*)(implementation)(?=\s*(?:\/\/.*)?$)/, ['white', { token: 'keyword', next: '@implementationBody.$1' }]],
            { include: '@root' },
        ],

        implementationBody: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            [/^(\s*)(hint)(?=\s+")/, ['white', 'keyword']],
            { include: '@root' },
        ],

        eventBody: [
            [/^(?!$S2[ \t]+|\s*$)/, { token: '@rematch', next: '@pop' }],
            [/^(\s*)(id)(?=\s+")/, ['white', 'keyword']],
            [/^(\s*)(documentation)(?=\s*(?:\/\/.*)?$)/, ['white', { token: 'keyword', next: '@descriptionBlockPending' }]],
            { include: '@root' },
        ],

        common: commonTokenRules,

        // After a code tag, the only thing allowed before the opening fence is whitespace.
        codeBlockPending: [
            [
                /^\s*```\s*$/,
                { token: 'string.quote', switchTo: '@codeBlock.$S2', nextEmbedded: '$S2' },
            ],
            [/^\s*[^\s`].*$/, { token: '@rematch', next: '@pop' }],
            [/\s+/, 'white'],
        ],

        codeBlock: [
            [/^\s*```\s*$/, { token: 'string.quote', next: '@pop', nextEmbedded: '@pop' }],
            [/[^`]+/, ''],
            [/`/, ''],
        ],

        // After a bare description, the only thing allowed before the opening fence is whitespace.
        descriptionBlockPending: [
            [/\/\/.*$/, 'comment'],
            [/^\s*```(?:text|markdown)?\s*$/, { token: 'string.quote', switchTo: '@descriptionBlock' }],
            [/^\s*[^\s`].*$/, { token: '@rematch', next: '@pop' }],
            [/\s+/, 'white'],
        ],

        descriptionBlock: [
            [/^\s*```\s*$/, { token: 'string.quote', next: '@pop' }],
            [/.+/, 'string'],
        ],
    };

    for (const subLanguage of subLanguages) {
        tokenizer[subLanguageState(subLanguage.keyword)] = [
            subLanguageExitRule(subLanguages),
            ...subLanguage.tokens,
            { include: '@common' },
            [/[A-Z]\w*/, 'type.identifier'],
            [/[a-z_]\w*/, 'identifier'],
        ];
    }

    return {
        defaultToken: '',
        tokenPostfix: '.play',
        ignoreCase: false,
        keywords: [...constructKeywords.filter(keyword => !contextualConstructs.has(keyword)), ...clauseKeywords.filter(keyword => !['context', 'matching', 'search', 'tone'].includes(keyword)), ...designKeywords, ...codeBlockTags],
        sliceTypes,
        primitiveTypes,
        tokenizer,
    } as languages.IMonarchLanguage;
}
