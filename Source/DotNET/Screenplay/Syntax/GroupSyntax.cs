// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>Represents an application-owned group whose membership is decided at runtime.</summary>
/// <param name="Name">The case-sensitive name of the group, unique application-wide.</param>
/// <param name="Location">Where the declaration starts.</param>
public record GroupSyntax(string Name, SourceLocation Location) : SyntaxNode(Location)
{
    /// <summary>Gets the optional description of the group.</summary>
    public string? Description { get; init; }
}
