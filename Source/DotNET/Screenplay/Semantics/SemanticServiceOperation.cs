// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Represents a named operation of a <see cref="SemanticExternalService"/>.
/// </summary>
/// <param name="Name">The operation name, as declared.</param>
/// <param name="Role">The <see cref="SemanticServiceOperationRole"/> the operation plays.</param>
/// <param name="Method">The HTTP verb, or the <c>package.Service/Method</c> of a gRPC operation.</param>
/// <param name="Route">The relative HTTP route with its <c>{key}</c> placeholder, or <see langword="null"/> for gRPC.</param>
/// <param name="Headers">The HTTP headers the operation sends, by name.</param>
/// <param name="SendsBody">Whether an HTTP operation sends the read model as its body.</param>
/// <param name="KeyField">The gRPC request field that carries the key, or <see langword="null"/>.</param>
/// <param name="BodyField">The gRPC request field that carries the read model, or <see langword="null"/> when it is the request message.</param>
public sealed record SemanticServiceOperation(
    string Name,
    SemanticServiceOperationRole Role,
    string Method,
    string? Route,
    ImmutableDictionary<string, string> Headers,
    bool SendsBody,
    string? KeyField,
    string? BodyField);
