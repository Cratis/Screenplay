// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

public abstract partial class ScreenplaySyntaxWalker
{
    /// <summary>Visits a group declaration.</summary>
    /// <param name="syntax">The declaration to visit.</param>
    public virtual void VisitGroup(GroupSyntax syntax) => VisitNode(syntax);
}
