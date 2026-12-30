// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Represents a <c>body &lt;property&gt; secret "&lt;name&gt;"</c> line of an HTTP <see cref="ServiceOperationSyntax">operation</see>:
/// a body property whose value comes from a stored secret.
/// </summary>
/// <param name="Property">The body property that carries the secret value.</param>
/// <param name="Secret">The name of the stored secret, which may hold a <c>{key}</c> placeholder for a per-instance secret.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ServiceBodySecretSyntax(string Property, string Secret, SourceLocation Location) : SyntaxNode(Location);
