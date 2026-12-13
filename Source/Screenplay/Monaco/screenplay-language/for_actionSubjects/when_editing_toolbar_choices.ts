// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { planCompletions } from '../completion-planner';
import { hoverContent } from '../hover-content';
import { validateLines } from '../validation';

const source = `concept BookId : Uuid
module Library
  feature Catalog
    slice StateChange BorrowBook
      command Borrow
        bookId BookId identifier
        trackingId Uuid generated
      screen Borrowing
        title "Borrow"
    slice StateView Books
      readmodel Book
        id BookId key
        title String
      query Available => Book[]
      query OneBook => Book
      screen Catalog
        toolbar actions`;

const lines = (host: string, choice: string) => [...source.split('\n'), `          ${host}`, `            ${choice}`];
const hosts = ['button borrow title "Borrow" slice BorrowBook opens drawer', 'item borrow action Borrow for screen'];

function labels(host: string, choice: string) {
    const document = lines(host, choice);
    const plan = planCompletions(document, document.length - 1, document.at(-1)!);
    return plan.kind === 'entries' ? plan.entries.map(entry => entry.label) : [];
}

describe('when editing toolbar choices', () => {
    it.each(hosts)('should complete the picker on %s', host => {
        expect(labels(host, '')).toContain('choose');
        expect(labels(host, 'choose ')).toEqual(['bookId']);
        expect(labels(host, 'choose bookId from query ')).toEqual(['Available']);
        expect(labels(host, 'choose bookId from query Available show ')).toEqual(['id', 'title']);
    });

    it.each([
        ['choose bookId fr', 'from query'],
        ['choose bookId from qu', 'query'],
        ['choose bookId from query Available sh', 'show'],
    ])('should complete the next clause in %s', (choice, label) => {
        expect(labels(hosts[1], choice)).toEqual([label]);
    });

    it.each(['button borrow title "Borrow" runs Borrow', 'item borrow navigate to Catalog'])('should not offer a picker on %s', host => {
        expect(labels(host, '')).not.toContain('choose');
    });

    it('should explain which value the choice supplies', () => {
        const document = lines(hosts[0], 'choose bookId from query Available show title');
        expect(hoverContent(document, document.length - 1, 'show', 48, 52)).toContain('selected row key');
    });

    it.each([
        ['choose trackingId from query Available show title', 'PLAY1228'],
        ['choose bookId from query Available show title\n            parameter bookId from item.id', 'PLAY1229'],
        ['choose bookId from query Available', 'PLAY0103'],
    ])('should mark the compiler error in %s', (choice, code) => {
        const document = lines(hosts[1], choice).join('\n').split('\n');
        expect(validateLines(document).some(marker => marker.code === code)).toBe(true);
    });
});
