// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>An application-owned group, with membership decided by the host at runtime.</summary>
/// <param name="Name">The ordinal, case-sensitive group name.</param>
public sealed record SemanticGroup(string Name)
{
    /// <summary>Gets the optional human-readable description.</summary>
    public string? Description { get; init; }
}
