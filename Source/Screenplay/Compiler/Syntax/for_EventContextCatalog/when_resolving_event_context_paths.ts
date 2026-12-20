// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { resolveEventContextPath } from '../EventContextCatalog';

describe('when resolving event context paths', () => {
    it.each(['occurred.Week', 'occurred.Week()', 'Occurred.Week'])('should know the function path %s', path => {
        const resolution = resolveEventContextPath(path);
        expect(resolution.status).toBe('known');
        expect(resolution.member?.name).toBe('Week');
    });

    it('should refuse a function written with another casing', () => {
        expect(resolveEventContextPath('occurred.week').status).toBe('unknownSubPath');
    });

    it('should refuse a path below a collection', () => {
        const resolution = resolveEventContextPath('tags.name');
        expect(resolution.status).toBe('belowCollection');
        expect(resolution.member?.name).toBe('tags');
        expect(resolution.segment).toBe('name');
        expect(resolution.expected).toEqual([]);
    });

    it.each([['', 'missing'], ['occurred.', 'missing'], ['nothing', 'unknownMember']])('should report %j as %s', (path, status) => {
        expect(resolveEventContextPath(path).status).toBe(status);
    });
});
