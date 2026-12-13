// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/** A repair refusal identified by kind, not by provider or server message text. */
export class RepairFailure extends Error {
    readonly kind: string;

    constructor(kind: string, message: string) {
        super(message);
        this.name = 'RepairFailure';
        this.kind = kind;
    }
}
