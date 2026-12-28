// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// The wire protocol of an <see cref="ServiceSyntax">external service</see>.
/// </summary>
public enum ServiceProtocol
{
    /// <summary>The service is called over HTTP: <c>service &lt;Name&gt; http</c>.</summary>
    Http = 0,

    /// <summary>The service is called over gRPC with unary methods: <c>service &lt;Name&gt; grpc</c>.</summary>
    Grpc = 1
}
