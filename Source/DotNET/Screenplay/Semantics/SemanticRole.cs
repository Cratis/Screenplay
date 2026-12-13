// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Represents a role the application declares: a role it owns and an access administrator may assign. ESM v78.
/// </summary>
/// <remarks>
/// Declarations are contract metadata for the hosts that realize the model - they generate the application's role
/// declarations from them. They never change how a policy is decided: a policy still requires a role by name.
/// </remarks>
/// <param name="Name">The role name, unique and compared case-sensitively.</param>
/// <param name="Carries">The roles whoever holds the role holds too, in declaration order: declared roles, or roles another system owns, written <c>prefix:name</c>.</param>
/// <param name="OperatorOnly">Whether only the operator of the application may assign the role.</param>
public sealed record SemanticRole(string Name, ImmutableArray<string> Carries, bool OperatorOnly)
{
    /// <summary>
    /// Gets the description shown to the people who assign the role, or <see langword="null"/> when none is declared.
    /// </summary>
    public string? Description { get; init; }
}
