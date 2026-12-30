// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { parse } from '../ScreenplayCompiler';
import { toSyntaxJson } from '../Syntax/SyntaxJson';

const service = (lines: readonly string[], extra: readonly string[] = []) => [
    'service Api http', '  allow writes', ...extra, '  operation Put upsert PUT /rows/{key}', ...lines, '  operation Get read GET /rows/{key}',
    'sink Store for readmodels', '  external Api', '    upsert Put', '    read Get', '    replay none',
    'module M', '  feature F', '    slice StateView S', '      readmodel Row', '        sink Store', '        id String', ''
].join('\n');
const capture = (settings: readonly string[], protocol = 'http', kind = 'api') => [
    `service Api ${protocol}`, 'module M', '  feature F', '    slice Translate S', '      capture C', `        source ${kind}`, '          api Api', '          route /rows', '          poll 5m',
    ...settings.map(setting => `          ${setting}`), '        key id', '        map', '          name = name', '        append Synced', '          when name', '            name = $.name',
    '      event Synced', '        name String', ''
].join('\n');
const codes = (source: string) => parse(source).diagnostics.filter(diagnostic => diagnostic.severity !== 'information').map(diagnostic => diagnostic.code);

describe('when parsing service secrets and managed identity', () => {
    it('should read a header and a body value that come from stored secrets', () => {
        const put = parse(service(['    header X-Key secret "api-key"', '    header X-Tenant "acme"', '    body token secret "row-{key}-token"'])).value.services![0].operations[0];
        put.headers.map(header => `${header.name}=${header.value}|${header.secret}`).should.deep.equal(['X-Key=|api-key', 'X-Tenant=acme|null']);
        put.bodySecrets!.map(secret => `${secret.property}=${secret.secret}`).should.deep.equal(['token=row-{key}-token']);
        put.sendsBody.should.equal(true);
    });

    it('should read a managed identity with and without a client', () => {
        parse(service([], ['  managed identity scope "api://x/.default" client "abc"'])).value.services![0].managedIdentity!.should.include({ scope: 'api://x/.default', clientId: 'abc' });
        parse(service([], ['  managed identity scope "api://x/.default"'])).value.services![0].managedIdentity!.should.include({ clientId: null });
    });

    it('should write none of the new members for a service that has none', () => {
        const json = toSyntaxJson(parse(service(['    header X-Tenant "acme"'])).value) as { services: { managedIdentity?: unknown; operations: { bodySecrets?: unknown; headers: { secret?: unknown }[] }[] }[] };
        Object.hasOwn(json.services[0], 'managedIdentity').should.equal(false);
        Object.hasOwn(json.services[0].operations[0], 'bodySecrets').should.equal(false);
        Object.hasOwn(json.services[0].operations[0].headers[0], 'secret').should.equal(false);
    });

    it('should write the stored secret names when there are some', () => {
        const json = toSyntaxJson(parse(service(['    header X-Key secret "api-key"', '    body token secret "t"'], ['  managed identity scope "s"'])).value) as { services: { managedIdentity: { scope: string }; operations: { bodySecrets: { secret: string }[]; headers: { secret: string }[] }[] }[] };
        json.services[0].managedIdentity.scope.should.equal('s');
        json.services[0].operations[0].headers[0].secret.should.equal('api-key');
        json.services[0].operations[0].bodySecrets[0].secret.should.equal('t');
    });

    it('should accept stored secrets and a managed identity', () => {
        codes(service(['    header X-Key secret "api-key"', '    body token secret "row-{key}-token"'], ['  managed identity scope "s" client "c"'])).should.deep.equal([]);
    });

    it('should retire an environment value instead of failing to parse it', () => {
        parse(service(['    header X-Key "{env:ROWS_KEY}"'])).diagnostics.map(diagnostic => diagnostic.code).should.deep.equal(['PLAY1293']);
        codes(service(['    header X-Key secret "{env:ROWS_KEY}"'])).should.deep.equal(['PLAY1293']);
        codes(service([]).replace('PUT /rows/{key}', 'PUT /rows/{key}/{env:T}')).should.deep.equal(['PLAY1293']);
    });

    it('should point a retired environment value at its replacements', () => {
        parse(service(['    header X-Key "{env:ROWS_KEY}"'])).diagnostics[0].message.should.include('fixed value or a stored secret');
    });

    it('should refuse empty and malformed stored secret names', () => {
        codes(service(['    header X-Key secret ""'])).should.deep.equal(['PLAY1294']);
        codes(service(['    header X-Key secret "my secret"'])).should.deep.equal(['PLAY1294']);
    });

    it('should refuse a misused key placeholder', () => {
        for (const name of ['row-{id}', 'row-{key', 'row-}', '{key}-{key}']) codes(service([`    body token secret "${name}"`])).should.deep.equal(['PLAY1295']);
    });

    it('should accept the key placeholder anywhere in the name', () => {
        codes(service(['    header X-Key secret "{key}/token"'])).should.deep.equal([]);
    });

    it('should refuse an empty managed identity scope and client', () => {
        codes(service([], ['  managed identity scope ""'])).should.deep.equal(['PLAY1277']);
        codes(service([], ['  managed identity scope "s" client ""'])).should.deep.equal(['PLAY1277']);
    });

    it('should refuse a second or malformed managed identity', () => {
        codes(service([], ['  managed identity scope "a"', '  managed identity scope "b"', '  managed identity'])).should.deep.equal(['PLAY1277', 'PLAY1277']);
    });

    it('should refuse a body secret that cannot be sent and a repeated body property', () => {
        codes(service(['    body none', '    body token secret "t"'])).should.deep.equal(['PLAY1277']);
        codes(service(['    body token secret "a"', '    body token secret "b"'])).should.deep.equal(['PLAY1277']);
    });
});

