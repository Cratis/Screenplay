// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>A command property or protected read value supplying a clock offset amount.</summary>
/// <param name="Property">The identity of the numeric property.</param>
/// <param name="Read">The read alias, or null for a command property.</param>
public sealed record SemanticClockAmountReference(SemanticId Property, string? Read = null);
