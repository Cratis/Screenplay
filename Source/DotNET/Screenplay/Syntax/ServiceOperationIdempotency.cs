// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Whether the author states that repeating a write <see cref="ServiceOperationSyntax">service operation</see> leaves
/// the same result: the <c>idempotent</c> and <c>not idempotent</c> lines under an operation.
/// </summary>
/// <remarks>
/// This is a property of the operation, not of the sink. It is the author's statement that the service honors the stable
/// idempotency key every write carries, or that the write is naturally repeatable.
/// </remarks>
public enum ServiceOperationIdempotency
{
    /// <summary>The operation does not say. An HTTP operation then follows its verb; a gRPC write operation must say.</summary>
    Unspecified = 0,

    /// <summary>The operation says <c>idempotent</c>: repeating the write leaves the same result.</summary>
    Idempotent = 1,

    /// <summary>The operation says <c>not idempotent</c>: repeating the write can change the result.</summary>
    NotIdempotent = 2
}
