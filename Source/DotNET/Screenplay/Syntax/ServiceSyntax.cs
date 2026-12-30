// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Represents a <c>service &lt;Name&gt; http|grpc</c> declaration - an external service with named operations a
/// <see cref="SinkSyntax">sink</see> can use to store read models in it.
/// </summary>
/// <remarks>
/// The external service is the storage: nothing is materialized in Chronicle. A service is realization metadata that
/// behaves like a sink declaration; the semantic compilation carries it outside the executable semantic model.
/// </remarks>
/// <param name="Name">The logical name of the service, unique application-wide ignoring case.</param>
/// <param name="Protocol">The <see cref="ServiceProtocol"/> the service is called with.</param>
/// <param name="AllowsWrites">Whether the service grants write permission (<c>allow writes</c>).</param>
/// <param name="Operations">The <see cref="ServiceOperationSyntax">operations</see> the service declares, in order.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ServiceSyntax(
    string Name,
    ServiceProtocol Protocol,
    bool AllowsWrites,
    IEnumerable<ServiceOperationSyntax> Operations,
    SourceLocation Location) : SyntaxNode(Location)
{
    /// <summary>
    /// Gets the managed identity the service is authorized with (<c>managed identity scope ...</c>), or
    /// <see langword="null"/> when the service declares none. A managed identity carries no secret.
    /// </summary>
    public ServiceManagedIdentitySyntax? ManagedIdentity { get; init; }
}
