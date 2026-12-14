// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Carries source-only caller and denial expectations for a graph specification.
/// </summary>
/// <param name="Caller">The authored caller fixture, if any.</param>
/// <param name="ThenDenied">Whether the specification expects the policy to deny the query.</param>
internal sealed record SemanticGraphSpecificationAuthorization(SemanticCaller? Caller, bool ThenDenied);
