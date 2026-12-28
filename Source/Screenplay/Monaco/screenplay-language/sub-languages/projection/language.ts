// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { languages } from 'monaco-editor';

export const languageId = 'pdl';

// Keywords for the Projection Declaration Language
const KEYWORDS = [
    'projection',
    'description',
    'sequence',
    'all',
    'every',
    'on',
    'from',
    'key',
    'parent',
    'join',
    'automap',
    'no',
    'children',
    'nested',
    'identified',
    'by',
    'add',
    'subtract',
    'remove',
    'via',
    'with',
    'default',
    'increment',
    'decrement',
    'count',
    'set',
    'unset',
    'clear',
    'once',
    'insert',
    'first',
    'last',
    'sort',
    'ascending',
    'descending',
    'events',
    'id',
    'exclude',
    'variant',
    'enters',
] as const;

// Built-in expressions and functions
const BUILTINS = [
    '$eventSourceId',
    '$causedBy',
    '$eventContext',
    '$eventContent',
] as const;

// Operators
const OPERATORS = ['=', '+=', '-=', '=>', '.'];

export const configuration: languages.LanguageConfiguration = {
    comments: {
        lineComment: '#',
    },
    brackets: [
        ['{', '}'],
        ['[', ']'],
        ['(', ')'],
    ],
    autoClosingPairs: [
        { open: '{', close: '}' },
        { open: '[', close: ']' },
        { open: '(', close: ')' },
        { open: '"', close: '"' },
        { open: "'", close: "'" },
        { open: '`', close: '`' },
    ],
    surroundingPairs: [
        { open: '{', close: '}' },
        { open: '[', close: ']' },
        { open: '(', close: ')' },
        { open: '"', close: '"' },
        { open: "'", close: "'" },
        { open: '`', close: '`' },
    ],
    indentationRules: {
        increaseIndentPattern: /^.*(:|\bon\b|\ball\b|\bevery\b|\bchildren\b|\bnested\b|\bparent\b|\bvariant\b)\s*$/,
        decreaseIndentPattern: /^.*\}.*$/,
    },
    folding: {
        offSide: true,
        markers: {
            start: /^\s*(projection|all|every|on|children|nested|parent|variant)/,
            end: /^\s*$/,
        },
    },
    wordPattern: /@?[a-zA-Z_$][\w$-]*/,
};

export const monarchLanguage: languages.IMonarchLanguage = {
    defaultToken: '',
    tokenPostfix: '.pdl',

    keywords: KEYWORDS,
    builtins: BUILTINS,
    operators: OPERATORS,

    // Symbols
    symbols: /[=><!~?:&|+\-*/^%]+/,
    escapes: /\\(?:[abfnrtv\\"']|x[0-9A-Fa-f]{1,4}|u[0-9A-Fa-f]{4}|U[0-9A-Fa-f]{8})/,

    tokenizer: {
        root: [
            [/^\s*include unmatched joins(?=\s*(?:\/\/|$))/, 'keyword'],
            [/^(\s*)(from)(\s+)(@?\w+(?:\.@?\w+)*)(\s+)(key)(\s+)(@?\w+(?:\.@?\w+)*)(\s+)(update\s+only)\b/, ['white', 'keyword', 'white', 'identifier', 'white', 'keyword', 'white', 'identifier', 'white', 'keyword']],
            // Whitespace
            { include: '@whitespace' },

            // Template strings with ${...} interpolation
            [/`/, { token: 'string.template', next: '@templateString' }],

            // Escaped identifiers (@ prefix allows using keywords as identifiers)
            [/@[a-zA-Z_$][\w$]*/, 'identifier.escape'],

            // Check for uppercase keywords (error case - keywords must be lowercase)
            [
                /[A-Z][a-zA-Z_$][\w$]*/,
                {
                    cases: {
                        '@keywords': 'invalid',
                        '@default': 'identifier',
                    },
                },
            ],

            // Identifiers and keywords (lowercase only for keywords)
            [
                /[a-z_$][\w$]*/,
                {
                    cases: {
                        '@keywords': 'keyword',
                        '@builtins': 'variable.predefined',
                        '@default': 'identifier',
                    },
                },
            ],

            // Delimiters and operators
            [/[{}()[\]]/, '@brackets'],
            [/=>/, 'operator.arrow'],
            [
                /@symbols/,
                {
                    cases: {
                        '@operators': 'operator',
                        '@default': '',
                    },
                },
            ],

            // Numbers
            [/\d*\.\d+([eE][-+]?\d+)?/, 'number.float'],
            [/0[xX][0-9a-fA-F]+/, 'number.hex'],
            [/\d+/, 'number'],

            // Delimiter: after number because of .\d floats
            [/[;,.]/, 'delimiter'],

            // Strings
            [/"([^"\\]|\\.)*$/, 'string.invalid'],
            [/"/, { token: 'string.quote', next: '@string' }],
        ],

        whitespace: [
            [/[ \t\r\n]+/, ''],
            [/#.*$/, 'comment'],
        ],

        // Template string state
        templateString: [
            [/\$\{/, { token: 'delimiter.bracket', next: '@templateExpression' }],
            [/[^\\`$]+/, 'string.template'],
            [/@escapes/, 'string.template.escape'],
            [/\\./, 'string.template.escape.invalid'],
            [/`/, { token: 'string.template', next: '@pop' }],
        ],

        // Template expression inside ${}
        templateExpression: [
            [/\}/, { token: 'delimiter.bracket', next: '@pop' }],
            { include: '@root' },
        ],

        // Regular string state
        string: [
            [/[^\\"]+/, 'string'],
            [/@escapes/, 'string.escape'],
            [/\\./, 'string.escape.invalid'],
            [/"/, { token: 'string.quote', next: '@pop' }],
        ],
    },
};
