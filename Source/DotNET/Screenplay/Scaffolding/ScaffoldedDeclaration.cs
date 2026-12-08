// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Scaffolding;

/// <summary>
/// One declaration a scaffold writes.
/// </summary>
/// <param name="Kind">The kind of declaration, such as slice or screen.</param>
/// <param name="Address">The dotted address that names it.</param>
public sealed record ScaffoldedDeclaration(string Kind, string Address);
