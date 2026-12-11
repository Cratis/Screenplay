// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>A fixed predicate over the rows of a declarative collection query.</summary>
/// <param name="Condition">The condition a row must satisfy.</param>
/// <param name="Location">The start of the filter directive.</param>
public sealed record QueryRowFilterSyntax(ConditionSyntax Condition, SourceLocation Location) : SyntaxNode(Location);
