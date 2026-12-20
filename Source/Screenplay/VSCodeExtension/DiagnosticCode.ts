// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as vscode from 'vscode';
import { diagnosticDocumentationUrl } from '@cratis/screenplay-compiler';

export function linkedDiagnosticCode(code: string): NonNullable<vscode.Diagnostic['code']> {
    const url = diagnosticDocumentationUrl(code);
    return url === undefined ? code : { value: code, target: vscode.Uri.parse(url) };
}

export function diagnosticCodeValue(code: vscode.Diagnostic['code']): string | number | undefined {
    return typeof code === 'object' ? code.value : code;
}
