// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

/// <summary>
/// Context version 1 for a workflow <c>compute</c> body (decision 0159, section 6). The body is pure: it has no read access and no I/O.
/// Unavailable run fields are null.
/// </summary>
/// <param name="Workflow">The workflow name.</param>
/// <param name="Node">The compute node name.</param>
/// <param name="Subject">The workflow subject read model row keyed by declared property IDs, or null when no instance exists.</param>
/// <param name="Key">The subject key, or null when unavailable.</param>
/// <param name="Trigger">The triggering event payload keyed by declared property IDs, or null when the trigger carries none.</param>
/// <param name="Earlier">The returned values of earlier nodes, keyed by node name.</param>
/// <param name="Tenant">The tenant, or null when unavailable.</param>
/// <param name="Occurred">The occurrence time of the trigger, or null when unavailable.</param>
public sealed record SemanticComputeContext(
    string Workflow,
    string Node,
    SemanticCompositeValue? Subject,
    SemanticValue? Key,
    SemanticCompositeValue? Trigger,
    ImmutableDictionary<string, ImmutableArray<SemanticAbilityFieldValue>> Earlier,
    string? Tenant,
    DateTimeOffset? Occurred)
{
    /// <summary>
    /// Gets the identity of the event that started the run, or null when no event trigger started it.
    /// </summary>
    /// <remarks>It equals <see cref="SemanticTypedContextDescriptor.OperationId"/> of the typed context that describes the run.</remarks>
    public SemanticId? TriggerEvent { get; init; }

    /// <summary>
    /// Gets the revision of <see cref="TriggerEvent"/>, or null when no event trigger started the run.
    /// </summary>
    public EventContractRevision? TriggerEventRevision { get; init; }
}
