// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/// <reference types="node" />

import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { completionEntriesFor, planCompletions } from '../completion-planner';
import { hoverContent } from '../hover-content';
import { createTokensProvider } from '../tokens';

const source = ['command C', '  handler', '    may produce', '      Added for Id', '        stream Orders.Stream'];

describe('when authoring possible events', () => {
    it('should offer may produce at handler', () => {
        expect(completionEntriesFor(['handler', 'command']).map(entry => entry.label)).toContain('may produce');
    });
    it('should offer events inside the block', () => {
        expect(planCompletions(['command C', '  handler', '    may produce', '      '], 3, '      ')).toEqual({ kind: 'events' });
    });
    it('should offer for and for one of after an event name', () => {
        const plan = planCompletions(['command C', '  handler', '    may produce', '      Added '], 3, '      Added ');
        expect(plan.kind).toBe('entries');
        expect(plan.kind === 'entries' ? plan.entries.map(entry => entry.label) : []).toEqual(['for', 'for one of']);
    });
    it('should offer stream and tag under an entry and never when', () => {
        expect(completionEntriesFor(['Added', 'may', 'handler', 'command']).map(entry => entry.label)).toEqual(['stream', 'tag']);
    });
    it('should hover may produce only beneath a handler', () => {
        expect(hoverContent(source, 2, 'may', 5, 8)).toContain('ESM v35');
        expect(hoverContent(source, 2, 'produce', 9, 16)).toContain('ESM v35');
        expect(hoverContent(['command C', '  may String'], 1, 'may', 3, 6)).toBeNull();
    });
    it('should keep may produce contextual in both editors', () => {
        const tokens = createTokensProvider([]);
        expect(tokens.keywords).not.toContain('may');
        expect(tokens.keywords).not.toContain('produce');
        const rules = tokens.tokenizer.handlerBody as unknown[][];
        expect(rules.some(rule => rule[0] instanceof RegExp && rule[0].test('    may produce'))).toBe(true);
        const grammar = JSON.parse(readFileSync(new URL('../../../VSCodeExtension/syntaxes/screenplay.tmLanguage.json', import.meta.url), 'utf8'));
        const patterns = grammar.repository['handler-block'].patterns as { include?: string; match?: string }[];
        expect(patterns[0].include).toBe('#handler-implementation');
        expect(patterns.some(pattern => pattern.match?.includes('may\\s+produce'))).toBe(true);
    });
});
