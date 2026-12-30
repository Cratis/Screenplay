// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Represents a <c>managed identity scope "&lt;scope&gt;" [client "&lt;id&gt;"]</c> line of a <see cref="ServiceSyntax">service</see>:
/// calls to the service are authorized with the identity of the platform that runs Chronicle, so no secret is stored.
/// </summary>
/// <param name="Scope">The scope a token is requested for.</param>
/// <param name="ClientId">The client id of a user-assigned identity, or <see langword="null"/> for the system-assigned identity.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ServiceManagedIdentitySyntax(string Scope, string? ClientId, SourceLocation Location) : SyntaxNode(Location);
