// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import * as items from '../completion-items';
import { contextVariableEntries } from '../completion-items';
import type { CompletionEntry } from '../completion-items';
import { scanDocument } from '../symbols';

// What a snippet reads as a variable: a $ that is neither escaped nor the start of a ${placeholder}.
const unescapedVariable = /(?<!\\)\$(?=[A-Za-z_])/;

const everyItem = (): CompletionEntry[] => Object.values(items)
    .filter(Array.isArray)
    .flatMap(value => (value as unknown[]).filter((entry): entry is CompletionEntry => typeof (entry as CompletionEntry)?.insertText === 'string'));

describe('when inserting completion items as snippets', () => {
    const all = [...everyItem(), ...contextVariableEntries(scanDocument(['module M']), ['module M'], 0)];

    it('should check the items that carry context variables', () => {
        all.filter(entry => entry.label.startsWith('$')).length.should.be.greaterThan(10);
    });

    it('should keep every literal variable root escaped', () => {
        all.filter(entry => unescapedVariable.test(entry.insertText)).map(entry => entry.label).should.deep.equal([]);
    });
});

describe('when authoring ability branches', () => {
    const labelsIn = (branch: string) => {
        const lines = ['reaction R', '  when E', '    invokes Carrier.Book', `      on ${branch}`, '        '];
        return contextVariableEntries(scanDocument(lines), lines, 4).map(entry => entry.label);
    };

    it('should offer the answer only in the branch that has it', () => {
        labelsIn('returned').should.contain('$result.');
        labelsIn('returned').should.not.contain('$failure.reason');
        labelsIn('failed').should.contain('$failure.reason');
        labelsIn('failed').should.not.contain('$result.');
        labelsIn('NoCapacity').should.not.contain('$result.');
    });

    it('should keep the answer out of a document with no ability call', () => {
        contextVariableEntries(scanDocument(['module M']), ['module M', '  '], 1).map(entry => entry.label).should.not.contain('$result.');
    });

    it('should insert the escaped answer as a snippet', () => {
        const lines = ['reaction R', '  when E', '    invokes Carrier.Book', '      on returned', '        '];
        const entry = contextVariableEntries(scanDocument(lines), lines, 4).find(candidate => candidate.label === '$result.')!;
        unescapedVariable.test(entry.insertText).should.be.false;
    });
});
