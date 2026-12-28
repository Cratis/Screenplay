// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax.Specifications;

/// <summary>
/// An ordered step in a scenario, using the same action and checkpoint nodes as a specification.
/// </summary>
/// <param name="Name">The name of the step within the scenario.</param>
/// <param name="Body">The optional caller, single action and checkpoints.</param>
/// <param name="Location">The start of the step header.</param>
public sealed record ScenarioStepSyntax(string Name, SpecificationSyntax Body, SourceLocation Location) : SyntaxNode(Location);
