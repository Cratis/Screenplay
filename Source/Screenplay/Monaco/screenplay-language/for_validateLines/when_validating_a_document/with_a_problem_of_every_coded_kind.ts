// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { describe, beforeEach, it } from 'vitest';
import { compileApplication, completenessDiagnostics, parse, parseCaptureSource, parseProjectionSource, parseSpecificationSource } from '@cratis/screenplay-compiler';
import { diagnosticCodes } from '../../diagnostic-codes';
import { mergeSymbols, scanDocument } from '../../symbols';
import { ValidationIssue, validateLines } from '../../validation';

// One document holding every condition the editor and the compiler both check, so a condition added
// later without a code fails here rather than reaching a user as a codeless squiggle.
const document = [
    'layout Shell',
    '  outlet brand of navigation',
    '    logo image "/logo.svg" title "Brand"',
    'rehearsal Production',
    'rehearsal Load_Test',
    'rehearsal Staging',
    '  owner Someone',
    '  grants Undeclared',
    '  suspends Nowhere',
    'rehearsal staging',
    'rehearsal Gated',
    '  authorize Missing',
    'rehearsal Owned',
    '  authorize OwnsAsset',
    'policy OwnsSubject',
    '  require claim "owner" matches subject',
    'rehearsal SubjectGated',
    '  authorize OwnsSubject',
    'role',
    'role Looping',
    '  carries Looping',
    'role Looping',
    'policy NeedsUndeclared',
    '  require role "Undeclared"',
    'group',
    'group Finance',
    'group Finance',
    'policy Ungrouped',
    '  require group "Undeclared"',
    'policy MissingGroupName',
    '  require group Finance',
    'policy OwnsAsset',
    '  asset String',
    '  require authenticated',
    'system Partner',
    '  setting baseUrl in Demo = "https://sandbox.partner.com"',
    'screen InvalidActionPresentation',
    '  action ArchiveInvoice for screen',
    '    presentation placement "row-menu"',
    'module InvocationMappingPaths',
    '  feature F',
    '    slice Automation S',
    '      event Occurred',
    '        note String',
    '      command Record',
    '        note String',
    '      reaction R',
    '        when Occurred',
    '          invokes Record',
    '            note = missing',
    'system Carrier',
    '  ability Send often',
    '    parcel Parcel',
    '    outcome Refused',
    '  ability send',
    'time zone "UTC"',
    'time zone "Europe/Oslo"',
    'reaction batches atomic',
    'reaction batches atomic',
    'command reads protected',
    'command reads protected',
    'type OptionalExamples',
    '  value String?',
    '  id Uuid identifier optional',
    'module ClockMappingExamples',
    '  feature Dates',
    '    slice StateChange Borrowing',
    '      command Borrow',
    '        produces Borrowed',
    '          dueBy = today + 14 days',
    '      event Borrowed',
    '        dueBy String',
    'module OptionalExamples',
    '  feature F',
    '    slice StateChange S',
    '      command C',
    '        calendar "UTC"',
    '        calendar "Europe/Oslo"',
    '        reads View optional as existing',
    '      specification Zoned',
    '        given time zone "UTC"',
    '        given time zone "Europe/Oslo"',
    '        then invokes',
    'concept InvoiceId : Guid',
    'concept InvoiceId : String',
    'concept Amount : Wat',
    '',
    'module Invoicing',
    '  import Customers.CustomerRegistered',
    '  feature Invoices',
    '    slice Wat Register',
    '      event InvoiceRegistered',
    '        invoiceId InvoiceId',
    '\t        amount Amount',
    '      command RegisterInvoice',
    '        invoiceId InvoiceId identifier',
    '        amount Amount identifier',
    '        reference Unknown',
    '        authorize CanRegister',
    '        produces InvoiceArchived',
    '          registeredBy = $context.wat',
    '          causedBy = $context.causedBy.wat',
    '          department = $context.identity.wat',
    '      command ArchiveInvoice',
    '        invoiceId InvoiceId identifier',
    '        produces InvoiceArchived',
    '      projection Statistics => StatisticsReadModel',
    '        from InvoiceRegistered',
    '          cause = $eventContext.causationId',
    '          causeName = $causedBy.displayName',
    '          typeName = $eventContext.eventType.name',
    '          firstCause = $eventContext.causation.occurred',
    '          nothing = $eventContext.',
    '          count bySource.$eventSourceId',
    '      command Rename',
    '        invoiceId InvoiceId identifier',
    '        otherId InvoiceId',
    '        produces event Renamed generation 2',
    '          invoiceId InvoiceId = invoiceId',
    '          id "Renamed"',
    '          id "Older"',
    '          documentation "not fenced"',
    '        produces Other',
    '          for otherId',
    '      event Renamed',
    '      reaction React',
    '        every 1 day',
    '          produces event Unsupported',
    '      query Overdue => OverdueReadModel[]',
    '        performer',
    '          csharp',
    '            ```',
    '            return readModels;',
];