describe('when parsing capture api settings', () => {
    it('should accept a wrapped paged list', () => {
        codes(capture(['response data.items', 'paging url paging.next', 'pages 20'])).should.deep.equal([]);
        codes(capture(['paging token meta.cursor as after'])).should.deep.equal([]);
        codes(capture(['paging link', 'pages 3'])).should.deep.equal([]);
    });

    it('should keep the settings verbatim in the syntax tree', () => {
        parse(capture(['response data.items', 'paging link'])).value.modules[0].features[0].slices[0].captures[0].source!.settings.map(setting => `${setting.name} ${setting.value}`)
            .should.deep.equal(['api Api', 'route /rows', 'poll 5m', 'response data.items', 'paging link']);
    });

    it('should refuse a token without its parameter', () => {
        const diagnostic = parse(capture(['paging token meta.cursor'])).diagnostics.find(candidate => candidate.code === 'PLAY1297')!;
        diagnostic.message.should.include('as <parameter>');
    });

    it('should refuse malformed paging', () => {
        for (const paging of ['paging', 'paging next', 'paging url', 'paging link extra', 'paging token a.b as', 'paging url a b', 'paging url $.a']) codes(capture([paging])).should.deep.equal(['PLAY1297']);
    });

    it('should refuse a page limit that is not a positive whole number', () => {
        for (const pages of ['pages 0', 'pages -1', 'pages many', 'pages 2.5', 'pages 99999999999', 'pages']) codes(capture(['paging link', pages])).should.deep.equal(['PLAY1298']);
    });

    it('should refuse a response that is not a dotted path', () => {
        for (const response of ['response', 'response $.data', 'response data..items', 'response data.items extra']) codes(capture([response])).should.deep.equal(['PLAY1296']);
    });

    it('should refuse repeated settings', () => {
        codes(capture(['response a', 'response b'])).should.deep.equal(['PLAY1296']);
        codes(capture(['paging link', 'paging link'])).should.deep.equal(['PLAY1297']);
        codes(capture(['paging link', 'pages 1', 'pages 2'])).should.deep.equal(['PLAY1298']);
    });

    it('should warn about a page limit without paging', () => {
        const diagnostic = parse(capture(['pages 5'])).diagnostics.find(candidate => candidate.code === 'PLAY1300')!;
        diagnostic.severity.should.equal('warning');
    });

    it('should refuse the settings over a gRPC service and on another source', () => {
        codes(capture(['response items', 'paging link'], 'grpc')).should.deep.equal(['PLAY1299', 'PLAY1299']);
        codes(capture(['response items'], 'http', 'webhook')).should.deep.equal(['PLAY1299']);
    });
});
