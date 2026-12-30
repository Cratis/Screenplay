// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { ApplicationSyntax, FeatureSyntax } from '../Syntax/Structure';
import { ExternalSinkSyntax, ServiceHeaderSyntax, ServiceOperationIdempotency, ServiceOperationRole, ServiceOperationSyntax, ServiceProtocol, ServiceSyntax, SinkReplay } from '../Syntax/Services';
import { PropertySyntax } from '../Syntax/Declarations';
import { stringBodyPattern, unescapeString } from '../Text/StringLiteral';
import { pattern } from '../Text/patterns';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { locationOf, SourceLine } from './SourceLine';

// The ports of the C# ServiceParser and ExternalServiceValidator, kept in one module for the editor bundle.
export const serviceKeyword = 'service';

const serviceHeader = pattern('^service\\s+([A-Za-z_]\\w*)\\s+(http|grpc)$');
const operationLine = pattern('^operation\\s+([A-Za-z_]\\w*)\\s+(upsert|remove|read)\\s+(\\S.*)$');
const httpTarget = pattern('^(GET|POST|PUT|PATCH|DELETE)\\s+(/\\S*)$');
const grpcTarget = pattern('^[A-Za-z_]\\w*(?:\\.[A-Za-z_]\\w*)*/[A-Za-z_]\\w*$');
const headerLine = pattern(`^header\\s+([A-Za-z][\\w-]*)\\s+"(${stringBodyPattern})"$`);
const fieldLine = pattern('^(key|body)\\s+([A-Za-z_]\\w*)$');
const externalLine = pattern('^external\\s+([A-Za-z_]\\w*)$');
const operationReference = pattern('^(upsert|remove|read)\\s+([A-Za-z_]\\w*)$');
const replayLine = pattern('^replay\\s+(allowed|none)$');

const roleOf = (word: string): ServiceOperationRole => word === 'remove' ? 'Remove' : word === 'read' ? 'Read' : 'Upsert';

// 'service <Name> http|grpc' with its 'allow writes' and 'operation' lines.
export function parseServiceDeclaration(context: ParserContext, header: SourceLine): ServiceSyntax | undefined {
    const match = serviceHeader.exec(header.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidExternalService, `Invalid service declaration '${header.content}' - expected 'service <Name> http|grpc'`, locationOf(header));
        context.skipBlock(header.indent);
        return undefined;
    }
    const name = match[1];
    const protocol: ServiceProtocol = match[2] === 'grpc' ? 'Grpc' : 'Http';
    let allowsWrites = false;
    const operations: ServiceOperationSyntax[] = [];
    for (let line = context.peekChild(header.indent); line !== undefined; line = context.peekChild(header.indent)) {
        context.reader.takeSignificant();
        const keyword = firstWord(line.content);
        if (keyword === 'allow') {
            if (line.content === 'allow writes') {
                if (allowsWrites) context.warning(DiagnosticCodes.InvalidExternalService, `Service '${name}' repeats 'allow writes'; keep one line.`, locationOf(line));
                allowsWrites = true;
            } else context.error(DiagnosticCodes.InvalidExternalService, `Invalid line '${line.content}' in service '${name}' - expected 'allow writes'`, locationOf(line));
            context.skipBlock(line.indent);
        } else if (keyword === 'operation') {
            const operation = parseOperation(context, line, name, protocol);
            if (operation !== undefined) operations.push(operation);
        } else {
            context.error(DiagnosticCodes.InvalidExternalService, `Unexpected '${line.content}' in service '${name}' - expected 'allow writes' or 'operation'`, locationOf(line));
            context.skipBlock(line.indent);
        }
    }
    return { kind: 'ServiceSyntax', name, protocol, allowsWrites, operations, location: locationOf(header) };
}

