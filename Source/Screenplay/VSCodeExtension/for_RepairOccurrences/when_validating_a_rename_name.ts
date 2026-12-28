// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it, expect } from 'vitest';
import { renameNameError } from '../RepairAdvertisedChoices';

it.each(['Load-Test', 'Sandbox', 'A1-b2'])('should accept the rehearsal name %s', name => {
    expect(renameNameError('Dry-Run', name, 'RehearsalSyntax')).toBeUndefined();
});

it.each(['Main', 'production', '1x', '-x', 'Has_Underscore', 'A'.repeat(33), 'Dry-Run'])('should refuse the rehearsal name %s', name => {
    expect(renameNameError('Dry-Run', name, 'RehearsalSyntax')).toBeDefined();
});

it.each([['Or-ders', 'ModuleSyntax'], ['Or-ders', undefined]])('should keep hyphens out of other declarations (%s, %s)', (name, kind) => {
    expect(renameNameError('Orders', name, kind)).toBeDefined();
});

it('should accept a Unicode identifier for other declarations', () => {
    expect(renameNameError('Orders', 'Órders', 'ModuleSyntax')).toBeUndefined();
});