describe('when validating a document with a problem of every coded kind', () => {
    let issues: ValidationIssue[];

    beforeEach(() => {
        issues = validateLines(document);
        // PLAY0861 is produced locally and must survive the compiler-to-editor adapter.
        issues.push(...validateLines(['policy Access', '  require ' + '('.repeat(129) + 'authenticated' + ')'.repeat(129)])
            .filter(issue => issue.code === diagnosticCodes.conditionDepthExceeded));
        const scenarioCases = [
            ['scenario Outside'],
            ['module Orders', '  feature Delivery', '    scenario Empty'],
            ['module Orders', '  feature Delivery', '    scenario MissingAction', '      step Start'],
            ['module Orders', '  feature Delivery', '    scenario Repeat', '      step Start', '        when Place', '      step Start', '        when Pay'],
        ];
        issues.push(...scenarioCases.flatMap(lines => validateLines(lines, { compilerDiagnostics: parse(lines.join('\n')).diagnostics })));
        const responses = [
            ['concept Code : String', '  validate', '    matches phone', '    matches "["', '    matches "(?=a)"', '    matches "^(?![\\s\\S]*a)"'],
            ['command C', 'example Fixture : C', '  no stream'],
            ['command C', '  handler', '    implementation', '      hint " "', '      unknown', '      file C.cs', '      file D.cs'],
            ['type Outside', '  id Uuid generated'],
            ['concept Id : Uuid', 'command C', '  id Id generated', '  generated String', '  value String generated', '  other Id identifier generated', '  returns', '    id String = id', '    id = unknown'],
            ['concept Id : Uuid', 'command C', '  id Id generated', '  returns @id', '  returns'],
            ['concept Id : Uuid', 'command C', '  id Id generated', '  returns @id', 'specification S', '  when C', '    id = "wrong input"', '    generated nope = "wrong fixture"', '  then returns', '    nope = "wrong shape"'],
        ];
        issues.push(...responses.flatMap(lines => validateLines(lines)));
        const sources = [
            ['eventsource Account', '  identifier Uuid optional'],
            ['eventsource Account', '  stream Other', 'command C', '  stream Account.Missing'],
            ['import Account.Transactions', 'type Transactions', '  value String', 'eventsource Account', '  stream Transactions', 'command C', '  stream Account.Transactions'],
            ['eventsource Account', '  stream Transactions', '    streamId Int'],
            ['eventsource Account', '  stream Transactions', '    prefix "unkeyed:"'],
            ['eventsource Account', '  id "Account"'],
        ];
        issues.push(...sources.flatMap(lines => validateLines(lines)));
        const vectors = JSON.parse(readFileSync(new URL('../../../../Compiler/Conformance/diagnostics.json', import.meta.url), 'utf8')) as { cases: { source: string[]; diagnostics: string[] }[] };
        const authoring = ['PLAY1168', 'PLAY1169', 'PLAY1170', 'PLAY1149', 'PLAY1150', 'PLAY0890', 'PLAY0892', 'PLAY0854', 'PLAY0855', 'PLAY0856', 'PLAY0857', 'PLAY0273', 'PLAY0698', 'PLAY0694', 'PLAY0700', 'PLAY0701', 'PLAY0687', 'PLAY0685', 'PLAY0672', 'PLAY0673', 'PLAY0674', 'PLAY0675', 'PLAY0676', 'PLAY0677', 'PLAY0678', 'PLAY0679', 'PLAY0680', 'PLAY0681', 'PLAY0667', 'PLAY0668', 'PLAY0669', 'PLAY0670', 'PLAY0633', 'PLAY0634', 'PLAY0635', 'PLAY0636', 'PLAY0637', 'PLAY0638', 'PLAY0639', 'PLAY0640', 'PLAY0641', 'PLAY0642', 'PLAY0643', 'PLAY0644', 'PLAY0645', 'PLAY0646', 'PLAY0647', 'PLAY0648', 'PLAY0649', 'PLAY0596', 'PLAY0597', 'PLAY0598', 'PLAY0599', 'PLAY0600', 'PLAY0601', 'PLAY0010', 'PLAY0012', 'PLAY0013', 'PLAY0560', 'PLAY0561', 'PLAY0562', 'PLAY0563', 'PLAY0564', 'PLAY0565', 'PLAY0653', 'PLAY0566', 'PLAY0567', 'PLAY0568', 'PLAY0569', 'PLAY0570', 'PLAY0571', 'PLAY0572', 'PLAY0577', 'PLAY0581', 'PLAY0582', 'PLAY0583', 'PLAY0584', 'PLAY0586', 'PLAY0587', 'PLAY0590', 'PLAY0591', 'PLAY0592', 'PLAY0593', 'PLAY0594', 'PLAY0595', 'PLAY1257', 'PLAY0558', 'PLAY0514', 'PLAY0515', 'PLAY0518', 'PLAY0519', 'PLAY0341', 'PLAY0342', 'PLAY0343', 'PLAY0344', 'PLAY0391', 'PLAY0453', 'PLAY0538', 'PLAY0539', 'PLAY0543', 'PLAY0545', 'PLAY0801', 'PLAY0802', 'PLAY0803']
            .map(code => vectors.cases.find(vector => vector.diagnostics.some(diagnostic => diagnostic.startsWith(code + '@')))!.source);
        issues.push(...authoring.flatMap(lines => validateLines(lines)));
        const interactionSyntax = vectors.cases.filter(vector => vector.diagnostics.some(diagnostic => [
            'PLAY0300', 'PLAY0301', 'PLAY0302', 'PLAY0303', 'PLAY0304', 'PLAY0305', 'PLAY0306', 'PLAY0308', 'PLAY0309', 'PLAY0310', 'PLAY0311', 'PLAY0312', 'PLAY0313', 'PLAY0314', 'PLAY0315', 'PLAY0316', 'PLAY0317', 'PLAY0318', 'PLAY0321', 'PLAY0323', 'PLAY0325', 'PLAY0326',
        ].includes(diagnostic.split('@')[0])));
        issues.push(...interactionSyntax.flatMap(vector => validateLines(vector.source)));
        const sourceParsers = { projection: parseProjectionSource, capture: parseCaptureSource, specification: parseSpecificationSource };
        const declarationCodes = new Set(['PLAY0054', 'PLAY0059', 'PLAY0060', 'PLAY0076', 'PLAY0092', 'PLAY0191', 'PLAY0192', 'PLAY0284', 'PLAY0287',
            'PLAY0381', 'PLAY0383', 'PLAY0447', 'PLAY0448', 'PLAY0452', 'PLAY0859', 'PLAY0860',
            'PLAY0285', 'PLAY0286', 'PLAY0292', 'PLAY0293', 'PLAY0466', 'PLAY0467', 'PLAY0816',
            'PLAY0037', 'PLAY0038', 'PLAY0039', 'PLAY0040', 'PLAY0041', 'PLAY0142', 'PLAY0171', 'PLAY0175', 'PLAY0177',
            'PLAY0178', 'PLAY0179', 'PLAY0180', 'PLAY0282', 'PLAY0283', 'PLAY0369', 'PLAY0410', 'PLAY0411', 'PLAY0412']);
        for (const vector of vectors.cases as (typeof vectors.cases[number] & { sourceFamily?: keyof typeof sourceParsers })[]) {
            if (!vector.diagnostics.some(diagnostic => declarationCodes.has(diagnostic.split('@')[0]))) continue;
            const compilerDiagnostics = vector.sourceFamily === undefined ? undefined : sourceParsers[vector.sourceFamily](vector.source.join('\n')).diagnostics;
            issues.push(...validateLines(vector.source, { compilerDiagnostics }));
        }
        const hostLanguage = vectors.cases.find(vector => vector.diagnostics.some(diagnostic => diagnostic.startsWith(`${diagnosticCodes.hostLanguageExpression}@`)))!.source;
        issues.push(...validateLines(hostLanguage, { compilerDiagnostics: parse(hostLanguage.join('\n')).diagnostics }));
        // Pinning is opt-in completeness, so ordinary compilation has no conformance vector for it.
        const storedEnumeration = ['concept Status : Enum', '  draft', 'module M', '  feature F', '    slice StateChange S', '      event E', '        status Status'];
        issues.push(...validateLines(storedEnumeration, { compilerDiagnostics: completenessDiagnostics(parse(storedEnumeration.join('\n')), ['enum-pinning']) }));
        issues.push(...validateLines(['module M', '  form Entry for C', '  form Entry for C']));
        const identity = ['identity', '  department String from claim "department"'];
        issues.push(...validateLines(identity, { application: mergeSymbols(scanDocument(['identity'])) }));
        issues.push(...validateLines(['concept C : String', '  description invalid', '  description', '    ```text', '    ```', '  description "One"', '  description "Two"']));
        // Catalogue entries for C#-only checks are not promises of local TypeScript validation.
        // A host may supply them; the adapter must preserve their codes rather than drop them.
        const nativeOnly = ['PLAY1256', 'PLAY1240', 'PLAY1241', 'PLAY1242', 'PLAY1243', 'PLAY1244', 'PLAY1245', 'PLAY1276', 'PLAY0691', 'PLAY0692', 'PLAY0688', 'PLAY0689', 'PLAY0682', 'PLAY0683', 'PLAY0684', 'PLAY0686', 'PLAY0650', 'PLAY0651', 'PLAY0652', 'PLAY0602', 'PLAY0603', 'PLAY0604', 'PLAY0605', 'PLAY0606', 'PLAY0559', 'PLAY0530', 'PLAY0531', 'PLAY0532', 'PLAY0533', 'PLAY0534', 'PLAY0535', 'PLAY0536', 'PLAY0537',
            'PLAY0345', 'PLAY0346', 'PLAY0347', 'PLAY0348', 'PLAY0540', 'PLAY0541', 'PLAY0542', 'PLAY0544', 'PLAY0546',
            'PLAY0661', 'PLAY0666', 'PLAY0690', 'PLAY0573', 'PLAY0574', 'PLAY0575', 'PLAY0576', 'PLAY0578', 'PLAY0579', 'PLAY0580', 'PLAY0585', 'PLAY0588', 'PLAY0589',
            'PLAY0622', 'PLAY0623', 'PLAY0624', 'PLAY0626', 'PLAY0627', 'PLAY0628', 'PLAY0629', 'PLAY0630', 'PLAY0631', 'PLAY0632', 'PLAY0654', 'PLAY0655', 'PLAY0656', 'PLAY0720', 'PLAY0722', 'PLAY0891', 'PLAY0893', 'PLAY0894', 'PLAY0895', 'PLAY0896', 'PLAY0897', 'PLAY0898', 'PLAY0899', 'PLAY0900', 'PLAY0901', 'PLAY0902', 'PLAY0903', 'PLAY0904', 'PLAY0905',
            // A screen visual's file is checked where a model root is opened, beside the files.
            'PLAY0952',
            // Free screens: shapes, needs and provisions are checked against the whole model, which only the native compiler reads (decision 0165).
            'PLAY1151', 'PLAY1152', 'PLAY1153', 'PLAY1154', 'PLAY1155', 'PLAY1156', 'PLAY1157', 'PLAY1158', 'PLAY1159', 'PLAY1160', 'PLAY1161', 'PLAY1162', 'PLAY1163', 'PLAY1164',
            'PLAY0906', 'PLAY0907', 'PLAY0908', 'PLAY0909', 'PLAY0910', 'PLAY0911', 'PLAY0912', 'PLAY0913', 'PLAY0914', 'PLAY0915',
            // The design system and the extended theme: reported by the native compiler's cross-checks (tokens, references, contrast, modes).
            'PLAY0916', 'PLAY0917', 'PLAY0918', 'PLAY0919', 'PLAY0920', 'PLAY0921', 'PLAY0922', 'PLAY0923', 'PLAY0924', 'PLAY0925', 'PLAY0926', 'PLAY0927', 'PLAY0928', 'PLAY0929', 'PLAY0930'];
        // Malformed screen composition is a parse error both compilers report.
        issues.push(...validateLines(['module M', '  feature F', '    slice StateView S', '      screen Home', '        template blueprint Crm Page version "latest"']));
        issues.push(...validateLines(['exposure Shell', 'instance']));
        issues.push(...validateLines(['module M'], { compilerDiagnostics: nativeOnly.map(code => ({ code, severity: 'warning', message: 'C# finding', location: { line: 1, column: 1 } })) }));
        // A code can occur during parsing or later validation; retain every source instead of
        // assuming the first conformance case exercises the editor's parser-only diagnostics.
        const routes = ['PLAY1238', 'PLAY1239', 'PLAY1246', 'PLAY0660', 'PLAY0662', 'PLAY0663', 'PLAY0664', 'PLAY0665', 'PLAY0547', 'PLAY0548', 'PLAY0549', 'PLAY0550', 'PLAY0551', 'PLAY1252', 'PLAY1253', 'PLAY1254', 'PLAY1255', 'PLAY1258', 'PLAY1265', 'PLAY1266', 'PLAY1267', 'PLAY1268', 'PLAY1289'].flatMap(code => vectors.cases.filter(vector => vector.diagnostics.some(diagnostic => diagnostic.startsWith(code + '@'))).map(vector => vector.source));
        issues.push(...routes.flatMap(lines => validateLines(lines, { compilerDiagnostics: parse(lines.join('\n')).diagnostics })));
        const authorizationRefusal = [
            'policy Access',
            '  require authenticated',
            'module M',
            '  feature F',
            '    slice Automation S',
            '      event Approved',
            '      command Claim',
            '        authorize Access',
            '      reaction R',
            '        when Approved',
            '          invokes Claim',
            '            on refused by authorization',
            '              acknowledge',
        ];
        issues.push(...validateLines(authorizationRefusal));
        // Interaction recovery findings come from the parser both compilers share.
        const nested = Array.from({ length: 20 }, (_, depth) => [`${' '.repeat(4 + depth * 4)}execute Save`, `${' '.repeat(6 + depth * 4)}on success`]).flat();
        const interactions = [
            ['screen Home', '  uses Missing extra', '    target item.id', '  title "Sibling"'],
            ['screen Home', '  on click extra', '    dance', '  title "Sibling"'],
            ['behavior Recovery', '  on click', ...nested, '  on leave', '    navigate back'],
        ];
        issues.push(...interactions.flatMap(lines => validateLines(lines, { compilerDiagnostics: parse(lines.join('\n')).diagnostics })));
        // External services: the compiler reads every service against the sinks that name it.
        const services = ['concept Email : String pii', 'service Api http', '  operation Put upsert PUT customers', '  operation put remove DELETE /rows/{key}', 'service api http', 'service Unused http', '  allow writes',
            'service Ledger grpc', '  allow writes', '  operation Put upsert ledger.Accounts/Put', '    key id', '  operation Get read ledger.Accounts/Get', '  operation Del remove ledger.Accounts/Delete', '    key id',
            'sink Store for readmodels', '  external Api', '    upsert', 'sink Missing for readmodels', '  external Nowhere', '    upsert Put', '    read Get', '    replay none',
            'sink Wrong for readmodels', '  external Ledger', '    upsert Get', '    read Del', '    replay allowed', 'sink Graphs for graphs', '  external Ledger', '    upsert Put', '    read Get', '    replay none',
            'sink NoWrites for readmodels', '  external Ledger', '    upsert Put', '    read Get', '    replay none', '    remove Missing',
            'service Posts http', '  allow writes', '  operation Post upsert POST /p/{key}', '  operation PGet read GET /p/{key}',
            'sink Allowed for readmodels', '  external Posts', '    upsert Post', '    read PGet', '    replay allowed', 'sink Unstated for readmodels', '  external Posts', '    upsert Post', '    read PGet',
            'service Secrets http', '  allow writes', '  managed identity scope ""', '  operation Put upsert PUT /p/{key}/{env:T}', '    header X-A "{env:KEY}"', '    header X-B secret ""', '    body t secret "{key}-{key}"', '  operation PGet read GET /p/{key}',
            'sink Secrets for readmodels', '  external Secrets', '    upsert Put', '    read PGet', '    replay none',
            'module M', '  feature F', '    slice StateView S', '      event Registered', '        email Email', '      event Removed',
            '      readmodel Row', '        sink Wrong', '        id String key', '        email Email',
            '      projection P => Row', '        from Registered', '          id = $eventSourceId', '          email = email', '        remove with Removed',
            '    slice Translate T', '      capture C', '        source api', '          api Ledger', '          route /rows', '          poll 5m', '        key id', '        map', '          email = email',
            '        append Registered', '          when email', '            email = $.email',
            '      capture D', '        source api', '          api Api', '          response $.x', '          paging token a.b', '          pages 0', '        key id', '        map', '          email = email',
            '        append Registered', '          when email', '            email = $.email',
            '      capture E', '        source api', '          api Ledger', '          response items', '        key id', '        map', '          email = email',
            '        append Registered', '          when email', '            email = $.email',
            '      capture F', '        source api', '          api Api', '          pages 5', '        key id', '        map', '          email = email',
            '        append Registered', '          when email', '            email = $.email'];
        issues.push(...validateLines(services, { compilerDiagnostics: parse(services.join('\n')).diagnostics }));
        issues.push(...validateLines(['sink Store for readmodels', '  external Api', '    upsert', '  external Other']));
        for (const vector of vectors.cases.filter(vector => vector.diagnostics.some(diagnostic => /^PLAY033\d@/.test(diagnostic)))) {
            issues.push(...validateLines(vector.source));
        }
        // Timeline findings come from the compiler, which reads the whole document's order.
        const timelines = [
            ['module M', '  feature F', '    slice StateView View', '      projection P', '        from E', '    slice StateChange Write', '      event E'],
            ['module M', '  feature A', '    slice StateView ViewA', '      event EA', '      projection PA', '        from EB', '  feature B', '    slice StateView ViewB', '      event EB', '      projection PB', '        from EA'],
        ];
        issues.push(...timelines.flatMap(lines => validateLines(lines, { compilerDiagnostics: parse(lines.join('\n')).diagnostics })));
        const dependencies = [
            ['module A', '  depends on C', '  depends on C', '  depends on Nowhere', '  feature F', '    slice StateView V', '      projection P', '        from E', 'module B', '  feature G', '    slice StateChange W', '      event E', 'module C', '  depends on A'],
            ['module A', '  depends on Shared.F', 'module B', '  feature Shared', '    feature F', 'module C', '  feature Shared', '    feature F'],
        ];
        issues.push(...dependencies.flatMap(lines => validateLines(lines, { compilerDiagnostics: parse(lines.join('\n')).diagnostics })));
        const publicContracts = ['import Outside.Arrived from "other/store"', 'import Outside.Delivered from "another/store"', 'module Sales', '  feature Orders', '    slice StateChange Facts', '      event Changed', '      public event Published', '      public event Second'];
        const publicUses = [
            ['StateChange', 'command Send\n        produces Published'],
            ['Automation', 'reaction Receive\n        when Arrived\n          produces Published'],
            ['Translate', 'direction outbound'],
            ['Translate', 'direction outbound\n      reaction Send\n        when Published\n          produces Changed'],
            ['Translate', 'direction inbound\n      reaction Receive\n        when Changed\n          produces Arrived'],
            ['Translate', 'direction outbound\n      capture Data\n        append Published'],
            ['Translate', 'reaction Receive\n        when Arrived\n          produces Changed'],
            ['StateView', 'projection Publisher => Published\n        from Changed\n          id = $eventSourceId'],
            ['Translate', 'capture Feed\n        source events\n          from Arrived\n        key id'],
            ['Translate', 'direction inbound\n      capture Feed\n        source events\n        key id'],
        ];
        issues.push(...publicUses.flatMap(([kind, body]) => validateLines([...publicContracts, `    slice ${kind} Transfer`, ...(`      ${body}`).split('\n')])));
        issues.push(...validateLines(['module Billing', '  feature Invoices', '    slice StateView Lookup', '      readmodel Invoice', '        number String', '      query GetInvoice => Invoice optional', '        by number String', '      specification Rejection', '        when query GetInvoice', '          number = "A"', '        then error', '        then no result']));
        const literalOpener = ['module M', '  feature F', '    slice StateView S', '      readmodel Row', '        label String', '      event Recorded', '        label String', '      projection Project => Row', '        from Recorded', '          label = `\\${label}`'];
        issues.push(...validateLines(literalOpener, { compilerDiagnostics: parse(literalOpener.join('\n')).diagnostics }));
        const performedQuery = ['module M', '  feature F', '    slice StateView S', '      readmodel Row', '        name String', '      query Find => Row[]',
            '        by name String from $identity.userName', '        performer', '          file Queries/Find.cs'];
        issues.push(...validateLines(performedQuery));
        for (const code of [diagnosticCodes.describedCommandNotImplemented, diagnosticCodes.describedCommandWithoutProductions, diagnosticCodes.describedCommandCardinalityNotAdmitted, diagnosticCodes.commandHandlerRequiresAttachment,
            diagnosticCodes.projectionTemplateTargetNotText, diagnosticCodes.projectionTemplateInKey, diagnosticCodes.projectionTemplateInGraphMapping, diagnosticCodes.projectionTemplateInEveryBlock, diagnosticCodes.projectionTemplatePartNotAdmitted]) {
            issues.push(...validateLines(['module M'], { compilerDiagnostics: [{ code, severity: 'error', message: 'C# binding disposition', location: { line: 1, column: 1 } }] }));
        }
        issues.push(...validateLines(['import Invalid from " "', 'module M', '  feature F', '    slice Translate S', '      direction sideways', '      public event E from " "']));
        const eventSourceKeyOutsideEvents = ['module M', '  feature F', '    slice Translate Receive', '      capture Feed', '        source webhook', '          path /feed', '        key id is event source'];
        issues.push(...validateLines(eventSourceKeyOutsideEvents, { compilerDiagnostics: parse(eventSourceKeyOutsideEvents.join('\n')).diagnostics }));

        const repeatedPassive = ['module Billing', '  feature Invoices', '    slice StateChange Reserve', '      readmodel Reservation', '        passive', '        passive', '        number String'];
        issues.push(...validateLines(repeatedPassive, { compilerDiagnostics: parse(repeatedPassive.join('\n')).diagnostics }));
        const sinks = ['sink Reporting', 'sink Reports for readmodels', 'sink reports for readmodels', 'sink People for graphs', 'sink Unused for readmodels', 'sink Other for readmodels',
            'concept PersonId : Uuid', 'module M', '  feature F', '    slice StateView S',
            '      readmodel A', '        sink unused', '      readmodel B', '        sink People', '      readmodel C', '        passive', '        sink Reports',
            '      readmodel D', '        sink Reports', '        sink Other', '      readmodel E', '        sink Reports', '        sink Reports',
            '      graph G', '        sink Missing', '        node N', '          id PersonId key'];
        issues.push(...validateLines(sinks, { compilerDiagnostics: parse(sinks.join('\n')).diagnostics }));
        const secretProjection = ['concept ApiKey : String secret', 'module M', '  feature F', '    slice StateView S', '      readmodel Row', '        id String', '        token ApiKey', '      event Recorded', '        token ApiKey', '      projection Keys => Row', '        from Recorded'];
        issues.push(...validateLines(secretProjection, { compilerDiagnostics: parse(secretProjection.join('\n')).diagnostics }));
        const tagExpectation = ['module M', '  feature F', '    slice StateChange S', '      specification Tagged', '        given E', '          tag audit'];
        issues.push(...validateLines(tagExpectation, { compilerDiagnostics: parse(tagExpectation.join('\n')).diagnostics }));
        const visuals = ['module M', '  feature F', '    slice StateChange A', '      event Added', '        title String', '    slice StateView S',
            '      shows event Added', '      shows event Added', '      shows event Removed', '      shows command A',
            '      screen Review', '        image', '        image Screens/review.pdf'];
        issues.push(...validateLines(visuals, { compilerDiagnostics: parse(visuals.join('\n')).diagnostics }));
        issues.push(...validateLines(['projection P => R', '  from E', '    remove slots', '    count bySlot.$eventContent', '    clear slots.$eventContent.slot']));
        // Condition operands, lifecycles, graph query collects and query calendars share compiler diagnostics.
        const compilerVectors = (JSON.parse(readFileSync(new URL('../../../../Compiler/Conformance/diagnostics.json', import.meta.url), 'utf8')) as {
            cases: { source: string[]; files?: Record<string, string[]>; diagnostics: string[] }[];
        }).cases.filter(vector => vector.diagnostics.some(diagnostic => /^PLAY(?:01[68][12]|0195|024[578]|025[12]|0290|0326|044[234]|0450|0468|088[89]|094[23]|083[4-9]|084[0-9]|085[01]|114[4-7]|118[4-6]|119[3-9]|120[09]|1210|1237|126[0-4]|1275)@/.test(diagnostic)));
        for (const vector of compilerVectors) {
            if (vector.files === undefined) {
                issues.push(...validateLines(vector.source));
                continue;
            }
            const files = Object.entries(vector.files);
            const result = compileApplication(new Map(files.map(([path, lines]) => [path, lines.join('\n')])));
            for (const [path, lines] of files) {
                issues.push(...validateLines(lines, { path, compilerDiagnostics: result.diagnostics.filter(diagnostic => diagnostic.location.path === path) }));
            }
        }
        // Assembled compiler diagnostics must pass the editor gate without dropping an agents code.
        for (const [name, code] of Object.entries(diagnosticCodes).filter(([name]) => /agent/i.test(name))) {
            issues.push(...validateLines(['agents'], { compilerDiagnostics: [{ code, severity: 'error', message: name, location: { line: 1, column: 1 } }] }));
        }
    });

    beforeEach(() => {
        issues.push(...validateLines(readFileSync(new URL('../../../../Compiler/Conformance/action-subjects/source.play', import.meta.url), 'utf8').split('\n')));
    });

    it('should give every issue it reports a code', () => {
        issues.filter((issue) => !issue.code).should.be.empty;
    });

    it('should report each condition with the code the compiler reports it with', () => {
        const reported = new Set(issues.map((issue) => issue.code));
        // Keep the old constant in the exported API, but admitted v7 responses no longer emit it.
        const nativeOnly = [diagnosticCodes.invalidIntervalConstraintType, diagnosticCodes.intervalScopeIsEventSource];
        Object.values(diagnosticCodes).filter(code => code !== diagnosticCodes.unavailableResponseExecution && !nativeOnly.some(native => native === code))
            .forEach((code) => reported.has(code).should.equal(true, `Missing diagnostic ${code}`));
        reported.has(diagnosticCodes.unavailableResponseExecution).should.be.false;
    });
});
