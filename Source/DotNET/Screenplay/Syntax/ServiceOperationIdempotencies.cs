// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Resolves the effective idempotency of a service operation and the replayability of a sink from it.
/// </summary>
public static class ServiceOperationIdempotencies
{
    static readonly HashSet<string> _repeatableVerbs = new(["GET", "PUT", "DELETE", "HEAD", "OPTIONS"], StringComparer.Ordinal);

    /// <summary>
    /// Gets whether an operation is effectively idempotent: as stated, otherwise by its HTTP verb (GET, PUT, DELETE, HEAD
    /// and OPTIONS repeat safely; POST and PATCH do not, RFC 9110). An operation of a gRPC service that does not say is
    /// treated as not idempotent.
    /// </summary>
    /// <param name="protocol">The <see cref="ServiceProtocol"/> of the service that declares the operation.</param>
    /// <param name="operation">The <see cref="ServiceOperationSyntax"/> to resolve.</param>
    /// <returns><see langword="true"/> when repeating the operation leaves the same result.</returns>
    public static bool IsIdempotent(ServiceProtocol protocol, ServiceOperationSyntax operation) =>
        operation.Idempotency switch
        {
            ServiceOperationIdempotency.Idempotent => true,
            ServiceOperationIdempotency.NotIdempotent => false,
            _ => protocol == ServiceProtocol.Http && _repeatableVerbs.Contains(operation.Method)
        };

    /// <summary>
    /// Gets the operations of a sink that write: the upsert and the remove it names, when the service declares them.
    /// </summary>
    /// <param name="service">The <see cref="ServiceSyntax"/> the sink writes to.</param>
    /// <param name="external">The <see cref="ExternalSinkSyntax"/> block of the sink.</param>
    /// <returns>The write operations the sink uses.</returns>
    public static IEnumerable<ServiceOperationSyntax> WritesOf(ServiceSyntax service, ExternalSinkSyntax external) =>
        service.Operations.Where(operation =>
            (operation.Role == ServiceOperationRole.Upsert && string.Equals(operation.Name, external.Upsert, StringComparison.OrdinalIgnoreCase)) ||
            (operation.Role == ServiceOperationRole.Remove && string.Equals(operation.Name, external.Remove, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Gets whether a sink can be replayed as far as its operations allow: every write operation it uses is effectively idempotent.
    /// </summary>
    /// <param name="service">The <see cref="ServiceSyntax"/> the sink writes to.</param>
    /// <param name="external">The <see cref="ExternalSinkSyntax"/> block of the sink.</param>
    /// <returns><see langword="true"/> when the derived replay is <see cref="SinkReplay.Allowed"/>.</returns>
    public static bool AllowsReplay(ServiceSyntax service, ExternalSinkSyntax external) =>
        WritesOf(service, external).All(operation => IsIdempotent(service.Protocol, operation));

    /// <summary>
    /// Gets the effective replay of a sink: the policy it states, otherwise <see cref="SinkReplay.Allowed"/> only when every
    /// write operation it uses is effectively idempotent.
    /// </summary>
    /// <param name="service">The <see cref="ServiceSyntax"/> the sink writes to, or <see langword="null"/> when it is not declared.</param>
    /// <param name="external">The <see cref="ExternalSinkSyntax"/> block of the sink.</param>
    /// <returns>The effective <see cref="SinkReplay"/>.</returns>
    public static SinkReplay EffectiveReplay(ServiceSyntax? service, ExternalSinkSyntax external) =>
        external.Replay ?? (service is not null && AllowsReplay(service, external) ? SinkReplay.Allowed : SinkReplay.None);
}
