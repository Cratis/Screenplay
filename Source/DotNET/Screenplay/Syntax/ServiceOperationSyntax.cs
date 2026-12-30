// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Represents an <c>operation &lt;Name&gt; upsert|remove|read ...</c> line of a <see cref="ServiceSyntax">service</see>.
/// </summary>
/// <param name="Name">The operation name, unique within the service ignoring case.</param>
/// <param name="Role">The <see cref="ServiceOperationRole"/> the operation plays.</param>
/// <param name="Method">The HTTP verb of an HTTP operation, or the <c>package.Service/Method</c> of a gRPC operation.</param>
/// <param name="Route">The relative route of an HTTP operation, with <c>{key}</c> placeholders, or <see langword="null"/> for gRPC.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ServiceOperationSyntax(
    string Name,
    ServiceOperationRole Role,
    string Method,
    string? Route,
    SourceLocation Location) : SyntaxNode(Location)
{
    /// <summary>
    /// Gets the headers an HTTP operation sends, in declaration order.
    /// </summary>
    public IEnumerable<ServiceHeaderSyntax> Headers { get; init; } = [];

    /// <summary>
    /// Gets the body properties an HTTP operation adds whose value comes from a stored secret, in declaration order.
    /// </summary>
    public IEnumerable<ServiceBodySecretSyntax> BodySecrets { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether an HTTP operation sends the read model as its body. <c>body none</c> turns it off.
    /// </summary>
    public bool SendsBody { get; init; } = true;

    /// <summary>
    /// Gets the request field that carries the key of a gRPC operation, or <see langword="null"/>.
    /// </summary>
    public string? KeyField { get; init; }

    /// <summary>
    /// Gets the request field that carries the read model of a gRPC operation, or <see langword="null"/> when the read
    /// model is the request message.
    /// </summary>
    public string? BodyField { get; init; }

    /// <summary>
    /// Gets what the operation says about repeating it: <c>idempotent</c>, <c>not idempotent</c> or nothing. Only a write
    /// operation (<c>upsert</c> or <c>remove</c>) says; a read is inherently safe.
    /// </summary>
    public ServiceOperationIdempotency Idempotency { get; init; } = ServiceOperationIdempotency.Unspecified;
}
