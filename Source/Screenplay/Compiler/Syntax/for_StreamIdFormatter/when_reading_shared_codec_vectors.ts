// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { encodeComposite, streamIdFailureMessage, StreamIdFormatFailure, StreamIdScalarKind, tryDecodeComposite, tryFormatInteger, tryFormatText, tryFormatUuidText, tryPrefixStreamId, tryStripStreamIdPrefix } from '../StreamIdFormatter';

interface Input { input?: string; utf16?: string[] }
interface Scalar extends Input { kind: StreamIdScalarKind; doubleBound?: boolean; canonical?: string; failure?: StreamIdFormatFailure }
interface Composite { parts: string[]; kinds: StreamIdScalarKind[]; encoded: string }
interface Decode extends Input { kinds: StreamIdScalarKind[]; failure: StreamIdFormatFailure }
interface Prefixed { prefix: string; kinds: StreamIdScalarKind[]; keys?: string[]; stored: string; decoded?: string[]; formatFailure?: StreamIdFormatFailure; decodeFailure?: StreamIdFormatFailure }
const vectors: { scalars: Scalar[]; composites: Composite[]; decode: Decode[]; prefixed: Prefixed[]; messages: Record<StreamIdFormatFailure, string> } = JSON.parse(readFileSync(new URL('../../Conformance/stream-id-codec.json', import.meta.url), 'utf8'));
const input = (value: Input) => value.input ?? String.fromCharCode(...value.utf16!.map(unit => parseInt(unit, 16)));

describe('when reading shared stream id codec vectors', () => {
    it.each(vectors.scalars)('should format or refuse scalar $kind $input', vector => {
        const value = input(vector);
        const result = vector.kind === 'String' ? tryFormatText(value) : vector.kind === 'Uuid' ? tryFormatUuidText(value)
            : tryFormatInteger(value.includes('.') ? Number(value) : BigInt(value), vector.doubleBound);
        expect(result).toEqual({ value: vector.canonical ?? null, failure: vector.failure ?? null });
        if (vector.kind === 'Int' && vector.doubleBound) expect(tryFormatInteger(Number(value))).toEqual(result);
    });
    it.each(vectors.composites)('should encode and round trip $encoded in declaration order', vector => {
        expect(encodeComposite(vector.parts)).toBe(vector.encoded);
        const decoded = tryDecodeComposite(vector.encoded, vector.kinds);
        expect(decoded).toEqual({ parts: vector.parts, failure: null });
        expect(encodeComposite(decoded.parts!)).toBe(vector.encoded);
    });
    it.each(vectors.decode)('should refuse noncanonical composite $input', vector => expect(tryDecodeComposite(input(vector), vector.kinds)).toEqual({ parts: null, failure: vector.failure }));
    it.each(vectors.prefixed)('should format and decode prefixed id $stored', vector => {
        const format = (value: string, kind: StreamIdScalarKind) => kind === 'String' ? tryFormatText(value) : kind === 'Uuid' ? tryFormatUuidText(value) : tryFormatInteger(BigInt(value));
        if (vector.keys !== undefined) {
            const keys = vector.keys.map((value, index) => format(value, vector.kinds[index]).value!);
            const encoded = keys.length === 1 ? keys[0] : encodeComposite(keys);
            expect(tryPrefixStreamId(vector.prefix, encoded)).toEqual({ value: vector.formatFailure === undefined ? vector.stored : null, failure: vector.formatFailure ?? null });
        }
        const stripped = tryStripStreamIdPrefix(vector.prefix, vector.stored);
        const decoded = stripped.failure !== null ? { parts: null, failure: stripped.failure }
            : vector.kinds.length > 1 ? tryDecodeComposite(stripped.value, vector.kinds)
                : (() => {
                    const scalar = format(stripped.value, vector.kinds[0]);
                    if (scalar.failure !== null) return { parts: null, failure: scalar.failure };
                    return scalar.value === stripped.value ? { parts: [scalar.value], failure: null } : { parts: null, failure: StreamIdFormatFailure.Noncanonical };
                })();
        expect(decoded).toEqual({ parts: vector.decoded ?? null, failure: vector.decodeFailure ?? null });
    });
    it('should store the canonical key unchanged when the stream declares no prefix', () => {
        expect(tryPrefixStreamId(undefined, '2026/27')).toEqual({ value: '2026/27', failure: null });
    });
    it('should share value-free messages and keep exact-mode decoding unbounded', () => {
        for (const failure of Object.values(StreamIdFormatFailure)) expect(streamIdFailureMessage(failure)).toBe(vectors.messages[failure]);
        expect(tryDecodeComposite('9007199254740993|b', ['Int', 'String'], false)).toEqual({ parts: ['9007199254740993', 'b'], failure: null });
        for (const value of [NaN, Infinity, -Infinity]) expect(tryFormatInteger(value).failure).toBe(StreamIdFormatFailure.NotIntegral);
    });
});
