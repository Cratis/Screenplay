// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import eslint from '@eslint/js';
import tseslint from 'typescript-eslint';
import tsParser from '@typescript-eslint/parser';
import header from '@tony.ganchev/eslint-plugin-header';
import globals from 'globals';

header.rules.header.meta.schema = false;

export default [
    {
        ignores: [
            '**/dist/**',
            '**/out/**',
            '**/node_modules/**',
            '**/*.d.ts',
            '**/vite.config.ts',
        ],
    },
    eslint.configs.recommended,
    ...tseslint.configs.recommended,
    {
        // React-specific lint rules are not enabled.
        files: ['**/*.ts', '**/*.tsx'],
        languageOptions: {
            parser: tsParser,
            parserOptions: {
                ecmaVersion: 'latest',
                sourceType: 'module',
                ecmaFeatures: {
                    jsx: true,
                },
            },
            globals: {
                ...globals.browser,
            },
        },
        plugins: {
            header: header,
        },
        rules: {
            semi: [2, 'always'],
            '@typescript-eslint/no-unused-vars': [
                'error',
                {
                    argsIgnorePattern: '^_',
                    varsIgnorePattern: '^_',
                },
            ],
            'header/header': [
                2,
                'line',
                [
                    ' Copyright (c) Cratis. All rights reserved.',
                    ' Licensed under the MIT license. See LICENSE file in the project root for full license information.',
                ],
                2,
            ],
        },
    },
    {
        files: ['**/index.ts'],
        rules: {
            'header/header': 'off',
        },
    },
    {
        files: ['**/*.mjs'],
        languageOptions: {
            globals: {
                ...globals.node,
            },
        },
    },
    {
        // Specs assert through Chai's `.should` fluent interface, whose property assertions —
        // `.should.be.true`, `.should.be.empty` — are expressions rather than calls by design.
        files: ['**/for_*/**/*.ts', '**/when_*/**/*.ts', '**/given_*/**/*.ts'],
        rules: {
            '@typescript-eslint/no-unused-expressions': 'off',
        },
    },
];
