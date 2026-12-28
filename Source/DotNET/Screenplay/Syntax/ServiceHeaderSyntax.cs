// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Represents a <c>header &lt;Name&gt; "&lt;value&gt;"</c> line of an HTTP <see cref="ServiceOperationSyntax">operation</see>.
/// </summary>
/// <param name="Name">The header name.</param>
/// <param name="Value">The header value.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ServiceHeaderSyntax(string Name, string Value, SourceLocation Location) : SyntaxNode(Location);