function parseOperation(context: ParserContext, line: SourceLine, service: string, protocol: ServiceProtocol): ServiceOperationSyntax | undefined {
    const match = operationLine.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidExternalService, `Invalid operation '${line.content}' - expected 'operation <Name> upsert|remove|read <target>'`, locationOf(line));
        context.skipBlock(line.indent);
        return undefined;
    }
    const name = match[1];
    const target = match[3].trim();
    let method: string;
    let route: string | null = null;
    if (protocol === 'Http') {
        const http = httpTarget.exec(target);
        if (http === null) {
            context.error(DiagnosticCodes.InvalidExternalService, `Invalid HTTP target '${target}' in operation '${name}' of service '${service}' - expected '<GET|POST|PUT|PATCH|DELETE> /route/{key}'`, locationOf(line));
            context.skipBlock(line.indent);
            return undefined;
        }
        method = http[1];
        route = http[2];
    } else {
        if (!grpcTarget.test(target)) {
            context.error(DiagnosticCodes.InvalidExternalService, `Invalid gRPC target '${target}' in operation '${name}' of service '${service}' - expected 'package.Service/Method'`, locationOf(line));
            context.skipBlock(line.indent);
            return undefined;
        }
        method = target;
    }
    const headers: ServiceHeaderSyntax[] = [];
    let sendsBody = true;
    let keyField: string | null = null;
    let bodyField: string | null = null;
    let idempotency: ServiceOperationIdempotency = 'Unspecified';
    const role = roleOf(match[2]);
    const seen = new Set<string>();
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        context.skipBlock(child.indent);
        const keyword = firstWord(child.content);
        if (keyword === 'header' && protocol === 'Http') {
            const header = headerLine.exec(child.content);
            if (header !== null) headers.push({ kind: 'ServiceHeaderSyntax', name: header[1], value: unescapeString(header[2]), location: locationOf(child) });
            else context.error(DiagnosticCodes.InvalidExternalService, `Invalid header '${child.content}' - expected 'header <Name> "<value>"'`, locationOf(child));
        } else if (keyword === 'body' && protocol === 'Http') {
            if (child.content === 'body none' && !seen.has(keyword)) {
                seen.add(keyword);
                sendsBody = false;
            } else context.error(DiagnosticCodes.InvalidExternalService, `Invalid line '${child.content}' - an HTTP operation sends the read model unless it says 'body none'`, locationOf(child));
        } else if ((keyword === 'key' || keyword === 'body') && protocol === 'Grpc') {
            const field = fieldLine.exec(child.content);
            if (field === null || seen.has(keyword)) context.error(DiagnosticCodes.InvalidExternalService, `Invalid line '${child.content}' - expected one '${keyword} <field>'`, locationOf(child));
            else {
                seen.add(keyword);
                if (keyword === 'key') keyField = field[2];
                else bodyField = field[2];
            }
        } else if (child.content === 'idempotent' || child.content === 'not idempotent') {
            if (role === 'Read') context.error(DiagnosticCodes.InvalidExternalService, `Read operation '${name}' of service '${service}' says '${child.content}'; only an upsert or remove operation does, a read is inherently safe`, locationOf(child));
            else if (seen.has('idempotent')) context.error(DiagnosticCodes.InvalidExternalService, `Operation '${name}' of service '${service}' says its idempotency more than once`, locationOf(child));
            else {
                seen.add('idempotent');
                idempotency = child.content === 'idempotent' ? 'Idempotent' : 'NotIdempotent';
            }
        } else {
            context.error(DiagnosticCodes.InvalidExternalService, `Unexpected '${child.content}' in operation '${name}' of ${protocol === 'Http' ? 'an HTTP' : 'a gRPC'} service`, locationOf(child));
        }
    }
    return { kind: 'ServiceOperationSyntax', name, role, method, route, headers, sendsBody, keyField, bodyField, idempotency, location: locationOf(line) };
}

