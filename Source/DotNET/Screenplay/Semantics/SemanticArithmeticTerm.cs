// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>One required numeric operand in a left-associative condition sum.</summary>
/// <param name="Sign">The operation: <c>1</c> adds, <c>-1</c> subtracts. The first term has sign <c>1</c>.</param>
/// <param name="Operand">A command property, protected read property or numeric literal.</param>
public sealed record SemanticArithmeticTerm(int Sign, SemanticConditionOperand Operand);
