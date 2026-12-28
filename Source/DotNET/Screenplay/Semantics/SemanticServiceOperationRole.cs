// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// The part a <see cref="SemanticServiceOperation"/> plays when its service stores a read model.
/// </summary>
public enum SemanticServiceOperationRole
{
    /// <summary>The operation writes the current state of one read model instance.</summary>
    Upsert = 0,

    /// <summary>The operation removes one read model instance.</summary>
    Remove = 1,

    /// <summary>The operation reads one read model instance back.</summary>
    Read = 2
}
