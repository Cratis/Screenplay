// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Chooses the value of a command input from a list query on a toolbar invoker.
/// </summary>
/// <param name="Property">The command input being chosen.</param>
/// <param name="Query">The query supplying the choices.</param>
/// <param name="Show">The field displayed for each choice.</param>
/// <param name="Location">The location of the choice line.</param>
public record PropertyChoiceSyntax(string Property, string Query, string Show, SourceLocation Location) : SyntaxNode(Location);
