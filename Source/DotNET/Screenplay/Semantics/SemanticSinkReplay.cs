// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// What replaying an observer that writes to an external service does.
/// </summary>
public enum SemanticSinkReplay
{
    /// <summary>The observer can be replayed; writes are sent again with the same idempotency keys.</summary>
    Allowed = 0,

    /// <summary>The observer is not replayable.</summary>
    None = 1
}
