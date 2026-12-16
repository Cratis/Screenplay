// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax.Specifications;

/// <summary>States a synthetic audit identity independently of a specification's authorization caller.</summary>
/// <param name="Subject">The authored subject, if present.</param>
/// <param name="Name">The authored display name, if present.</param>
/// <param name="UserName">The authored user name, if present.</param>
/// <param name="Location">The fixture header's source location.</param>
public record SpecificationIdentitySyntax(string? Subject, string? Name, string? UserName, SourceLocation Location) : SyntaxNode(Location);