// The 'external <Service>' block under a sink declaration; undefined when the sink has none.
export function parseExternalSinkBlock(context: ParserContext, sink: SourceLine): ExternalSinkSyntax | undefined {
    let external: ExternalSinkSyntax | undefined;
    for (let line = context.peekChild(sink.indent); line !== undefined; line = context.peekChild(sink.indent)) {
        context.reader.takeSignificant();
        const match = externalLine.exec(line.content);
        if (match === null && firstWord(line.content) === 'external') {
            context.error(DiagnosticCodes.InvalidExternalSink, `Invalid line '${line.content}' - expected 'external <Service>'`, locationOf(line));
            context.skipBlock(line.indent);
        } else if (match === null) {
            context.error(DiagnosticCodes.InvalidSinkDeclaration, `Unexpected '${line.content}' under a sink - expected 'external <Service>'`, locationOf(line));
            context.skipBlock(line.indent);
        } else if (external !== undefined) {
            context.error(DiagnosticCodes.InvalidSinkDeclaration, 'A sink names one external service', locationOf(line));
            context.skipBlock(line.indent);
        } else external = parseExternalBlock(context, line, match[1]);
    }
    return external;
}

function parseExternalBlock(context: ParserContext, header: SourceLine, service: string): ExternalSinkSyntax {
    let upsert: string | null = null;
    let remove: string | null = null;
    let read: string | null = null;
    let replay: SinkReplay | null = null;
    const seen = new Set<string>();
    for (let line = context.peekChild(header.indent); line !== undefined; line = context.peekChild(header.indent)) {
        context.reader.takeSignificant();
        context.skipBlock(line.indent);
        const keyword = firstWord(line.content);
        if (keyword === 'upsert' || keyword === 'remove' || keyword === 'read') {
            const match = operationReference.exec(line.content);
            if (match === null) context.error(DiagnosticCodes.InvalidExternalSink, `Invalid line '${line.content}' - expected '${keyword} <Operation>'`, locationOf(line));
            else if (seen.has(keyword)) context.error(DiagnosticCodes.InvalidExternalSink, `External service '${service}' names '${keyword}' more than once`, locationOf(line));
            else {
                seen.add(keyword);
                if (keyword === 'upsert') upsert = match[2];
                else if (keyword === 'remove') remove = match[2];
                else read = match[2];
            }
        } else if (keyword === 'replay') {
            const match = replayLine.exec(line.content);
            if (match === null) context.error(DiagnosticCodes.InvalidExternalSink, `Invalid line '${line.content}' - expected 'replay allowed' or 'replay none'`, locationOf(line));
            else if (seen.has(keyword)) context.error(DiagnosticCodes.InvalidExternalSink, `External service '${service}' names 'replay' more than once`, locationOf(line));
            else {
                seen.add(keyword);
                replay = match[1] === 'none' ? 'None' : 'Allowed';
            }
        } else {
            context.error(DiagnosticCodes.InvalidExternalSink, `Unexpected '${line.content}' under 'external ${service}' - expected upsert, remove, read or replay`, locationOf(line));
        }
    }
    return { kind: 'ExternalSinkSyntax', service, upsert, remove, read, replay, location: locationOf(header) };
}

const roleWord = (role: ServiceOperationRole): string => role.toLowerCase();

function validateOperations(service: ServiceSyntax, context: ParserContext): void {
    const names = new Set<string>();
    for (const operation of service.operations) {
        if (names.has(operation.name.toLowerCase())) context.error(DiagnosticCodes.DuplicateExternalService, `Service '${service.name}' declares operation '${operation.name}' more than once`, operation.location);
        names.add(operation.name.toLowerCase());
        if (service.protocol === 'Http') {
            if (operation.route !== null && !operation.route.includes('{key}')) context.error(DiagnosticCodes.InvalidExternalService, `Operation '${operation.name}' of service '${service.name}' needs a '{key}' placeholder in its route '${operation.route}'`, operation.location);
            if (operation.role === 'Read' && operation.method !== 'GET') context.error(DiagnosticCodes.InvalidExternalService, `Read operation '${operation.name}' of service '${service.name}' must use GET`, operation.location);
            if (operation.role === 'Remove' && operation.method !== 'DELETE' && operation.method !== 'POST') context.error(DiagnosticCodes.InvalidExternalService, `Remove operation '${operation.name}' of service '${service.name}' must use DELETE or POST`, operation.location);
            if (operation.role === 'Upsert' && (operation.method === 'GET' || operation.method === 'DELETE')) context.error(DiagnosticCodes.InvalidExternalService, `Upsert operation '${operation.name}' of service '${service.name}' must use PUT, POST or PATCH`, operation.location);
        } else {
            if (operation.keyField === null) context.error(DiagnosticCodes.InvalidExternalService, `${operation.role} operation '${operation.name}' of gRPC service '${service.name}' must name its request field with 'key <field>'`, operation.location);
            if (operation.role !== 'Read' && operation.idempotency === 'Unspecified') context.error(DiagnosticCodes.GrpcWriteOperationNeedsIdempotency, `${operation.role} operation '${operation.name}' of gRPC service '${service.name}' must say 'idempotent' or 'not idempotent'; gRPC has no verb to derive it from`, operation.location);
        }
    }
}

