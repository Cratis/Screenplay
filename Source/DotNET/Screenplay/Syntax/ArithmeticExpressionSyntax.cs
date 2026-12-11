// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>Represents an addition or subtraction on the left of a command comparison.</summary>
/// <param name="Left">The first operand or the preceding arithmetic expression.</param>
/// <param name="Operator">The operator, <c>+</c> or <c>-</c>.</param>
/// <param name="Right">The next operand.</param>
/// <param name="Location">The location of the comparison.</param>
public record ArithmeticExpressionSyntax(ExpressionSyntax Left, string Operator, ExpressionSyntax Right, SourceLocation Location) : ExpressionSyntax(Location);
