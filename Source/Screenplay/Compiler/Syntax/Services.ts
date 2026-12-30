// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { SyntaxNode } from './SyntaxNode';

// The wire protocol of an external service.
export type ServiceProtocol = 'Http' | 'Grpc';

// The part a service operation plays when its service stores a read model.
export type ServiceOperationRole = 'Upsert' | 'Remove' | 'Read';

// What an operation says about repeating a write: nothing, 'idempotent' or 'not idempotent'.
export type ServiceOperationIdempotency = 'Unspecified' | 'Idempotent' | 'NotIdempotent';

// What replaying an observer that writes to an external service does.
export type SinkReplay = 'Allowed' | 'None';

// 'header <Name> "<value>"' under an HTTP operation.
export interface ServiceHeaderSyntax extends SyntaxNode {
    readonly kind: 'ServiceHeaderSyntax';
    readonly name: string;
    readonly value: string;
}

// 'operation <Name> upsert|remove|read <target>' under a service. HTTP operations carry a verb and a route, gRPC
// operations a 'package.Service/Method' and the request fields for the key and the read model.
export interface ServiceOperationSyntax extends SyntaxNode {
    readonly kind: 'ServiceOperationSyntax';
    readonly name: string;
    readonly role: ServiceOperationRole;
    readonly method: string;
    readonly route: string | null;
    readonly headers: readonly ServiceHeaderSyntax[];
    readonly sendsBody: boolean;
    readonly keyField: string | null;
    readonly bodyField: string | null;
    readonly idempotency: ServiceOperationIdempotency;
}

// 'service <Name> http|grpc' - an external service that stores read models for a sink. Realization metadata,
// never executable; names are unique ignoring case.
export interface ServiceSyntax extends SyntaxNode {
    readonly kind: 'ServiceSyntax';
    readonly name: string;
    readonly protocol: ServiceProtocol;
    readonly allowsWrites: boolean;
    readonly operations: readonly ServiceOperationSyntax[];
}

// The 'external <Service>' block of a sink: the service that stores the sink's read models and the operations it uses.
export interface ExternalSinkSyntax extends SyntaxNode {
    readonly kind: 'ExternalSinkSyntax';
    readonly service: string;
    readonly upsert: string | null;
    readonly remove: string | null;
    readonly read: string | null;
    readonly replay: SinkReplay | null;
}
