// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { compileApplication } from '../PlayApplicationAssembly';

const view = `module Tasks
  feature Browsing
    slice StateView Rows
      readmodel TaskRow
        id String key
        tags String[]`;

const queries = `module Tasks
  feature Browsing
    slice StateView Browse
      query ListTasks => TaskRow[]
        filter tag String optional matching tags contains tag
      screen Tasks
        data TaskRow[] via query ListTasks
        table TaskRow
          search sets ListTasks.tag
          column id`;

describe('when validating collection filters across files', () => {
    it.each([
        ['ListTasks', ['PLAY1178']],
        ['ImportedQuery', []],
    ])('should reject membership-only search only after resolving %s', (query, diagnostics) => {
        const documents = new Map([
            ['app.play', 'import "view.play"\nimport "queries.play"'],
            ['view.play', view],
            ['queries.play', queries.replace('search sets ListTasks.tag', `search sets ${query}.tag`)],
        ]);
        const result = compileApplication(documents, ['app.play']);
        result.diagnostics.map(diagnostic => diagnostic.code).should.deep.equal(diagnostics);
    });
});
