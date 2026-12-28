// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// The wire protocol of a <see cref="SemanticExternalService"/>.
/// </summary>
public enum SemanticServiceProtocol
{
    /// <summary>The service is called over HTTP.</summary>
    Http = 0,

    /// <summary>The service is called with unary gRPC methods.</summary>
    Grpc = 1
}
