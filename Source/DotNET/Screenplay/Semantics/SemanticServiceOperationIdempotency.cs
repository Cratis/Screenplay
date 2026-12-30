// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// What an author states about repeating a write <see cref="SemanticServiceOperation"/>.
/// </summary>
public enum SemanticServiceOperationIdempotency
{
    /// <summary>The operation does not say; an HTTP operation follows its verb.</summary>
    Unspecified = 0,

    /// <summary>Repeating the write leaves the same result.</summary>
    Idempotent = 1,

    /// <summary>Repeating the write can change the result.</summary>
    NotIdempotent = 2
}
