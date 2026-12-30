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
/// <param name="Replay">The effective <see cref="SemanticSinkReplay"/>: the stated policy, or when the sink states none, <see cref="SemanticSinkReplay.Allowed"/> only when every write operation it uses is idempotent.</param>
public sealed record SemanticExternalSink(
    string Service,
    string Upsert,
    string? Remove,
    string Read,
    SemanticSinkReplay Replay)
{
    /// <summary>
    /// Gets the <see cref="SemanticSinkReplay"/> the sink states, or <see langword="null"/> when it leaves the policy to
    /// be derived from its operations. A stated policy can only narrow what the operations allow.
    /// </summary>
    public SemanticSinkReplay? StatedReplay { get; init; }
}
