// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { parse } from '../../ScreenplayCompiler';

const header = [
    'eventsource Account', '  identifier String', '  stream Ledger', '  stream Archive',
    'module M', '  feature F', '    slice Automation S', '      event Started',
];
const routedCommand = ['      command Record', '        id String identifier', '        stream Account.Ledger', '        produces Recorded', '          for id'];
const unroutedCommand = ['      command Record', '        produces Recorded'];
const reactionProducer = ['      reaction Record', '        when Started', '          produces Recorded'];
const captureProducer = ['    slice Translate Import', '      capture Feed', '        append Recorded'];
const publicEvent = '      public event Recorded';
const publicProducer = ['    slice Translate Send', '      direction outbound'];

function warnings(filter: string, event: string, producer: readonly string[]) {
    const source = [...header, event, '      reaction Observe', `        from ${filter}`, '        when Recorded', ...producer].join('\n');
    return parse(source).diagnostics.filter(({ code }) => code === DiagnosticCodes.ObserverFilterExcludesEveryProducer);
}

describe('when validating observer filters against producer routes', () => {
    const localEvent = '      event Recorded';
    it.each([
        ['a source-only filter matches', 'Account', localEvent, routedCommand],
        ['a stream filter matches', 'Account.Ledger', localEvent, routedCommand],
        ['the event has a foreign origin', 'Account', '      public event Recorded from "remote"', unroutedCommand],
        ['an unrelated command has a handler', 'Account', localEvent, [...unroutedCommand, '      command Other', '        handler', '          implementation']],
        ['the event has no known producer', 'Account', localEvent, []],
        ['a matching command route is present alongside an unrouted producer', 'Account', localEvent, [...routedCommand, ...reactionProducer]],
    ])('should not warn when %s', (_case, filter, event, producer) => {
        warnings(filter, event, producer).should.be.empty;
    });

    it.each([
        ['a different stream', 'Account.Archive', localEvent, routedCommand],
        ['an unrouted command', 'Account', localEvent, unroutedCommand],
        ['an invocation refusal branch', 'Account', localEvent, [
            '      command Check', '      reaction Record', '        runs as system', '        when Started',
            '          invokes Check', '            on refused by authorization', '              produces Recorded',
        ]],
        ['an ability outcome branch', 'Account', localEvent, [
            '      reaction Record', '        runs as system', '        when Started', '          invokes Store.Put',
            '            on returned', '              produces Recorded', 'system Store', '  ability Put',
        ]],
        ['a capture append', 'Account', localEvent, captureProducer],
        ['a capture child append', 'Account', localEvent, [...captureProducer.slice(0, 2), '        children items identified by id', '          append Recorded']],
        ['a capture nested append', 'Account', localEvent, [...captureProducer.slice(0, 2), '        nested detail', '          append Recorded']],
        ['a public event-target projection', 'Account', publicEvent, [...publicProducer, '      projection Publish => Recorded', '        from Started']],
        ['an implicit public event-target projection', 'Account', publicEvent, [...publicProducer, '      projection Recorded', '        from Started']],
        ['a public event-target reducer', 'Account', publicEvent, [...publicProducer, '      reducer Publish => Recorded', '        on Started']],
    ])('should warn when the only producer is %s', (_case, filter, event, producer) => {
        warnings(filter, event, producer).should.have.length(1);
    });

    it('should report the filter location when it excludes every producer of a reducer rule event', () => {
        const source = [...header, localEvent, ...unroutedCommand,
            '      readmodel Row', '        id String', '      reducer Build => Row', '        from Account', '        on Recorded'].join('\n');
        parse(source).diagnostics.filter(({ code }) => code === DiagnosticCodes.ObserverFilterExcludesEveryProducer)
            .map(({ severity, location }) => [severity, location.line, location.column]).should.deep.equal([['warning', 15, 9]]);
    });

    it('should warn only at the filter that excludes every producer when several filtered reactions share an event', () => {
        const source = [...header, localEvent, ...routedCommand,
            '      reaction Follow', '        from Account.Ledger', '        when Recorded',
            '      reaction Skip', '        from Account.Archive', '        when Recorded'].join('\n');
        parse(source).diagnostics.filter(({ code }) => code === DiagnosticCodes.ObserverFilterExcludesEveryProducer)
            .map(({ location }) => location.line).should.deep.equal([header.length + 1 + routedCommand.length + 4 + 1]);
    });

    it('should count a producer declared in a slice after the observer', () => {
        const source = [...header, localEvent, '      reaction Observe', '        from Account.Archive', '        when Recorded',
            '    slice StateChange Later', '      command Archive', '        id String identifier', '        stream Account.Archive', '        produces Recorded'].join('\n');
        parse(source).diagnostics.filter(({ code }) => code === DiagnosticCodes.ObserverFilterExcludesEveryProducer).should.be.empty;
    });
});
