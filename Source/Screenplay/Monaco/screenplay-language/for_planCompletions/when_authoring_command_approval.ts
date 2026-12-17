// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { planCompletions } from '../completion-planner';

function completionLabels(lines: string[]): string[] {
    const plan = planCompletions(lines, lines.length - 1, lines.at(-1)!);
    return plan.kind === 'entries' ? plan.entries.map(entry => entry.label) : [];
}

describe('when authoring command approval', () => {
    it('suggests approval on the command, not on its agent exposure', () => {
        const command = ['module Ledger', '  feature Settlements', '    slice StateChange Releases', '      command Release', '        '];
        const agent = ['agents', '  tokens personal', '  command Ledger.Settlements.Releases.Release', '    '];
        expect(completionLabels(command)).toContain('approve by');
        expect(completionLabels(agent)).not.toContain('approve by');
    });
});
