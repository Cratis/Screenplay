// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { parseCaptureSource } from '../../ScreenplayCompiler';
import { toSyntaxJson } from '../../Syntax/SyntaxJson';

// An append names the event type by its id, as the kernel looks it up: a kebab-case id such as `vessel-registered` is
// as good as an identifier, in the root, in children and in nested objects (and in exact numeric mode).
describe('when appending event type ids', () => {
    const body = [
        'capture VesselRegister',
        '  source api',
        '    api VesselRegister',
        '    route /vessels',
        '    poll 1m',
        '  key id',
        '  append vessel-registered',
        '    when added',
        '      name = $.name',
        '  append ImoNumberCorrected',
        '    when imo',
        '      imoNumber = $.imo',
        '  children voyages identified by id',
        '    append voyage-added',
        '      when added',
        '        id = $.id',
        '  nested owner',
        '    append owner-changed',
        '      when name',
        '        name = $.name',
        '',
    ].join('\n');

    for (const [mode, source] of [['legacy', body], ['exact', `numbers exact\n${body}`]] as const) {
        const result = parseCaptureSource(source);
        const capture = toSyntaxJson(result.value![0]) as Record<string, unknown>;
        const events = (list: unknown) => (list as { event: string }[]).map(append => append.event);

        describe(`in ${mode} mode`, () => {
            it('should succeed', () => result.success.should.equal(true));
            it('should keep a kebab-case id and an identifier', () => events(capture.appends).should.deep.equal(['vessel-registered', 'ImoNumberCorrected']));
            it('should keep a kebab-case id in children', () => events((capture.children as { appends: unknown }[])[0].appends).should.deep.equal(['voyage-added']));
            it('should keep a kebab-case id in a nested object', () => events((capture.nested as { appends: unknown }[])[0].appends).should.deep.equal(['owner-changed']));
        });
    }
});

// Legacy documents keep their quiet capture grammar; exact documents report it.
describe('when appending a malformed event type id', () => {
    for (const id of ['vessel-', '-vessel', 'vessel--registered', 'vessel.registered']) {
        it(`should refuse '${id}'`, () => {
            const result = parseCaptureSource(`numbers exact\ncapture Malformed\n  key id\n  append ${id}\n    when added\n      name = $.name\n`);
            result.success.should.equal(false);
            result.diagnostics.map(diagnostic => diagnostic.code).should.deep.equal(['PLAY0084']);
        });
    }
});

describe('when consuming events with a kebab-case id', () => {
    it('should accept the id on a from line', () => {
        const result = parseCaptureSource('capture Orders\n  source events\n    from order-placed\n  key orderId\n  append order-seen\n    when added\n      orderId = $.orderId\n');
        result.diagnostics.filter(diagnostic => diagnostic.code === 'PLAY0084' || diagnostic.message.includes('Invalid event')).should.deep.equal([]);
    });
});
