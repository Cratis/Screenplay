// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { parse } from '../ScreenplayCompiler';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import { SyntaxNode } from '../Syntax/SyntaxNode';
import { DeclarativeValidateSyntax } from '../Syntax/Commands';
import { toSyntaxJson } from '../Syntax/SyntaxJson';

const prefix = 'module M\n  feature F\n    slice StateChange S\n      command Submit\n        value String\n';
const source = 'time zone configurable default "Europe/Oslo"\n' + prefix + '        calendar from $context.zone\n        produces when date of occurred >= date of now - 7 days\n          Recorded\n      specification Case\n        given time zone "Europe/Oslo"\n';

describe('when parsing clock operands', () => {
    it('should preserve every clock preview kind without authoring diagnostics', () => {
        const preview = readFileSync(new URL('../../../../Documentation/screenplay/fixtures/clock-preview.play', import.meta.url), 'utf8');
        const result = parse(preview);
        expect(result.diagnostics).toEqual([]);
        class Walker extends ScreenplaySyntaxWalker {
            kinds = new Set<string>();
            override visitNode(node: SyntaxNode): void { this.kinds.add(node.kind); }
        }
        const walker = new Walker();
        walker.visitApplication(result.value);
        for (const kind of ['ApplicationContextSyntax', 'ContextMemberSyntax', 'TimeZoneSyntax', 'CommandCalendarSyntax', 'SpecificationTimeZoneSyntax', 'ClockOffsetExpressionSyntax', 'DateOfExpressionSyntax']) {
            expect(walker.kinds.has(kind)).toBe(true);
        }
    });

    it('should parse and walk every syntax-only node', () => {
        const result = parse(source);
        expect(result.diagnostics).toEqual([]);
        expect(result.value.timeZone).toMatchObject({ id: 'Europe/Oslo', configurable: true });
        const command = result.value.modules[0].features[0].slices[0].commands[0];
        expect(command.calendar).toMatchObject({ contextMember: 'zone' });
        expect(command.produces[0].when).toMatchObject({
            kind: 'ComparisonConditionSyntax',
            left: 'date of occurred',
            leftExpression: { kind: 'DateOfExpressionSyntax' },
            right: { kind: 'DateOfExpressionSyntax' }
        });
        class Walker extends ScreenplaySyntaxWalker {
            nodes: SyntaxNode[] = [];
            override visitNode(node: SyntaxNode): void { this.nodes.push(node); }
        }
        const walker = new Walker();
        walker.visitApplication(result.value);
        for (const kind of ['TimeZoneSyntax', 'CommandCalendarSyntax', 'SpecificationTimeZoneSyntax', 'ClockOffsetExpressionSyntax']) {
            expect(walker.nodes.filter(node => node.kind === kind)).toHaveLength(1);
        }
        expect(walker.nodes.filter(node => node.kind === 'DateOfExpressionSyntax')).toHaveLength(2);
    });

    it.each([
        ['time zone "A"\ntime zone "B"', 'PLAY0812'],
        ['time zone Europe/Oslo', 'PLAY0812'],
        [prefix + '        calendar "A"\n        calendar "B"', 'PLAY0813'],
        [prefix + '        calendar from $context.', 'PLAY0813'],
        [prefix + '      specification Case\n        given time zone "A"\n        given time zone "B"', 'PLAY0814'],
        [prefix + '      specification Case\n        given time zone A', 'PLAY0814'],
        [prefix + '        produces when dueDate < today - 7 weeks\n          Recorded', 'PLAY0158'],
    ])('should diagnose invalid clock syntax %s', (text, code) => {
        expect(parse(text).diagnostics.map(diagnostic => diagnostic.code)).toContain(code);
    });

    it.each([
        'now *+ minimumNotice minutes',
        'now + *minimumNotice minutes',
        'now + minimumNotice *minutes',
    ])('should reject unsupported tokens inside the required operand %s', operand => {
        const result = parse(`${prefix}        validate\n          require startsAt >= ${operand}\n`);

        expect(result.diagnostics.map(diagnostic => diagnostic.code)).toEqual(['PLAY0158']);
    });

    it('should accept a sign glued to its amount', () => {
        const result = parse(`${prefix}        validate\n          require startsAt >= now +5 days\n`);

        expect(result.diagnostics).toEqual([]);
    });

    it.each([
        'now +',
        'now + 99999999999999 days',
        'date of now +',
        'date of now + minimumNotice',
        'date of now + 99999999999999 days',
        'date of date of now + 1 days',
    ])('should refuse the incomplete or oversized offset %s without throwing', operand => {
        const result = parse(`${prefix}        validate\n          require startsAt >= ${operand}\n`);

        expect(result.diagnostics.length).toBeGreaterThan(0);
    });

    it.each([
        ['date of now', 'DateOfExpressionSyntax'],
        ['date of today - 1 days', 'DateOfExpressionSyntax'],
        ['now - 30 minutes', 'ClockOffsetExpressionSyntax'],
        ['now', 'PathExpressionSyntax'],
    ])('should parse the command property rule operand %s', (operand, kind) => {
        const result = parse(`${prefix}        dueDate Date\n        validate\n          dueDate >= ${operand}\n`);
        expect(result.diagnostics).toEqual([]);
        const validate = result.value.modules[0].features[0].slices[0].commands[0].validations[0] as DeclarativeValidateSyntax;
        expect(validate.rules[0].value).toMatchObject({ kind });
    });

    it('should refuse trailing tokens after a property rule clock operand', () => {
        expect(parse(`${prefix}        dueDate Date\n        validate\n          dueDate >= date of now later\n`).diagnostics.map(diagnostic => diagnostic.code)).toContain('PLAY0141');
    });

    it('should preserve contextual properties and legacy JSON', () => {
        const result = parse(prefix + '        calendar String\n        produces when dueDate >= today\n          Recorded\n');
        expect(result.diagnostics).toEqual([]);
        const command = result.value.modules[0].features[0].slices[0].commands[0];
        expect(command.calendar).toBeUndefined();
        expect(command.properties.map(property => property.name)).toContain('calendar');
        const json = JSON.stringify(toSyntaxJson(result.value));
        for (const member of ['leftExpression', 'givenTimeZone', 'contextMember', 'configurable']) expect(json).not.toContain(member);
    });
});
