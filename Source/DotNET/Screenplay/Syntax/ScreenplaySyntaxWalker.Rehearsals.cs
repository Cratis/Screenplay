// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

public abstract partial class ScreenplaySyntaxWalker
{
    /// <summary>
    /// Visits a <c>rehearsal</c> declaration, its access gates and its <c>grants</c> and <c>suspends</c> lines.
    /// </summary>
    /// <param name="syntax">The <see cref="RehearsalSyntax"/> to visit.</param>
    public virtual void VisitRehearsal(RehearsalSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var gate in syntax.Available) VisitAvailable(gate);
        if (syntax.Authorize is not null) VisitAuthorize(syntax.Authorize);
        if (syntax.Overrides is not null) VisitRehearsalOverrides(syntax.Overrides);
        foreach (var grant in syntax.Grants) VisitRehearsalGrant(grant);
        foreach (var suspension in syntax.Suspends) VisitRehearsalSuspension(suspension);
    }

    /// <summary>
    /// Visits the <c>overrides</c> line of a rehearsal, its <c>for</c> gate and its nested <c>authorize</c>.
    /// </summary>
    /// <param name="syntax">The <see cref="RehearsalOverridesSyntax"/> to visit.</param>
    public virtual void VisitRehearsalOverrides(RehearsalOverridesSyntax syntax)
    {
        VisitNode(syntax);
        VisitAvailable(syntax.Available);
        if (syntax.Authorize is not null) VisitAuthorize(syntax.Authorize);
    }

    /// <summary>
    /// Visits a <c>grants</c> line of a rehearsal.
    /// </summary>
    /// <param name="syntax">The <see cref="RehearsalGrantSyntax"/> to visit.</param>
    public virtual void VisitRehearsalGrant(RehearsalGrantSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <c>suspends</c> line of a rehearsal.
    /// </summary>
    /// <param name="syntax">The <see cref="RehearsalSuspensionSyntax"/> to visit.</param>
    public virtual void VisitRehearsalSuspension(RehearsalSuspensionSyntax syntax) => VisitNode(syntax);
}
