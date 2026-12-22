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
    ])('should retain the prefix for %s', (stream, prefix) => {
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

    it.each([
        'prefix "p:"',
        'streamId Season\n    prefix ""',
        'streamId Season\n    prefix p',
        'streamId Season\n    prefix "p:" "q:"',
        'streamId Season\n    prefix "p:"\n    prefix "q:"',
        'streamId Season\n    prefix "p:"\n      invalid child',
        'streamId Season\n    prefix "e\u0301"',
        'streamId Season\n    prefix "\\t"',
        'streamId Season\n    prefix "\\n"',
        'streamId Season\n    prefix "\u0085"',
    ])('should refuse an invalid prefix %s', stream => {
        expect(parse(source + stream).diagnostics.map(diagnostic => [diagnostic.code, diagnostic.severity]))
            .toEqual([[DiagnosticCodes.InvalidStreamIdPrefix, 'error']]);
    });
});
