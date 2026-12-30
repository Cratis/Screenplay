// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Represents an external service an application declares: the storage a sink can name for its read models. Realization
/// metadata carried by <see cref="SemanticCompilation.ExternalServices"/>, never part of the executable semantic model.
/// </summary>
/// <param name="Name">The logical name of the service, as declared.</param>
/// <param name="Protocol">The <see cref="SemanticServiceProtocol"/> the service is called with.</param>
/// <param name="AllowsWrites">Whether the service grants write permission.</param>
/// <param name="Operations">The <see cref="SemanticServiceOperation">operations</see> the service declares, in order.</param>
public sealed record SemanticExternalService(
    string Name,
    SemanticServiceProtocol Protocol,
    bool AllowsWrites,
    ImmutableArray<SemanticServiceOperation> Operations)
{
    /// <summary>
    /// Gets the managed identity calls to the service are authorized with, or <see langword="null"/> when the service declares
    /// none. It carries no secret.
    /// </summary>
    public SemanticServiceManagedIdentity? ManagedIdentity { get; init; }
}
