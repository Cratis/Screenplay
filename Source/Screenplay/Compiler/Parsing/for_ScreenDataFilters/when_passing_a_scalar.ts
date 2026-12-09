// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';
import { parse } from '../../ScreenplayCompiler';

it.each([
    ['String', '"hello"', true], ['String', "'hello'", true], ['String', '"foo" + "bar"', false],
    ['Uuid', '"8aada2bf-3892-4ba5-87a2-83cbc778d2fe"', true], ['Uuid', '"other"', false],
    ['Date', '"2026-12-10"', true], ['Date', '"2026-02-29"', false], ['Date', '"0000-01-01"', false],
    ['DateTime', '"2026-12-10T12:00:00.0000000+00:00"', true], ['DateTime', '"2026-12-10"', false],
    ['Int', '1', true], ['Int', '1.50', false], ['Int', '1e30', false],
    ['Decimal', '1.50', true], ['Decimal', 'false', false], ['String[]', '"one"', false],
])('should check the value %s %s', (type, value, valid) => {
    const source = `module Projects
  feature Tracking
    slice StateView Catalog
      readmodel ProjectView
        value ${type}
      query ListProjects => ProjectView[]
        filter value ${type} optional
      screen Catalog
        data ProjectView[] via query ListProjects
          filter value = ${value}`;
    parse(source).diagnostics.some(diagnostic => diagnostic.code === 'PLAY1197').should.equal(!valid);
});

it.each([
    ['        by value String', '', 'PLAY1196'],
    ['        filter value String optional matching value contains value', '\n        table ProjectView\n          search sets ListProjects.value', 'PLAY1198'],
    ['        filter value String optional', '', 'PLAY0104'],
])('should diagnose a key, a search collision or a malformed child', (argument, table, code) => {
    const assignment = code === 'PLAY0104' ? 'value' : 'value = "Name"';
    const source = `module Projects
  feature Tracking
    slice StateView Catalog
      readmodel ProjectView
        value String
      query ListProjects => ProjectView[]
${argument}
      screen Catalog
        data ProjectView[] via query ListProjects
          filter ${assignment}${table}`;
    parse(source).diagnostics.some(diagnostic => diagnostic.code === code).should.equal(true);
});
