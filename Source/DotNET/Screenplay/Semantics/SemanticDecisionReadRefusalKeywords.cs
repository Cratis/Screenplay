// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Maps a <see cref="SemanticDecisionReadRefusal"/> to the stable keyword published as the PLAY0781 <c>reason</c> argument.
/// </summary>
public static class SemanticDecisionReadRefusalKeywords
{
    /// <summary>
    /// Gets the published keyword of a refusal reason.
    /// </summary>
    /// <param name="refusal">The <see cref="SemanticDecisionReadRefusal"/> to name.</param>
    /// <returns>The lowercase, hyphenated keyword that never changes once published.</returns>
    /// <exception cref="InvalidSemanticContract">Thrown when the refusal has no published keyword.</exception>
    public static string Keyword(this SemanticDecisionReadRefusal refusal) => refusal switch
    {
        SemanticDecisionReadRefusal.Reducer => "reducer",
        SemanticDecisionReadRefusal.Join => "join",
        SemanticDecisionReadRefusal.Children => "children",
        SemanticDecisionReadRefusal.OpenSubscription => "open-subscription",
        SemanticDecisionReadRefusal.PayloadKey => "payload-key",
        SemanticDecisionReadRefusal.ByParts => "by-parts",
        SemanticDecisionReadRefusal.NoRemoval => "no-removal",
        SemanticDecisionReadRefusal.EmptyHandledSet => "empty-handled-set",
        SemanticDecisionReadRefusal.NamedSourceOrStream => "named-source-or-stream",
        SemanticDecisionReadRefusal.Singleton => "singleton",
        SemanticDecisionReadRefusal.KeyType => "key-type",
        SemanticDecisionReadRefusal.GeneratedKey => "generated-key",
        SemanticDecisionReadRefusal.OptionalKey => "optional-key",
        SemanticDecisionReadRefusal.CollectionKey => "collection-key",
        SemanticDecisionReadRefusal.StreamScopeRequired => "stream-scope-required",
        SemanticDecisionReadRefusal.AllStreams => "all-streams",
        SemanticDecisionReadRefusal.StreamIdRequired => "stream-id-required",
        SemanticDecisionReadRefusal.StreamScopeMismatch => "stream-scope-mismatch",
        SemanticDecisionReadRefusal.ReducerDependencies => "reducer-dependencies",
        SemanticDecisionReadRefusal.ReducerFilters => "reducer-filters",
        SemanticDecisionReadRefusal.StreamReducer => "stream-reducer",
        _ => throw new InvalidSemanticContract($"Decision read refusal '{refusal}' has no published keyword.")
    };

    /// <summary>
    /// Gets the meaning of a refusal reason followed by the documented fix, as quoted in the PLAY0781 message.
    /// </summary>
    /// <param name="refusal">The <see cref="SemanticDecisionReadRefusal"/> to explain.</param>
    /// <returns>The meaning and the fix, taken from the PLAY0781 reason table in the diagnostics documentation.</returns>
    /// <exception cref="InvalidSemanticContract">Thrown when the refusal has no published remedy.</exception>
    public static string Remedy(this SemanticDecisionReadRefusal refusal) => refusal switch
    {
        SemanticDecisionReadRefusal.Reducer => "A reducer builds the view. Build the view with a projection, or read a different view.",
        SemanticDecisionReadRefusal.Join => "The projection joins, including a removal join. A protected read is filled from the events of its own instance only. Remove 'join' and 'remove via join' from this read model, or read a separate read model without the join and keep the join in a list or view read model.",
        SemanticDecisionReadRefusal.Children => "The projection has children or nested scopes. Read a flat view; keep the nested shape in a separate read model.",
        SemanticDecisionReadRefusal.OpenSubscription => "The projection declares 'every' or 'all'. Replace it with explicit 'from <Event>' subscriptions.",
        SemanticDecisionReadRefusal.PayloadKey => "An instance is routed by event payload instead of event-source identity, so a competing change to it cannot be detected. Append a fact to the event source the view is keyed by and build the view from that fact, or key the view by '$eventSourceId'.",
        SemanticDecisionReadRefusal.ByParts => "The lookup or projection uses composite key parts. Use one single-part key.",
        SemanticDecisionReadRefusal.NoRemoval => "No removal event is declared for the view. Add 'remove with <Event>'.",
        SemanticDecisionReadRefusal.EmptyHandledSet => "The view handles no finite, nonempty set of events. Declare at least one 'from <Event>'.",
        SemanticDecisionReadRefusal.NamedSourceOrStream => "The projection or a handled event is routed through a named source, stream or sequence, or the reading command declares its own 'stream' route. Remove the routing, and the command's own 'stream' route, so events reach the view by event-source identity.",
        SemanticDecisionReadRefusal.Singleton => "The view has no event-source instance key. Give the view a 'key' property.",
        SemanticDecisionReadRefusal.KeyType => "The lookup key is not text or a canonical UUID identity, does not match the command input, or the view's own key is optional or a collection. Use a 'String', a String concept or a canonical 'Uuid' key of a compatible type.",
        SemanticDecisionReadRefusal.GeneratedKey => "The key is generated after reads must run. Take the key as a caller-supplied input, not a 'generated' one.",
        SemanticDecisionReadRefusal.OptionalKey => "The lookup key is optional. Make the key required.",
        SemanticDecisionReadRefusal.CollectionKey => "The lookup key is a collection. Use a scalar key.",
        SemanticDecisionReadRefusal.StreamScopeRequired => "A per-stream model requires a stream scope. Give the read a 'stream <Source>.<Stream>' route.",
        SemanticDecisionReadRefusal.AllStreams => "A read cannot span all stream types of a source. Select one stream type.",
        SemanticDecisionReadRefusal.StreamIdRequired => "The read requires an explicit stream id. Supply the stream's scalar mapping or all its named parts.",
        SemanticDecisionReadRefusal.StreamScopeMismatch => "The read's stream scope differs from the model or a producer of a handled event. Use one source and stream type throughout.",
        SemanticDecisionReadRefusal.ReducerDependencies => "The reducer has non-infrastructure dependencies. Use a dependency-free reducer; dependencies are not expressible in Screenplay.",
        SemanticDecisionReadRefusal.ReducerFilters => "The reducer filters its events. Remove its 'from' filter or read a different view.",
        SemanticDecisionReadRefusal.StreamReducer => "A reducer read cannot be stream-scoped. Use an unfiltered reducer and a key-only read, or a stream-scoped projection read.",
        _ => throw new InvalidSemanticContract($"Decision read refusal '{refusal}' has no published remedy.")
    };
}
