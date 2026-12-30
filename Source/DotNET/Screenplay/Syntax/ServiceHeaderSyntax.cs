// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Represents a <c>header &lt;Name&gt; "&lt;value&gt;"</c> or <c>header &lt;Name&gt; secret "&lt;name&gt;"</c> line of an HTTP
/// <see cref="ServiceOperationSyntax">operation</see>.
/// </summary>
/// <param name="Name">The header name.</param>
/// <param name="Value">The header value; empty when the value comes from a stored secret.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ServiceHeaderSyntax(string Name, string Value, SourceLocation Location) : SyntaxNode(Location)
{
    /// <summary>
    /// Gets the name of the stored secret the header value comes from, which may hold a <c>{key}</c> placeholder for a
    /// per-instance secret, or <see langword="null"/> when the header has a literal value. The model never holds a secret value.
    /// </summary>
    public string? Secret { get; init; }
}
