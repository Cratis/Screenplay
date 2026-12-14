// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { completionEntriesFor } from '../completion-planner';
import { scanDocument } from '../symbols';
import { declarationHeaders } from '../declarations';

const source = ['group Finance', 'group corp:Billing', '  description "Billing staff"', 'outlet toolbar overrides', '  group more title "More"'];

describe('when authoring groups', () => {
    it('should find only top-level group declaration headers', () => expect(declarationHeaders(source).filter(header => header.keyword === 'group').map(header => header.name)).toEqual(['Finance', 'corp:Billing']));
    it('should index only top-level groups', () => expect(scanDocument(source).groups.map(group => group.name)).toEqual(['Finance', 'corp:Billing']));
    it('should offer description in the group body', () => expect(completionEntriesFor(['group']).map(entry => entry.label)).toEqual(['description']));
    it('should not offer description in an outlet group body', () => expect(completionEntriesFor(['group', 'outlet']).map(entry => entry.label)).not.toContain('description'));
});
