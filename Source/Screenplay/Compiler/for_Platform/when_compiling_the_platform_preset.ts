// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { expect } from 'chai';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { compileApplication } from '../Files/PlayApplicationAssembly';
import { parse } from '../ScreenplayCompiler';
import { toSyntaxJson } from '../Syntax/SyntaxJson';

const standard = 'platform standard';
const model = `policy Staff
  require role "Staff"
module Sales
  authorize Staff
  feature Invoices
    slice StateChange Issuing
      event InvoiceIssued
        invoiceId String
      command Issue
        invoiceId String
        produces InvoiceIssued
          invoiceId = invoiceId
agents
  tokens personal
  command Sales.Invoices.Issuing.Issue
    scope write
    description "Issue an invoice"`;

describe('when compiling the platform preset', () => {
    it('should record the preset without changing the authored allowlist', () => {
        const result = parse(`${standard}\n${model}`);
        expect(result.success).to.be.true;
        expect(result.value.platform).to.deep.include({ kind: 'PlatformSyntax', preset: 'Standard' });
        expect(result.value.platform?.location.line).to.equal(1);
        expect(result.value.agents?.operations.map(operation => operation.reference)).to.deep.equal(['Sales.Invoices.Issuing.Issue']);
    });

    it('should omit an absent platform from syntax transport', () => {
        expect(toSyntaxJson(parse(model).value)).not.to.have.property('platform');
    });

    it.each([
        [model, null],
        ['concept Other : String', DiagnosticCodes.PlatformRequiresPersonalAgentTokens],
        [`${standard}\n${model}`, DiagnosticCodes.InvalidPlatformDeclaration],
    ])('should validate the preset after composing root imports (expected error %s: %s)', (imported, code) => {
        const source = `${standard}\nimport "other.play"`;
        expect(parse(source).success).to.be.true;
        const result = compileApplication(new Map([['application.play', source], ['other.play', imported]]), ['application.play']);
        expect(result.diagnostics.filter(issue => issue.severity === 'error').map(issue => issue.code)).to.deep.equal(code === null ? [] : [code]);
    });

    it.each([
        ['platform', DiagnosticCodes.InvalidPlatformDeclaration],
        [standard, DiagnosticCodes.PlatformRequiresPersonalAgentTokens],
        ['platform standard-oauth', DiagnosticCodes.UnsupportedPlatformPreset],
    ])('should reject %s with %s', (source, code) => {
        const diagnostics = parse(source).diagnostics;
        expect(diagnostics).to.have.lengthOf(1);
        expect(diagnostics[0]).to.deep.include({ code, severity: 'error', location: { line: 1, column: 1 } });
    });
});
