// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Represents the managed identity a <see cref="SemanticExternalService"/> is authorized with. The platform that runs
/// Chronicle holds the identity, so the model carries no secret.
/// </summary>
/// <param name="Scope">The scope a token is requested for.</param>
/// <param name="ClientId">The client id of a user-assigned identity, or <see langword="null"/> for the system-assigned identity.</param>
public sealed record SemanticServiceManagedIdentity(string Scope, string? ClientId);
