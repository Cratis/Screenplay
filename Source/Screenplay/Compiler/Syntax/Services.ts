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

// 'header <Name> "<value>"' or 'header <Name> secret "<name>"' under an HTTP operation. The value is empty when it
// comes from a stored secret, whose name may hold '{key}' for one secret per instance.
export interface ServiceHeaderSyntax extends SyntaxNode {
    readonly kind: 'ServiceHeaderSyntax';
    readonly name: string;
    readonly value: string;
    readonly secret?: string | null;
}

// 'body <property> secret "<name>"' under an HTTP operation: a body property whose value comes from a stored secret.
export interface ServiceBodySecretSyntax extends SyntaxNode {
    readonly kind: 'ServiceBodySecretSyntax';
    readonly property: string;
    readonly secret: string;
}

// 'managed identity scope "<scope>" [client "<id>"]' under a service: calls are authorized with the identity of the
// platform that runs Chronicle, so no secret is stored.
export interface ServiceManagedIdentitySyntax extends SyntaxNode {
    readonly kind: 'ServiceManagedIdentitySyntax';
    readonly scope: string;
    readonly clientId: string | null;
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
    readonly bodySecrets?: readonly ServiceBodySecretSyntax[];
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
    readonly managedIdentity?: ServiceManagedIdentitySyntax | null;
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
