// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, it } from 'vitest';
import { parse } from '../../ScreenplayCompiler';
import { resolveActionSubjects } from '../../ScreenActionSubjects';
import { ApplicationSyntax } from '../../Syntax/Structure';
import { toSyntaxJson } from '../../Syntax/SyntaxJson';

const source = readFileSync(resolve(__dirname, '../property-choices.play'), 'utf8');
const item = 'choose itemId from query PickerRows show name';
const button = 'choose related from query PickerRows show name';

describe('when compiling host choices', () => {
    it('should compile a button and an action item with host choices', () => {
        parse(source).diagnostics.filter(diagnostic => diagnostic.severity === 'error').should.deep.equal([]);
    });

    it('should reparse the canonical C# print into the syntax produced from the fixture', () => {
        const printed = parse(readFileSync(resolve(__dirname, '../property-choices.printed.txt'), 'utf8'));
        JSON.parse(JSON.stringify(toSyntaxJson(printed.value))).should.deep.equal(JSON.parse(readFileSync(resolve(__dirname, '../property-choices.syntax.json'), 'utf8')));
    });

    it('should not fill a chosen input from a nominal row key or warn about it', () => {
        const compiled = parse(source);
        const resolved = resolveActionSubjects(compiled.value);
        [...compiled.diagnostics, ...resolved.diagnostics].filter(diagnostic => diagnostic.severity === 'warning' || diagnostic.severity === 'error').should.deep.equal([]);
        toolbar(resolved.value).items.map(entry => entry.parameters.map(parameter => [parameter.name, parameter.binding.path])).should.deep.equal([[], [['itemId', 'item.rowId']]]);
    });

    it.each([false, true])('should omit unassigned host choices from syntax JSON (effective: %s)', effective => {
        const authored = parse(source).value;
        const application = effective ? resolveActionSubjects(authored).value : authored;
        const json = JSON.parse(JSON.stringify(toSyntaxJson(toolbar(application))));
        [json.buttons[0].choices.length, json.items[0].choices.length, Object.hasOwn(json.items[1], 'choices')].should.deep.equal([2, 1, false]);
    });

    it.each([
        [button, 'choose related from query PickerRows', 'PLAY0760'],
        [item, 'choose itemId from query PickerRows', 'PLAY0103'],
        [button, `${button}\n            ${button}`, 'PLAY0760'],
        [item, `${item}\n            ${item}`, 'PLAY0103'],
        ['slice RetryItem opens drawer', 'runs close', 'PLAY0760'],
        ['action Retry for item', 'navigate to Items', 'PLAY0103'],
        ['action Retry for item', 'dialog RetryDialog', 'PLAY0103'],
        [button, 'choose missing from query PickerRows show name', 'PLAY1228'],
        [item, 'choose generatedId from query PickerRows show name', 'PLAY1228'],
        [item, `${item}\n            parameter itemId from item.rowId`, 'PLAY1229'],
    ])('should report invalid host choice after replacing %s with %s', (original, replacement, code) => {
        parse(source.replaceAll(original, replacement)).diagnostics.some(diagnostic => diagnostic.code === code && diagnostic.severity === 'error').should.equal(true);
    });
});

function toolbar(application: ApplicationSyntax) {
    return application.modules[0].features[0].slices[1].screens[0].directives.find(directive => directive.kind === 'ScreenToolbarSyntax')!;
}
