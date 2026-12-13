// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Represents a top-level <c>role &lt;Name&gt;</c> declaration: a role the application owns and an access administrator
/// may assign, with what it means and the roles it carries.
/// </summary>
/// <remarks>
/// The application owns which roles exist. A policy that requires a role (<c>require role "Name"</c>) names one of them,
/// or a role another system owns, written <c>prefix:name</c>. A role that <c>carries</c> another gives whoever holds
/// it that role too. Declarations are authoring and contract metadata: they never change how a policy is decided.
/// </remarks>
/// <param name="Name">The name of the role, unique application-wide and compared case-sensitively.</param>
/// <param name="Carries">The <see cref="RoleCarriesSyntax">roles the role carries</see>, one per <c>carries</c> line.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record RoleSyntax(
    string Name,
    IEnumerable<RoleCarriesSyntax> Carries,
    SourceLocation Location) : SyntaxNode(Location)
{
    /// <summary>
    /// Gets the description of the role, shown to the people who assign it.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// Gets whether only the operator of the application may assign the role (<c>operator only</c>).
    /// </summary>
    public bool OperatorOnly { get; init; }
}

/// <summary>
/// Represents a <c>carries &lt;Role&gt;</c> line of a <see cref="RoleSyntax"/>: whoever holds the role holds the carried role too.
/// </summary>
/// <param name="Role">The name of the carried role: a declared role, or a role another system owns, written <c>prefix:name</c>.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record RoleCarriesSyntax(string Role, SourceLocation Location) : SyntaxNode(Location);
