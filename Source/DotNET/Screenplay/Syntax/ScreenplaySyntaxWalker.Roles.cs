// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

public abstract partial class ScreenplaySyntaxWalker
{
    /// <summary>
    /// Visits a <c>role</c> declaration and its <c>carries</c> lines.
    /// </summary>
    /// <param name="syntax">The <see cref="RoleSyntax"/> to visit.</param>
    public virtual void VisitRole(RoleSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var carried in syntax.Carries) VisitRoleCarries(carried);
    }

    /// <summary>
    /// Visits a <c>carries</c> line of a role.
    /// </summary>
    /// <param name="syntax">The <see cref="RoleCarriesSyntax"/> to visit.</param>
    public virtual void VisitRoleCarries(RoleCarriesSyntax syntax) => VisitNode(syntax);
}
