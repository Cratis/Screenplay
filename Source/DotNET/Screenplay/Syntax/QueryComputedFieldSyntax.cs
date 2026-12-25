// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>A query result field returning the number of calendar days from one date to another.</summary>
/// <param name="Field">The name of the result field.</param>
/// <param name="From">The starting row field or <c>today</c>.</param>
/// <param name="To">The ending row field or <c>today</c>.</param>
/// <param name="Location">The location of the declaration.</param>
public record QueryComputedFieldSyntax(string Field, string From, string To, SourceLocation Location) : SyntaxNode(Location);