// Holds the stated replay of a sink to what its write operations allow: the stated policy only narrows.
function checkReplay(sinkName: string, external: ExternalSinkSyntax, service: ServiceSyntax, context: ParserContext): void {
    const lower = (value: string | null): string | null => value === null ? null : value.toLowerCase();
    const writes = service.operations.filter(operation =>
        (operation.role === 'Upsert' && operation.name.toLowerCase() === lower(external.upsert)) ||
        (operation.role === 'Remove' && operation.name.toLowerCase() === lower(external.remove)));
    const repeatable = writes.filter(operation => !isIdempotent(service.protocol, operation));
    if (repeatable.length === 0) return;
    const names = repeatable.map(operation => `'${operation.name}'`).join(', ');
    if (external.replay === 'Allowed') context.error(DiagnosticCodes.SinkReplayOverNonIdempotentWrite, `Sink '${sinkName}' says 'replay allowed', but write operation ${names} of service '${service.name}' is not idempotent; mark it 'idempotent' if the service honors the idempotency key, or say 'replay none'`, external.location);
    else if (external.replay === null) context.information(DiagnosticCodes.NonIdempotentWriteReplayUnstated, `Sink '${sinkName}' states no replay and write operation ${names} of service '${service.name}' is not idempotent, so its observer is not replayable`, external.location);
}

// Whether an operation is effectively idempotent: as stated, otherwise by its HTTP verb (RFC 9110); an unstated gRPC operation is not.
export function isIdempotent(protocol: ServiceProtocol, operation: ServiceOperationSyntax): boolean {
    if (operation.idempotency === 'Idempotent') return true;
    if (operation.idempotency === 'NotIdempotent') return false;
    return protocol === 'Http' && ['GET', 'PUT', 'DELETE', 'HEAD', 'OPTIONS'].includes(operation.method);
}

function checkOperation(name: string | null, role: ServiceOperationRole, sinkName: string, service: ServiceSyntax, location: SourceLocation, context: ParserContext): void {
    if (name === null) return;
    const operation = service.operations.find(candidate => candidate.name.toLowerCase() === name.toLowerCase());
    if (operation === undefined) context.error(DiagnosticCodes.UnknownServiceOperation, `Sink '${sinkName}' names operation '${name}', which service '${service.name}' does not declare`, location);
    else if (operation.role !== role) context.error(DiagnosticCodes.ServiceOperationRoleMismatch, `Sink '${sinkName}' uses operation '${name}' as '${roleWord(role)}', but it is declared '${roleWord(operation.role)}'`, location);
}

