// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { parse } from '../ScreenplayCompiler';
import { isIdempotent } from '../Parsing/Services';
import { toSyntaxJson } from '../Syntax/SyntaxJson';

const http = [
    'service CustomersApi http',
    '  allow writes',
    '  operation PutCustomer upsert PUT /customers/{key}',
    '    header X-Tenant "acme"',
    '  operation DeleteCustomer remove DELETE /customers/{key}',
    '  operation GetCustomer read GET /customers/{key}',
    '    body none',
    ''
].join('\n');
const grpc = [
    'service Ledger grpc',
    '  allow writes',
    '  operation PutAccount upsert ledger.Accounts/Put',
    '    key accountId',
    '    body account',
    '    idempotent',
    '  operation DeleteAccount remove ledger.Accounts/Delete',
    '    key accountId',
    '    not idempotent',
    '  operation GetAccount read ledger.Accounts/Get',
    '    key accountId',
    ''
].join('\n');
const sink = [
    'sink Customers for readmodels',
    '  external CustomersApi',
    '    upsert PutCustomer',
    '    remove DeleteCustomer',
    '    read GetCustomer',
    '    replay allowed',
    ''
].join('\n');
const module = [
    'module Crm',
    '  feature Customers',
    '    slice StateView CustomerList',
    '      event CustomerRegistered',
    '        name String',
    '      event CustomerRemoved',
    '      readmodel Customer',
    '        sink Customers',
    '        id String key',
    '        name String',
    '      projection BuildCustomer => Customer',
    '        from CustomerRegistered',
    '          id = $eventSourceId',
    '          name = name',
    '        remove with CustomerRemoved',
    ''
].join('\n');
const codes = (source: string) => parse(source).diagnostics.filter(diagnostic => diagnostic.severity !== 'information').map(diagnostic => diagnostic.code);
const replace = (find: string, with_: string) => (http + sink + module).replace(find, with_);

