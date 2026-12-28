// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// What replaying an observer that writes to an <see cref="ExternalSinkSyntax">external service</see> does.
/// </summary>
public enum SinkReplay
{
    /// <summary>The observer can be replayed: the writes are sent again with the same idempotency keys.</summary>
    Allowed = 0,

    /// <summary>The observer is not replayable: the external service is the only copy of the state.</summary>
    None = 1
}