// Holds the external services and the sinks that store read models in them to the rules of an external store
// (PLAY1277-PLAY1288), mirroring the C# ExternalServiceValidator.
export function validateExternalServices(application: ApplicationSyntax, context: ParserContext): void {
    const services = new Map<string, ServiceSyntax>();
    for (const service of application.services ?? []) {
        if (services.has(service.name.toLowerCase())) {
            context.error(DiagnosticCodes.DuplicateExternalService, `External service '${service.name}' is declared more than once`, service.location);
            continue;
        }
        services.set(service.name.toLowerCase(), service);
        validateOperations(service, context);
    }
    const used = new Set<string>();
    const polled = new Set<string>();
    const sinks = new Map<string, import('../Syntax/Sinks').SinkSyntax>();
    for (const sink of application.sinks ?? []) {
        if (!sinks.has(sink.name)) sinks.set(sink.name, sink);
        const external = sink.external;
        if (external === undefined || external === null) continue;
        if (sink.stores === 'Graphs') {
            context.error(DiagnosticCodes.ExternalSinkNotForReadModels, `Sink '${sink.name}' is declared 'for graphs'; only read models can be stored in an external service`, external.location);
            continue;
        }
        if (external.upsert === null) context.error(DiagnosticCodes.InvalidExternalSink, `Sink '${sink.name}' names no 'upsert' operation`, external.location);
        if (external.read === null) context.error(DiagnosticCodes.InvalidExternalSink, `Sink '${sink.name}' names no 'read' operation; the external service is the storage, so previous state is read back from it`, external.location);
        const service = services.get(external.service.toLowerCase());
        if (service === undefined) {
            context.error(DiagnosticCodes.UnknownExternalService, `Sink '${sink.name}' names unknown external service '${external.service}' - declare it with 'service ${external.service} http|grpc'`, external.location);
            continue;
        }
        used.add(service.name.toLowerCase());
        if (!service.allowsWrites) context.error(DiagnosticCodes.ExternalServiceWritesNotAllowed, `Sink '${sink.name}' writes to external service '${service.name}', which does not say 'allow writes'`, external.location);
        checkOperation(external.upsert, 'Upsert', sink.name, service, external.location, context);
        checkOperation(external.remove, 'Remove', sink.name, service, external.location, context);
        checkOperation(external.read, 'Read', sink.name, service, external.location, context);
        checkReplay(sink.name, external, service, context);
    }
    const personal = new Set(application.concepts.filter(concept => concept.attributes.some(attribute => attribute.name === 'pii' || attribute.name === 'sensitive')).map(concept => concept.name));
    const carries = (properties: readonly PropertySyntax[], visited = new Set<string>()): boolean => properties.some(property => {
        const name = property.type.name;
        if (personal.has(name)) return true;
        const type = application.types.find(candidate => candidate.name === name);
        return type !== undefined && !visited.has(name) && (visited.add(name), carries(type.properties, visited));
    });
    const visit = (list: readonly FeatureSyntax[]): void => list.forEach(feature => {
        visit(feature.features);
        for (const slice of feature.slices) {
            for (const readModel of slice.readModels) {
                const sink = readModel.sink === undefined ? undefined : sinks.get(readModel.sink);
                const external = sink?.external;
                if (sink === undefined || external === undefined || external === null) continue;
                if (carries(readModel.properties)) context.error(DiagnosticCodes.ExternalSinkComplianceReadModel, `Read model '${readModel.name}' holds personal or secret data and cannot be stored in external service '${external.service}' through sink '${sink.name}'`, readModel.location);
                if (external.remove === null) {
                    for (const projection of slice.projections.filter(candidate => candidate.readModel === readModel.name)) {
                        for (const block of projection.blocks.filter(candidate => candidate.kind === 'RemoveWithSyntax' || candidate.kind === 'RemoveViaJoinSyntax')) {
                            context.error(DiagnosticCodes.ExternalSinkRemovalRefused, `Projection '${projection.name}' removes '${readModel.name}' instances, but sink '${sink.name}' names no 'remove' operation on external service '${external.service}'`, block.location);
                        }
                    }
                }
            }
            for (const capture of slice.captures) {
                const api = capture.source?.settings.find(setting => setting.name === 'api');
                const service = api === undefined ? undefined : services.get(api.value.toLowerCase());
                if (api === undefined || service === undefined) continue;
                polled.add(service.name.toLowerCase());
                if (service.allowsWrites && used.has(service.name.toLowerCase())) {
                    context.information(DiagnosticCodes.ServiceCapturedAndWritten, `Capture '${capture.name}' polls external service '${service.name}', which a sink also writes; a change can return as an event`, api.location);
                }
            }
        }
    });
    application.modules.forEach(module => visit(module.features));
    for (const service of services.values()) {
        if (!used.has(service.name.toLowerCase()) && !polled.has(service.name.toLowerCase())) context.warning(DiagnosticCodes.UnusedExternalService, `External service '${service.name}' is not used`, service.location);
    }
}
