// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// The part a <see cref="ServiceOperationSyntax">service operation</see> plays when the service stores a read model.
/// </summary>
public enum ServiceOperationRole
{
    /// <summary>The operation writes the current state of one read model instance.</summary>
    Upsert = 0,

    /// <summary>The operation removes one read model instance.</summary>
    Remove = 1,

    /// <summary>The operation reads one read model instance back, so the stored state can be compared with the computed state.</summary>
    Read = 2
}
