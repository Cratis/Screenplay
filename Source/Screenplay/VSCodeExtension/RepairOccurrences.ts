// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as vscode from 'vscode';
import type { RepairOccurrenceReport } from './RepairOccurrenceReport';

function occurrenceRange(site: RepairOccurrenceReport['occurrences'][number]): vscode.Range {
    const line = site.line - 1, column = site.column - 1;
    return new vscode.Range(line, column, line, column + site.length);
}

export function referenceLocations(root: string, report: RepairOccurrenceReport, includeDeclaration: boolean): vscode.Location[] {
    return report.occurrences.filter(site => includeDeclaration || site.role === 'Reference')
        .map(site => new vscode.Location(vscode.Uri.joinPath(vscode.Uri.file(root), site.path), occurrenceRange(site)));
}

export function prepareOccurrenceRename(report: RepairOccurrenceReport, file: string, position: vscode.Position): { range: vscode.Range; placeholder: string } {
    if (report.candidates.length) throw new Error(`Ambiguous Screenplay rename target: ${report.candidates.map(candidate => `${candidate.name} (${candidate.kind})`).join(', ')}.`);
    const noTarget = 'Not a Screenplay declaration or reference C# can rename';
    if (!report.target) throw new Error(noTarget);
    if (!report.rename.available) throw new Error(report.rename.reason ?? noTarget);
    const site = report.occurrences.find(site => site.path === file && site.line === position.line + 1 &&
        site.column - 1 <= position.character && position.character < site.column - 1 + site.length);
    if (!site) throw new Error(noTarget);
    return { range: occurrenceRange(site), placeholder: report.target.name };
}
