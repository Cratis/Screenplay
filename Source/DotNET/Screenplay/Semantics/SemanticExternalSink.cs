// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Represents the external service a <see cref="SemanticSink"/> stores its read models in and the operations it uses.
/// </summary>
/// <param name="Service">The name of the <see cref="SemanticExternalService"/>.</param>
/// <param name="Upsert">The operation that writes state.</param>
/// <param name="Remove">The operation that removes state, or <see langword="null"/> when removals are refused.</param>
/// <param name="Read">The operation that reads state back.</param>
/// <param name="Replay">The <see cref="SemanticSinkReplay"/> setting.</param>
public sealed record SemanticExternalSink(
    string Service,
    string Upsert,
    string? Remove,
    string Read,
    SemanticSinkReplay Replay);
