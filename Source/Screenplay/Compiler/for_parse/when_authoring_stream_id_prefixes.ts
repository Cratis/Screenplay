// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { parse } from '../ScreenplayCompiler';

const source = 'concept Season : String\neventsource Epd\n  stream Seasons\n    ';
const command = '\nmodule M\n  feature F\n    slice StateChange S\n      command RecordSeason\n        season Season\n        stream Epd.Seasons\n          streamId = season';

describe('when authoring stream id prefixes', () => {
    it.each([
        ['streamId Season\n    prefix "saltEpd:"', 'saltEpd:'],
        ['prefix "saltEpd:"\n    streamId Season', 'saltEpd:'],
        ['streamId Season\n    prefix " "', ' '],
        ['prefix "p\\"|%:/"\n    streamId\n      number String\n      year Season', 'p"|%:/'],
    ] as const)('should retain the prefix for %s', (stream, prefix) => {
        const result = parse(source + stream);
        expect(result.value.eventSources![0].streams[0].prefix).toBe(prefix);
    });

    it.each([
        'streamId Season\n    prefix "saltEpd:"',
        'prefix "saltEpd:"\n    streamId Season',
        'streamId Season\n    prefix " "',
    ])('should accept a typed key for %s', stream => {
        expect(parse(source + stream + command).diagnostics).toEqual([]);
    });

    it.each([['String', true], ['Uuid', false], ['Int', false]] as const)('should suggest a prefix only for a text key (%s)', (primitive, suggestsPrefix) => {
        const document = source.replace('Season : String', `Season : ${primitive}`) + 'streamId Season' + command.replace('streamId = season', 'streamId = "saltEpd:" + season');
        const diagnostic = parse(document).diagnostics.find(diagnostic => diagnostic.code === DiagnosticCodes.InvalidCommandStream);
        expect(diagnostic).toBeDefined();
        expect(diagnostic?.message.includes(`Declare 'prefix "<text>"'`)).toBe(suggestsPrefix);
    });

    it.each([['', false], ['\n    prefix "e"', true]] as const)('should check the stored form of a command literal (%s)', (prefix, refused) => {
        const document = source + 'streamId Season' + prefix + command.replace('= season', '= "\u0301x"');
        expect(parse(document).diagnostics.some(diagnostic => diagnostic.code === DiagnosticCodes.InvalidCommandStream)).toBe(refused);
    });

    it('should refuse an empty command literal although the prefix makes the stored id nonempty', () => {
        const document = source + 'streamId Season\n    prefix "p:"' + command.replace('= season', '= ""');
        expect(parse(document).diagnostics.map(diagnostic => [diagnostic.code, diagnostic.message]))
            .toEqual([[DiagnosticCodes.InvalidCommandStream, 'A stream id text literal cannot be empty.']]);
    });

    it('should report an undeclared key type and not the valid prefix beside it', () => {
        expect(parse(source + 'streamId Missing\n    prefix "p:"').diagnostics.map(diagnostic => diagnostic.code)).toEqual([DiagnosticCodes.UnknownType]);
    });

    it('should report an invalid prefix once and not on the command literals that use it', () => {
        const document = source + 'streamId Season\n    prefix "e\u0301"' + command.replace('= season', '= "x"');
        expect(parse(document).diagnostics.map(diagnostic => diagnostic.code)).toEqual([DiagnosticCodes.InvalidStreamIdPrefix]);
    });

    it.each([['', false], ['\n    prefix "e"', true]] as const)('should check the stored form of a specification literal (%s)', (prefix, refused) => {
        const specification = '\n        id String identifier\n        produces event Recorded\n          for id\n      specification History\n        when append Recorded\n          for "id"\n          stream Epd.Seasons\n            streamId = "\u0301x"\n        then Recorded';
        const document = source + 'streamId Season' + prefix + command + specification;
        expect(parse(document).diagnostics.some(diagnostic => diagnostic.code === DiagnosticCodes.InvalidSpecificationStreamRoute)).toBe(refused);
    });

    it.each([['', false], ['\n    prefix "x:"', true]] as const)('should check each literal composite part after escaping (%s)', (prefix, refused) => {
        const parts = 'streamId\n      first String\n      second String';
        const mapped = command.replace('streamId = season', 'streamId\n            second = "|\u0301"\n            first = "a"');
        expect(parse(source + parts + prefix + mapped).diagnostics.some(diagnostic => diagnostic.code === DiagnosticCodes.InvalidCommandStream)).toBe(refused);
    });

    it.each([
        ['prefix "p:"', 'A stream id prefix requires a streamId and nonempty Unicode NFC text without control characters.', 4, 5],
        ['streamId Season\n    prefix "p:"\n    prefix "q:"', 'Declare at most one \'prefix "<text>"\'.', 6, 5],
        ['streamId Season\n    prefix "p:"\n      invalid child', 'This directive cannot have children.', 6, 7],
        ['streamId Season\n    prefix "e\u0301"', 'A stream id prefix requires a streamId and nonempty Unicode NFC text without control characters.', 5, 5],
    ] as const)('should report the exact diagnostic for %s', (stream, message, line, column) => {
        expect(parse(source + stream).diagnostics.map(diagnostic => [
            diagnostic.code, diagnostic.severity, diagnostic.message, diagnostic.location.line, diagnostic.location.column,
        ])).toEqual([['PLAY1269', 'error', message, line, column]]);
    });

    it.each([
        'streamId Season\n    prefix ""',
        'streamId Season\n    prefix p',
        'streamId Season\n    prefix "p:" "q:"',
        'streamId Season\n    prefix "\\t"',
        'streamId Season\n    prefix "\\n"',
        'streamId Season\n    prefix "\u0085"',
    ])('should refuse an invalid prefix %s', stream => {
        expect(parse(source + stream).diagnostics.map(diagnostic => [diagnostic.code, diagnostic.severity]))
            .toEqual([[DiagnosticCodes.InvalidStreamIdPrefix, 'error']]);
    });
});
