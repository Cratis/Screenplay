// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { compileApplication } from '../../Files/PlayApplicationAssembly';

const { DesignOnlyScreen, DuplicateScreen, MissingDialogScreenParameter, ProvisionFieldMissing, UnprovidedScreenNeed, UnknownDialogScreen, UnknownScreenNeed } = DiagnosticCodes;

function screenDiagnostics(files: [string, string][]) {
    return compileApplication(new Map(files)).diagnostics.filter(diagnostic =>
        [DesignOnlyScreen, DuplicateScreen, MissingDialogScreenParameter, ProvisionFieldMissing, UnprovidedScreenNeed, UnknownDialogScreen, UnknownScreenNeed].some(code => diagnostic.code === code)
    );
}

function locations(files: [string, string][]) {
    return screenDiagnostics(files).map(diagnostic => [diagnostic.code, diagnostic.location.path, diagnostic.location.line]);
}

describe('when validating screens across files', () => {
    it('reports duplicate free screens declared by different parts of one feature', () => {
        locations([
            ['first.play', 'module M\n  feature F\n    screen Browse'],
            ['second.play', 'module M\n  feature F\n    screen Browse'],
        ]).should.deep.equal([
            [DuplicateScreen, 'second.play', 3],
            [DesignOnlyScreen, 'first.play', 3],
            [DesignOnlyScreen, 'second.play', 3],
        ]);
    });

    it('resolves a module screen from a slice in another file before checking its needs', () => {
        locations([
            ['first.play', 'module M\n  screen Browse\n    data String[] as items'],
            ['second.play', 'module M\n  feature F\n    slice StateView List\n      uses screen Browse'],
        ]).should.deep.equal([[UnprovidedScreenNeed, 'second.play', 4]]);
    });

    it.each([
        ['table columns and row keys', '  table entries\n    column label\n    on row-click navigate to Browse by rowId', 2],
        ['summary fields in a section', '  section Details\n    summary entries\n      field label label "Label"', 1],
        ['component bindings', '  component Controls.Picker picker\n    context from data entries.item', 1],
    ])('requires %s read from an inferred shape', (_case, directives, count) => {
        locations([
            ['screens.play', `screen Browse\n  data Entry[] as entries\n${directives}`],
            ['model.play', [
                'module M',
                '  feature F',
                '    slice StateView S',
                '      readmodel Row',
                '        id Uuid key',
                '      query List => Row[]',
                '      uses screen Browse',
                '        data entries via query List',
            ].join('\n')],
        ]).should.deep.equal(Array.from({ length: count }, () => [ProvisionFieldMissing, 'model.play', 8]));
    });

    it('checks that a provision for a screen with no needs has no inferred target', () => {
        screenDiagnostics([
            ['screens.play', 'screen Browse'],
            ['model.play', 'module M\n  feature F\n    slice StateView S\n      uses screen Browse\n        data entries via query List'],
        ]).map(diagnostic => [diagnostic.code, diagnostic.message]).should.deep.equal([
            [UnknownScreenNeed, "Screen 'Browse' does not need 'entries' - it declares no data needs"],
        ]);
    });

    it('reports missing adopted-dialog keys in ordinal order, instead of adoption order', () => {
        screenDiagnostics([
            ['screens.play', 'screen Lookup\n  data Row as first\n  data Row as second'],
            ['model.play', [
                'module M',
                '  feature F',
                '    slice StateView S',
                '      readmodel Row',
                '        id Uuid key',
                '      query First => Row optional',
                '        by zebra Uuid',
                '      query Second => Row optional',
                '        by Alpha Uuid',
                '      uses screen Lookup',
                '        data first via query First by zebra',
                '        data second via query Second by Alpha',
                '      screen Browse',
                '        on click',
                '          open dialog screen Lookup',
            ].join('\n')],
        ]).map(diagnostic => [diagnostic.code, diagnostic.message]).should.deep.equal([
            [MissingDialogScreenParameter, "Opening screen 'Lookup' as a dialog requires a binding for 'Alpha'"],
            [MissingDialogScreenParameter, "Opening screen 'Lookup' as a dialog requires a binding for 'zebra'"],
        ]);
    });

    it('does not resolve a named behavior parameter as a declared screen', () => {
        locations([
            ['behavior.play', 'behavior Open\n  parameter target\n  on click\n    open dialog screen target'],
        ]).should.deep.equal([]);
    });

    it('checks plain component openers before guarded branches and the fallback', () => {
        locations([
            ['screen.play', [
                'module M',
                '  feature F',
                '    slice StateView S',
                '      screen Browse',
                '        component Controls.Picker picker',
                '          on click',
                '            open dialog screen Plain',
                '          on double click',
                '            when item.status == "pending"',
                '              open dialog screen Pending',
                '            otherwise',
                '              open dialog screen Other',
            ].join('\n')],
        ]).should.deep.equal([7, 10, 12].map(line => [UnknownDialogScreen, 'screen.play', line]));
    });

    it.each(['layout', 'screen template', 'dialog template'])('checks a dialog opener attached to a %s', owner => {
        const inModule = owner !== 'layout';
        const declaration = `${owner} View\n  on click\n    open dialog screen Missing`;
        const source = inModule ? `module M\n${declaration.replace(/^/gm, '  ')}` : declaration;
        locations([['screen.play', source]]).should.deep.equal([[UnknownDialogScreen, 'screen.play', inModule ? 4 : 3]]);
    });

    it('checks merged named, module, form, feature and free-screen dialog openers in order', () => {
        locations([
            ['first.play', [
                'behavior Open',
                '  on click',
                '    open dialog screen Missing',
                'module M',
                '  on click',
                '    open dialog screen Missing',
                '  form Form for Save',
                '    on submit',
                '      open dialog screen Missing',
                '  feature F',
                '    on click',
                '      open dialog screen Missing',
            ].join('\n')],
            ['second.play', [
                'module M',
                '  screen Free',
                '    on click',
                '      open dialog screen Missing',
                '  on click',
                '    open dialog screen Missing',
                '  form Form for Save',
                '    on submit',
                '      open dialog screen DroppedForm',
                'behavior Open',
                '  on click',
                '    open dialog screen DroppedBehavior',
            ].join('\n')],
        ]).should.deep.equal([
            [DesignOnlyScreen, 'second.play', 2],
            [UnknownDialogScreen, 'first.play', 3],
            [UnknownDialogScreen, 'first.play', 6],
            [UnknownDialogScreen, 'first.play', 9],
            [UnknownDialogScreen, 'first.play', 12],
            [UnknownDialogScreen, 'second.play', 4],
        ]);
    });
});
