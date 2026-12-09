// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';
import { planCompletions } from '../completion-planner';

it.each([
    { directives: ['      screen Projects', '        data Project[] via query ListProjects', '          '], offered: true },
    { directives: ['      screen Projects', '        table Project', '          '], offered: false },
    { directives: ['      query ListProjects => Project[]', '        '], offered: false },
])('should only offer the fixed assignment under screen data ($directives)', ({ directives, offered }) => {
    const lines = ['module Projects', '  feature Lists', '    slice StateView Catalog', ...directives];
    const plan = planCompletions(lines, lines.length - 1, lines.at(-1)!);
    const labels = plan.kind === 'entries' ? plan.entries : [];
    labels.some(entry => entry.label === 'filter' && entry.insertText.includes(' = ')).should.equal(offered);
});