describe('when parsing external services', () => {
    it('should read the protocol, write permission and operations of a service', () => {
        const service = parse(http).value.services![0];
        `${service.name}:${service.protocol}:${service.allowsWrites}`.should.equal('CustomersApi:Http:true');
        service.operations.map(operation => `${operation.name}:${operation.role}`).should.deep.equal(['PutCustomer:Upsert', 'DeleteCustomer:Remove', 'GetCustomer:Read']);
    });

    it('should read the verb, route, header and body of an http operation', () => {
        const [put, , get] = parse(http).value.services![0].operations;
        `${put.method} ${put.route} ${put.headers[0].name}=${put.headers[0].value} ${put.sendsBody}`.should.equal('PUT /customers/{key} X-Tenant=acme true');
        get.sendsBody.should.equal(false);
    });

    it('should read the method and fields of a grpc operation', () => {
        const put = parse(grpc).value.services![0].operations[0];
        `${put.method} ${put.route} ${put.keyField} ${put.bodyField}`.should.equal('ledger.Accounts/Put null accountId account');
    });

    it('should read what a write operation states about idempotency', () => {
        parse(grpc).value.services![0].operations.map(operation => operation.idempotency).should.deep.equal(['Idempotent', 'NotIdempotent', 'Unspecified']);
    });

    it('should leave an http operation that does not say unspecified', () => {
        parse(http).value.services![0].operations.every(operation => operation.idempotency === 'Unspecified').should.equal(true);
    });

    it('should write the idempotency of an operation to syntax json', () => {
        (toSyntaxJson(parse(grpc).value) as { services: { operations: { idempotency: string }[] }[] }).services[0].operations[0].idempotency.should.equal('Idempotent');
    });

    it('should resolve the effective idempotency from the verb and the statement', () => {
        const operation = (method: string, idempotency: 'Unspecified' | 'Idempotent' | 'NotIdempotent') => ({ method, idempotency }) as Parameters<typeof isIdempotent>[1];
        ['GET', 'PUT', 'DELETE'].every(verb => isIdempotent('Http', operation(verb, 'Unspecified'))).should.equal(true);
        ['POST', 'PATCH'].some(verb => isIdempotent('Http', operation(verb, 'Unspecified'))).should.equal(false);
        isIdempotent('Http', operation('POST', 'Idempotent')).should.equal(true);
        isIdempotent('Http', operation('PUT', 'NotIdempotent')).should.equal(false);
        isIdempotent('Grpc', operation('p.S/M', 'Unspecified')).should.equal(false);
    });

    it('should report a grpc write operation that does not say whether it is idempotent', () => {
        codes(grpc.replace('    idempotent\n', '').replace('    not idempotent\n', '')).should.include('PLAY1290');
    });

    it('should not ask a grpc read operation to say', () => {
        codes(grpc).should.not.include('PLAY1290');
    });

    it('should refuse an idempotency line on a read operation and a repeated one', () => {
        codes('service Api http\n  operation Get read GET /c/{key}\n    idempotent').should.include('PLAY1277');
        codes('service Api http\n  operation Put upsert PUT /c/{key}\n    idempotent\n    not idempotent').should.include('PLAY1277');
    });

    it('should refuse replay allowed over a write that is not idempotent', () => {
        codes(replace('upsert PUT', 'upsert POST')).should.include('PLAY1291');
        codes(replace('remove DELETE', 'remove POST')).should.include('PLAY1291');
        codes(replace('operation PutCustomer upsert PUT /customers/{key}\n', 'operation PutCustomer upsert PUT /customers/{key}\n    not idempotent\n')).should.include('PLAY1291');
    });

    it('should accept replay allowed over a post upsert that says idempotent and replay none over any write', () => {
        codes(replace('operation PutCustomer upsert PUT /customers/{key}\n', 'operation PutCustomer upsert POST /customers/{key}\n    idempotent\n')).should.deep.equal([]);
        codes(replace('upsert PUT', 'upsert POST').replace('replay allowed', 'replay none')).should.deep.equal([]);
    });

    it('should report information when replay is left out over a write that is not idempotent', () => {
        const diagnostics = parse(replace('upsert PUT', 'upsert POST').replace('    replay allowed\n', '')).diagnostics.filter(diagnostic => diagnostic.code === 'PLAY1292');
        diagnostics.map(diagnostic => diagnostic.severity).should.deep.equal(['information']);
    });

    it('should accept a sink that states no replay over idempotent writes', () => {
        parse(replace('    replay allowed\n', '')).diagnostics.filter(diagnostic => diagnostic.code === 'PLAY1292' || diagnostic.code === 'PLAY1279').should.deep.equal([]);
    });

    it('should read the external block of a sink', () => {
        const external = parse(http + sink).value.sinks![0].external!;
        `${external.service} ${external.upsert} ${external.remove} ${external.read} ${external.replay}`.should.equal('CustomersApi PutCustomer DeleteCustomer GetCustomer Allowed');
    });

    it('should read replay none', () => {
        parse('sink S for readmodels\n  external Api\n    replay none').value.sinks![0].external!.replay!.should.equal('None');
    });

    it('should omit services and the external block when there are none', () => {
        Object.hasOwn(toSyntaxJson(parse('sink S for readmodels').value) as object, 'services').should.equal(false);
        Object.hasOwn((toSyntaxJson(parse('sink S for readmodels').value) as { sinks: object[] }).sinks[0], 'external').should.equal(false);
    });

    it('should write the external block to syntax json', () => {
        (toSyntaxJson(parse(http + sink).value) as { sinks: { external: { replay: string } }[] }).sinks[0].external.replay.should.equal('Allowed');
    });

    it.each([['service'], ['service Api'], ['service Api rest'], ['service 1Api http'], ['service Api http\n  allow reads'], ['service Api http\n  operation Put upsert PUT customers'],
        ['service Api grpc\n  operation Put upsert PUT /customers/{key}'], ['service Api http\n  operation Put upsert PUT /customers/{key}\n    key id'],
        ['service Api grpc\n  operation Put upsert pkg.Rows/Put'], ['service Api grpc\n  operation Put upsert pkg.Rows/Put\n    body row']])('should report a malformed service (%s)', source => {
        codes(source).should.include('PLAY1277');
    });

    it.each([['sink S for readmodels\n  external'], ['sink S for readmodels\n  external Api\n    upsert'], ['sink S for readmodels\n  external Api\n    replay sometimes'],
        ['sink S for readmodels\n  external Api\n    upsert A\n    upsert B']])('should report a malformed external block (%s)', source => {
        codes(source).should.include('PLAY1279');
    });

    it.each([
        ['an unrecognised service line', 'service Api http\n  timeout 5'],
        ['an operation without a role', 'service Api http\n  operation Put'],
        ['a malformed header', 'service Api http\n  operation Put upsert PUT /c/{key}\n    header X-Tenant acme'],
        ['a body line that is not "body none"', 'service Api http\n  operation Put upsert PUT /c/{key}\n    body row'],
        ['a repeated body none', 'service Api http\n  operation Get read GET /c/{key}\n    body none\n    body none'],
        ['a malformed grpc field', 'service Api grpc\n  operation Put upsert pkg.Rows/Put\n    key'],
        ['a repeated grpc key', 'service Api grpc\n  operation Put upsert pkg.Rows/Put\n    key a\n    key b'],
        ['an unknown operation line', 'service Api http\n  operation Put upsert PUT /c/{key}\n    retries 3'],
        ['a header on a grpc operation', 'service Api grpc\n  operation Put upsert pkg.Rows/Put\n    key a\n    header X "y"'],
        ['a read that is not a GET', 'service Api http\n  operation Get read POST /c/{key}'],
        ['a remove that is neither DELETE nor POST', 'service Api http\n  operation Del remove PUT /c/{key}'],
        ['an upsert that is a GET', 'service Api http\n  operation Put upsert GET /c/{key}'],
        ['an upsert that is a DELETE', 'service Api http\n  operation Put upsert DELETE /c/{key}']
    ])('should report %s', (_, source) => {
        codes(source).should.include('PLAY1277');
    });

    it('should accept a remove that is a POST', () => {
        codes('service Api http\n  allow writes\n  operation Del remove POST /c/{key}').should.not.include('PLAY1277');
    });

    it('should warn about a repeated allow writes', () => {
        parse('service Api http\n  allow writes\n  allow writes').diagnostics.filter(d => d.code === 'PLAY1277').map(d => d.severity).should.deep.equal(['warning']);
    });

    it('should report a second external service under one sink', () => {
        codes('sink S for readmodels\n  external A\n    replay none\n  external B\n    replay none').should.include('PLAY0931');
    });

    it('should report a repeated replay line and an unexpected line in an external block', () => {
        codes('sink S for readmodels\n  external A\n    replay none\n    replay allowed').should.include('PLAY1279');
        codes('sink S for readmodels\n  external A\n    timeout 5').should.include('PLAY1279');
    });

    it('should report a line under a sink that is not external', () => {
        codes('sink Reporting for readmodels\n  database "x"').should.include('PLAY0931');
    });

    it('should accept a read model stored in an external service', () => {
        codes(http + sink + module).should.deep.equal([]);
    });

    it.each([
        ['a service declared twice', http + sink + module + 'service customersapi http\n  allow writes\n', 'PLAY1278'],
        ['an operation declared twice', replace('operation DeleteCustomer remove', 'operation PutCustomer remove'), 'PLAY1278'],
        ['a route without the key', replace('PUT /customers/{key}', 'PUT /customers'), 'PLAY1277'],
        ['no read operation', replace('    read GetCustomer\n', ''), 'PLAY1279'],
        ['no upsert operation', replace('    upsert PutCustomer\n', ''), 'PLAY1279'],
        ['an unknown service', replace('external CustomersApi', 'external Missing'), 'PLAY1280'],
        ['an unknown operation', replace('    upsert PutCustomer', '    upsert Missing'), 'PLAY1281'],
        ['an operation of another role', replace('    upsert PutCustomer', '    upsert GetCustomer'), 'PLAY1282'],
        ['no write permission', replace('  allow writes\n', ''), 'PLAY1283'],
        ['a graph sink', replace('sink Customers for readmodels', 'sink Customers for graphs'), 'PLAY1284'],
        ['a removal without a remove operation', replace('    remove DeleteCustomer\n', ''), 'PLAY1286']
    ])('should refuse %s', (_, source, code) => {
        codes(source).should.include(code);
    });

    it('should refuse a read model with a personal property', () => {
        codes('concept Email : String pii\n' + replace('id String key\n        name String', 'id String key\n        name Email')).should.include('PLAY1285');
    });

    it('should warn about a service nothing uses', () => {
        codes(http + sink + module + 'service Unused http\n  allow writes\n').should.deep.equal(['PLAY1288']);
    });

    it('should report a service that is both captured and written', () => {
        const capture = [
            'module Sync',
            '  feature Import',
            '    slice Translate PullCustomers',
            '      capture PullCustomers',
            '        source api',
            '          api CustomersApi',
            '          route /customers',
            '          poll 5m',
            '        key id',
            '        map',
            '          name = name',
            '        append CustomerSynced',
            '          when name',
            '            name = $.name',
            '      event CustomerSynced',
            '        name String',
            ''
        ].join('\n');
        parse(http + sink + module + capture).diagnostics.filter(diagnostic => diagnostic.code === 'PLAY1287').map(diagnostic => diagnostic.severity).should.deep.equal(['information']);
    });
});
