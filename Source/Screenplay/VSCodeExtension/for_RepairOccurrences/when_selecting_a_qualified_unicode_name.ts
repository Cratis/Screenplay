// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it, expect } from 'vitest';
import * as vscode from 'vscode';
import { prepareOccurrenceRename, referenceLocations } from '../RepairOccurrences';
import type { RepairOccurrenceReport } from '../RepairOccurrenceReport';

const report: RepairOccurrenceReport = {
    target: { name: 'Órders', kind: 'ModuleSyntax', handle: { documentId: 'app', revision: 'current', path: '/modules/0' } },
    rename: { available: true, reason: null },
    candidates: [],
    occurrences: [
        { role: 'Declaration', path: 'application.play', line: 2, column: 8, length: 6 },
        { role: 'Reference', path: 'screens/orders.play', line: 3, column: 15, length: 6 },
    ],
};

it.each([true, false])('should list exact identifier spans when includeDeclaration is %s', includeDeclaration => {
    const reference = new vscode.Location(vscode.Uri.file('/model/screens/orders.play'), new vscode.Range(2, 14, 2, 20));
    const declaration = new vscode.Location(vscode.Uri.file('/model/application.play'), new vscode.Range(1, 7, 1, 13));
    expect(referenceLocations('/model', report, includeDeclaration)).toEqual(includeDeclaration ? [declaration, reference] : [reference]);
});

it.each(report.occurrences)('should offer rename of $role without including adjacent qualifiers', site => {
    expect(prepareOccurrenceRename(report, site.path, new vscode.Position(site.line - 1, site.column))).toEqual({
        placeholder: 'Órders', range: new vscode.Range(site.line - 1, site.column - 1, site.line - 1, site.column + 5),
    });
});

it('should leave an ambiguous target unselected and identify the choices', () => {
    const candidates = [{ name: 'Órders', kind: 'ModuleSyntax' }, { name: 'Órders', kind: 'ConceptSyntax' }];
    expect(() => prepareOccurrenceRename({ ...report, target: null, candidates }, 'screens/orders.play', new vscode.Position(2, 14)))
        .toThrow(/ModuleSyntax.*ConceptSyntax/);
});

it('should explain a server refusal rather than offering the rename input', () => {
    const reason = 'The name is used by an opaque attachment.';
    expect(() => prepareOccurrenceRename({ ...report, rename: { available: false, reason } }, 'screens/orders.play', new vscode.Position(2, 14)))
        .toThrow(reason);
});
