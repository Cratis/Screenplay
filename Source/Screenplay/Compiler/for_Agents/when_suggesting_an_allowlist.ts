// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { suggestAgents } from '../Authoring/AgentsSuggestion';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { compileApplication } from '../Files/PlayApplicationAssembly';
import { parseForAuthoring } from '../ScreenplayCompiler';

const model = `module Sales
  feature Invoices
    slice StateView Listing
      readmodel Invoice
        id String
      query All => Invoice[]
`;

const policy = `policy Staff
  require role "Staff"
`;

function insert(source: string, suggestion: NonNullable<ReturnType<typeof suggestAgents>>): string {
    const { start, length, text } = suggestion.edit;
    return source.slice(0, start) + text + source.slice(start + length);
}

function warnings(result: ReturnType<typeof parseForAuthoring>): string[] {
    return result.diagnostics.filter(diagnostic => diagnostic.severity === 'warning').map(diagnostic => diagnostic.code);
}

describe('when suggesting an agents allowlist', () => {
    it('should select only agent-compatible declarative and graph queries in ordinal order, qualifying a name shared with a performed query', () => {
        const source = `${policy}${model.replace('  feature Invoices', '  authorize Staff\n  feature Invoices')}      graph Directory
        node InvoiceNode
          id String key
      query ZGraph => Invoice[] graph Directory
        match invoice:InvoiceNode
        return
          id = invoice.id
      query fetchHTTP_Results => Invoice[]
      query Global => Invoice[]
        scoped to global
    slice StateView Performed
      query All => Invoice[]
        performer
          \`\`\`csharp
          return [];
          \`\`\`
    slice StateChange Drafting
      command Issue
        id String identifier
`;
        const suggestion = suggestAgents(source)!;
        const result = parseForAuthoring(insert(source, suggestion));
        expect(result.success).toBe(true);
        expect(warnings(result)).toEqual([]);
        expect(suggestion.title).not.toContain('any token holder');
        expect(result.diagnostics.map(diagnostic => diagnostic.code)).toEqual([DiagnosticCodes.UnexposedAgentOperations]);
        expect(result.value.agents?.tokens?.syntaxKind).toBe('Personal');
        expect(result.value.agents?.operations.map(({ reference, syntaxKind, scope }) => [reference, syntaxKind, scope])).toEqual([
            ['Sales.Invoices.Listing.All', 'Query', 'Read'],
            ['ZGraph', 'Query', 'Read'],
            ['fetchHTTP_Results', 'Query', 'Read'],
        ]);
        expect(result.value.agents?.operations.at(-1)?.description).toBe('Read fetch http results.');
    });

    it('should cap the suggestion at the first twenty queries after ordinal sorting, without suppressing PLAY0980', () => {
        const queryNames = Array.from({ length: 20 }, (_, index) => `Query${String(index).padStart(2, '0')}`);
        const source = model + [...queryNames, 'ZZ'].reverse().map(name => `      query ${name} => Invoice[]\n`).join('');
        const suggestion = suggestAgents(source)!;
        const result = parseForAuthoring(insert(source, suggestion));
        expect(result.success).toBe(true);
        expect(suggestion.title).toContain('any token holder');
        expect(warnings(result)).toEqual(Array.from({ length: 20 }, () => DiagnosticCodes.UngatedAgentOperation));
        expect(result.value.agents?.operations.map(operation => operation.reference)).toEqual(['All', ...queryNames.slice(0, 19)]);
    });

    it('should use queries from imported slices and insert in the unplaced buffer', () => {
        const source = 'module Sales\n  feature Invoices\n    import "listing.play"\n';
        const listing = model.split('\n').slice(2).map(line => line.slice(4)).join('\n');
        const documents = new Map([['application.play', source], ['listing.play', listing]]);
        const suggestion = suggestAgents(source, { path: 'application.play', documents })!;
        const edited = new Map(documents).set('application.play', insert(source, suggestion));
        const result = compileApplication(edited);
        expect(result.value.agents?.operations.map(operation => operation.reference)).toEqual(['All']);
        expect(result.diagnostics.map(diagnostic => diagnostic.code)).toEqual([DiagnosticCodes.UngatedAgentOperation]);
        expect(suggestAgents(listing, { path: 'listing.play', documents })).toBeUndefined();
    });

    it.each([
        ['an existing empty allowlist', new Map([['exposure.play', 'agents\n  tokens personal\n']])],
        ['missing imports', new Map([['other.play', 'import "missing.play"\n']])],
    ])('should not suggest a block for %s in another file', (_, documents) => {
        expect(suggestAgents(model, { path: 'application.play', documents })).toBeUndefined();
    });

    it('should not suggest an empty block when no eligible queries exist', () => {
        expect(suggestAgents(model.replace('      query All => Invoice[]\n', ''))).toBeUndefined();
    });
});
