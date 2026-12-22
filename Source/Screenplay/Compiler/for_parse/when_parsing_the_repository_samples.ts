// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { describe, beforeAll, it } from 'vitest';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { compileApplication } from '../Files/PlayApplicationAssembly';
import { parse } from '../ScreenplayCompiler';
import { portableMatchSuggestions } from '../Parsing/PortableMatchSuggestions';

const repository = resolve(__dirname, '../../../..');
const corpus = join(repository, 'Source/DotNET/Screenplay.CanonicalCorpus/Corpus');
const generatedInputSource = join(corpus, 'RegisterProject/v7/rejected/generated-input.play');
const eventRoutes = join(corpus, 'EventRoutes');
const identityAuthorization = join(repository, 'Source/Screenplay/Compiler/Conformance/identity-authorization.play');

function playFiles(folder: string): string[] {
    return readdirSync(folder).flatMap(entry => {
        const path = join(folder, entry);
        if (entry === 'node_modules' || entry === 'bin' || entry === 'obj') {
            return [];
        }
        return statSync(path).isDirectory() ? playFiles(path) : path.endsWith('.play') ? [path] : [];
    });
}

// Scan rejection fixtures too: semantic refusals may parse successfully, while deliberately invalid
// authoring sources pin their exact diagnostics. EventRoutes modules also need their sibling source
// declarations; this single-file scan pins their isolated-fragment diagnostics, not folder admission.
describe('when parsing the repository samples', () => {
    let files: string[];
    let errors: string[];

    beforeAll(() => {
        files = playFiles(join(repository, 'Source'));
        errors = files.flatMap(file => parse(readFileSync(file, 'utf8'), file).diagnostics
            .filter(diagnostic => diagnostic.severity === 'error')
            .map(diagnostic => `${file}:${diagnostic.location.line} ${diagnostic.code}${file === identityAuthorization ? '' : ` ${diagnostic.message}`}`));
    });

    it('should find the samples', () => {
        files.length.should.be.greaterThan(20);
    });

    it('should not report mismatched navigation or lookup names in any published sample', () => {
        const samples = join(repository, 'Samples');
        const warnings = readdirSync(samples, { withFileTypes: true }).filter(entry => entry.isDirectory()).flatMap(entry => {
            const sources = new Map(playFiles(join(samples, entry.name)).map(file => [file, readFileSync(file, 'utf8')]));
            return compileApplication(sources).diagnostics.filter(diagnostic =>
                diagnostic.code === DiagnosticCodes.NavigationParameterMissesScreenKey ||
                diagnostic.code === DiagnosticCodes.ScreenSelectionMissingKey || diagnostic.code === DiagnosticCodes.UnknownScreenLookupParameter);
        });
        warnings.should.be.empty;
    });

    it('should report only the expected rejection and isolated-fragment diagnostics', () => {
        errors.should.deep.equal([
            `${join(eventRoutes, 'composite-commands/source/module.play')}:9 PLAY0034 Unexpected 'streamId' in command body`,
            `${join(eventRoutes, 'composites/source/module.play')}:9 PLAY0034 Unexpected 'streamId' in command body`,
            ...[25, 35, 43, 57].map(line => `${join(eventRoutes, 'composites/source/module.play')}:${line} PLAY0549 Stream 'Account.Ledger' is NotFound; routing requires one physical source and stream.`),
            `${join(eventRoutes, 'observer-filters/source/module.play')}:10 PLAY0034 Unexpected 'streamId = "period"' in command body`,
            ...[25, 29].map(line => `${join(eventRoutes, 'observer-filters/source/module.play')}:${line} PLAY0665 An observer filter must name one physical event source and, when supplied, one stream belonging to it.`),
            `${join(eventRoutes, 'observer-filters/source/module.play')}:39 PLAY0549 Stream 'Account.Notes' is NotFound; routing requires one physical source and stream.`,
            `${join(eventRoutes, 'observer-filters/source/module.play')}:56 PLAY0549 Stream 'Account.Archive' is NotFound; routing requires one physical source and stream.`,
            `${join(eventRoutes, 'observer-filters/source/module.play')}:61 PLAY0549 Stream 'Account.Archive' is NotFound; routing requires one physical source and stream.`,
            `${join(eventRoutes, 'production-routes/source/module.play')}:9 PLAY0034 Unexpected 'streamId = period' in command body`,
            ...[[11, 'Notes'], [14, 'Periods'], [22, 'Archive'], [32, 'Notes']].map(([line, stream]) => `${join(eventRoutes, 'production-routes/source/module.play')}:${line} PLAY0504 Stream 'Account.${stream}' is NotFound; routing requires one physical source and stream.`),
            ...[[40, 'Notes'], [43, 'Periods'], [48, 'Base'], [54, 'Archive']].map(([line, stream]) => `${join(eventRoutes, 'production-routes/source/module.play')}:${line} PLAY0549 Stream 'Account.${stream}' is NotFound; routing requires one physical source and stream.`),
            `${join(eventRoutes, 'rejections/all-pin.play')}:2 PLAY0802 Stream 'Account.Archive' has the reserved stored name 'All'; choose a stored name other than 'All'.`,
            `${join(eventRoutes, 'rejections/all.play')}:2 PLAY0802 Stream 'Account.All' has the reserved stored name 'All'; choose a stored name other than 'All'.`,
            `${join(eventRoutes, 'rejections/default.play')}:1 PLAY0802 Event source 'Account' has the reserved stored name 'Default'; choose a stored name other than 'Default'.`,
            `${join(eventRoutes, 'rejections/nfc.play')}:9 PLAY0504 A stream id text literal must be Unicode NFC.`,
            `${join(eventRoutes, 'rejections/production-outside-command.play')}:12 PLAY0663 Only command event productions can declare a stream route.`,
            `${join(eventRoutes, 'rejections/type.play')}:8 PLAY0504 Command identifier 'id' does not have the source's nominal identifier type 'Uuid'. The stream does not supply a destination.`,
            ...[
                [8, 'streamId = key'], [14, 'streamId = 9007199254740991'], [21, 'streamId = 9007199254740990'],
                [28, 'streamId = -9007199254740991'], [35, 'streamId = -9007199254740990'],
                [43, 'streamId = text'], [51, 'streamId = key'], [68, 'streamId = text']
            ].map(([line, text]) => `${join(eventRoutes, 'scalar/source/module.play')}:${line} PLAY0034 Unexpected '${text}' in command body`),
            ...[41, 46].map(line => `${join(eventRoutes, 'specifications/source/module.play')}:${line} PLAY0549 Stream 'Account.Archive' is NotFound; routing requires one physical source and stream.`),
            `${join(eventRoutes, 'specifications/source/module.play')}:50 PLAY0549 Stream 'Account.Notes' is NotFound; routing requires one physical source and stream.`,
            `${join(corpus, 'GeneratedConceptRules/v20/source/declarations.play')}:8 PLAY0699 Match pattern: lookaround at offset 1. ${portableMatchSuggestions.lookaround}`,
            `${generatedInputSource}:10 PLAY0485 Generated property 'projectId' cannot be supplied as request or form input.`,
            // Isolated fragments of the ScreenComposition folder; its layout declaring the outlet lives in a sibling file.
            `${join(corpus, 'ScreenComposition/v1/source/folder/Workspaces/Tracking/Tracking.play')}:3 PLAY0903 Contribution to unknown outlet 'Navigation' - no layout or template declares 'outlet Navigation of <kind>'`,
            `${join(corpus, 'ScreenComposition/v1/source/folder/Workspaces/Workspaces.play')}:46 PLAY0903 Contribution to unknown outlet 'Navigation' - no layout or template declares 'outlet Navigation of <kind>'`,
            // Incomplete conformance documents: hooks open slices whose form is not declared, or an outlet's layout is not declared.
            `${join(repository, 'Source/Screenplay/Compiler/Conformance/acme-admissions.play')}:43 PLAY0908 Hook 'put' opens slice 'Shop.Basket.PutInBasket', which has no screen to open and cannot run - give the slice a screen - its input 'basketId' needs a form`,
            // Action-subject packs include deliberate parser recovery and malformed clause/input cases.
            `${join(repository, 'Source/Screenplay/Compiler/Conformance/action-subjects/source.play')}:40 PLAY0036 Command 'TwoIdentifiers' already marks 'itemId' as identifier - only one property can be the identifier`,
            ...[142, 144, 147].map(line => `${join(repository, 'Source/Screenplay/Compiler/Conformance/action-subjects/source.play')}:${line} PLAY0817 Invalid action subject clause - expected one 'for item' or 'for screen' before the label on an action`),
            `${join(repository, 'Source/Screenplay/Compiler/Conformance/action-subjects/source.play')}:150 PLAY0319 Invalid argument 'with itemId' - expected 'with <name> from <binding>'`,
            `${join(repository, 'Source/Screenplay/Compiler/Conformance/action-subjects/source.play')}:152 PLAY0319 Duplicate argument 'name' - supply each input only once`,
            `${join(repository, 'Source/Screenplay/Compiler/Conformance/action-subjects/source.play')}:159 PLAY0192 Duplicate read model 'Row' - a read model is declared once`,
            `${join(repository, 'Source/Screenplay/Compiler/Conformance/action-subjects/source.play')}:44 PLAY0661 Read-model lookup is missing key parts: rowId.`,
            // Frozen syntax fixtures include a later generation without its predecessor.
            `${join(repository, 'Source/Screenplay/Compiler/Conformance/constructs.play')}:73 PLAY0448 Event 'CustomerRegistered' in slice 'Register' is missing generation 1 before generation 2`,
            // This frozen authoring fixture preserves the legacy duplicate for recovery-tree coverage.
            `${join(repository, 'Source/Screenplay/Compiler/Conformance/described-handler.play')}:36 PLAY0168 A command cannot declare more than one handler.`,
            ...[[24, 'help', 'Shop.Orders.PlaceOrder'], [28, 'cancel', 'CancelOrder'], [32, 'archive', 'CancelOrder'], [33, 'place', 'Shop.Orders.PlaceOrder']].map(([line, hook, slice]) => `${join(repository, 'Source/Screenplay/Compiler/Conformance/feature-toolbars.play')}:${line} PLAY0908 Hook '${hook}' opens slice '${slice}', which has no screen to open and cannot run - give the slice a screen - its input 'orderId' needs a form`),
            ...[[5, 'PLAY1237'], [10, 'PLAY1237'], [8, 'PLAY1237'], [19, 'PLAY1237'], [19, 'PLAY1208']].map(([line, code]) => `${identityAuthorization}:${line} ${code}`),
            `${join(repository, 'Source/Screenplay/Compiler/Conformance/navigation-screen-targets.play')}:5 PLAY0903 The module 'Shop' changes outlet 'sidebar', which no layout or template declares - declare it with 'outlet sidebar of <kind>'`,
            // The navigation fixture checks that the composite's key error is not also reported as a navigation warning.
            `${join(repository, 'Source/Screenplay/Compiler/Conformance/navigation-target-keys.play')}:74 PLAY0661 Read-model lookup is missing key parts: partId.`,
            // The metadata-only fixture deliberately declares no operational public output.
            `${join(repository, 'Source/Screenplay/Compiler/Conformance/public-events.play')}:6 PLAY0609 Outbound Translate slice 'PublishInvoice' must produce exactly one local public event type; found 0.`,
            `${join(repository, 'Source/Screenplay/Compiler/Conformance/public-events.play')}:8 PLAY0448 Event 'InvoicePublished' in slice 'PublishInvoice' is missing generation 1 before generation 2`,
            ...[[18, 'place', 'Shop.Orders.PlaceOrder'], [19, 'nav:later', 'Orders.PlaceOrder'], [20, 'secondary', 'PlaceOrder']].map(([line, hook, slice]) => `${join(repository, 'Source/Screenplay/Compiler/Conformance/toolbar-buttons.play')}:${line} PLAY0908 Hook '${hook}' opens slice '${slice}', which has no screen to open and cannot run - give the slice a screen - its input 'orderId' needs a form`),
        ]);
    });
});
