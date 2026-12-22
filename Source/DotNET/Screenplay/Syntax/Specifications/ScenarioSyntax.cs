// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax.Specifications;

/// <summary>
/// An authored sequence of steps across slices, with shared setup.
/// </summary>
/// <param name="Name">The name of the scenario within its feature.</param>
/// <param name="Description">The optional description of the scenario.</param>
/// <param name="Given">The shared setup, in the same shape as a specification's givens.</param>
/// <param name="Steps">The steps in authored order.</param>
/// <param name="Location">The start of the scenario header.</param>
public sealed record ScenarioSyntax(
    string Name,
    string? Description,
    SpecificationSyntax Given,
    IReadOnlyList<ScenarioStepSyntax> Steps,
    SourceLocation Location) : SyntaxNode(Location);
