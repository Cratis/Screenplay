// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>Represents a command's <c>approve by &lt;Policy or Persona&gt;</c> clause.</summary>
/// <param name="By">The name of the role-based policy or persona that can approve.</param>
/// <param name="Location">The location of the clause in the authored source.</param>
public record ApproveSyntax(string By, SourceLocation Location) : SyntaxNode(Location);
