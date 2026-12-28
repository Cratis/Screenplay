// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Cratis.Screenplay.Conformance;

/// <summary>
/// Classifies canonical writer fields by their semantic type, never by the contents of their strings.
/// </summary>
internal static class SemanticStringClassification
{
    // These names have only identity-typed uses in the canonical writer. Overloaded names are scoped below.
    static readonly HashSet<string> _identities = new(StringComparer.Ordinal)
    {
        "id", "contractId", "eventContract", "targetProperty", "property", "readModel", "event", "forEach", "command",
        "keyProperty", "system", "filter", "reaction", "query", "capture", "stream", "on", "trigger", "target", "sourceEvents", "releasedBy",
    };

    static readonly HashSet<string> _requirementScopes = new(StringComparer.Ordinal)
    {
        "generation/requirement", "entering/requirement", "nodes/requirement",
    };

    static readonly HashSet<string> _scopedIdentities = new(StringComparer.Ordinal)
    {
        "reads/key", "route/source", "stream/source", "from/source", "triggers/source", "response/source", "fields/source",
        "targets/properties", "mappings/target", "workflows/subject", "nodes/items", "navigation/screen", "titleFrom/data", "actions/then", "handles/commands",
        "ordering/sortBy", "operations/operation", "collects/row", "adoptions/screen", "graphProjections/declaringSlice", "graphQueries/declaringSlice", "left/member", "interval/start", "interval/end", "parameters/argument",
    };

    // Scoped literals whose property name is an identity name elsewhere.
    static readonly HashSet<string> _literalsNamedLikeIdentities = new(StringComparer.Ordinal)
    {
        "then/target", "mappings/property", "titleFrom/property", "nodes/trigger", "timeZone/id", "givenCaller/id", "navigation/trigger",
    };

    static readonly HashSet<string> _scopedLiterals = new(StringComparer.Ordinal)
    {
        "then/target", "mappings/property", "titleFrom/property", "nodes/trigger", "edges/type", "hops/type", "hop/type", "returns/source", "members/source", "timeZone/id", "givenCaller/id", "contextMembers/type", "captures/key", "reducers/key", "reads/reducer", "claims/type", "map/source", "map/targets",
        "screens/title", "screens/description", "screens/scope", "needs/name", "needs/shape", "provisions/need", "provisions/by", "fields/field", "data/by", "fields/path", "actions/subject", "actions/when", "navigation/trigger", "navigation/by", "navigation/opens",
        "layout/fits", "regions/shows", "regions/title", "regions/actions", "agents/tokenKind", "thenEvents/expectedTags", "streams/streamIdPrefix",
        "condition/path", "left/path", "right/path", "operand/path", "by/path", "value/path", "parts/text", "extensions/reference", "components/name", "components/component", "components/properties", "handles/signal",
        "source/detail", "argument/source", "keyParts/source", "givenCaller/userName", "givenIdentity/subject", "givenIdentity/userName",
    };

    // All remaining string emissions from the nine canonical writer partials. Unknown strings fail closed;
    // overloaded names are deliberately absent and resolved by schema context below.
    static readonly HashSet<string> _literals = new(StringComparer.Ordinal)
    {
        "alphabet", "ability", "audience", "availability", "grants", "suspends", "permission", "carries", "reason", "outcome", "node", "condition", "guard", "persona", "policy", "send", "start", "approverKind", "joinMode", "workflow", "stateMachine", "approver", "outlet", "state", "whenTrue", "whenFalse", "cardinality", "case", "checksum", "claim", "code", "constraint", "contextValue", "delivery",
        "commandReadMode", "contextMember", "description", "effect", "outcomes", "direction", "encoding", "expression", "field", "fields", "from", "givenClock", "givenTimeZone", "kind", "label",
        "languageVersion", "member", "message", "name", "operation", "operator", "origin", "part", "pattern", "placement",
        "prefix", "presence", "primitive", "reactionProductionMode", "read", "result", "revision", "role", "roles", "group", "root", "schema", "scope",
        "selector", "semanticVersion", "separator", "severity", "sourceKind", "special", "storedName", "streamKind", "tags",
        "targetKind", "by", "input", "text", "timeZone", "tone", "alias", "argument", "graphQuery", "clock", "delivery", "sourceLabel", "targetLabel", "identityProperty", "owner", "graph", "to", "unit", "value", "values", "visibility", "whenClock",
    };

    /// <summary>
    /// Gets the semantic type of a field, including the element type of an identity array.
    /// </summary>
    /// <param name="container">The object containing the field, for discriminated variants.</param>
    /// <param name="owner">The object or array's schema property.</param>
    /// <param name="property">The field name.</param>
    /// <returns>The handling required by the canonical writer's schema.</returns>
    /// <exception cref="SemanticNormalizationFailed">A string field has no schema classification.</exception>
    public static SemanticStringKind Classify(JsonElement container, string owner, string property)
    {
        var scoped = $"{owner}/{property}";
        if (property == "requirementId" || _requirementScopes.Contains(scoped))
        {
            return SemanticStringKind.Requirement;
        }

        // Matching query filters carry their property references in the condition instead.
        if (scoped == "filters/property" && container.TryGetProperty("match", out var match) && match.ValueKind == JsonValueKind.Object &&
            SemanticSiblingSegments.StringProperty(container, "property") is { Length: 0 })
        {
            return SemanticStringKind.Literal;
        }

        if (IsIdentity(container, owner, property))
        {
            return SemanticStringKind.Identity;
        }

        if (_literals.Contains(property))
        {
            return SemanticStringKind.Literal;
        }

        if (_scopedLiterals.Contains(scoped))
        {
            return SemanticStringKind.Literal;
        }

        if (ShapeDiscriminatedLiteral(container, owner, property))
        {
            return SemanticStringKind.Literal;
        }

        if (!HasStrings(container, property))
        {
            return SemanticStringKind.Literal;
        }

        throw new SemanticNormalizationFailed($"{owner}/{property}", "the canonical string field has no schema classification");
    }

    static bool IsIdentity(JsonElement container, string owner, string property) => IsIdentityScoped(container, owner, property, $"{owner}/{property}");

    static bool IsIdentityScoped(JsonElement container, string owner, string property, string scoped) =>
        !_literalsNamedLikeIdentities.Contains(scoped) && (_identities.Contains(property) || _scopedIdentities.Contains($"{owner}/{property}") || VariantIdentity(container, owner, property));

    static bool VariantIdentity(JsonElement container, string owner, string property) => property switch
    {
        // WriteKey serves keys on from/join/both removal forms, and parentKey on from/removal.
        // Classify its discriminated shape, not the property under which that shape happens to be written.
        "type" => SemanticSiblingSegments.StringProperty(container, "kind") == "composite",
        "path" => SemanticSiblingSegments.StringProperty(container, "kind") == "eventProperty",
        "identifiedBy" => owner == "children" && container.TryGetProperty("property", out _),
        _ => false,
    };

    static bool ShapeDiscriminatedLiteral(JsonElement container, string owner, string property) => property switch
    {
        "source" => SemanticSiblingSegments.StringProperty(container, "kind") == "resolved",
        "path" => SemanticSiblingSegments.StringProperty(container, "kind") == "eventContext",
        "identifiedBy" => owner == "children" && container.TryGetProperty("field", out _),
        _ => false,
    };

    static bool HasStrings(JsonElement container, string property) =>
        container.TryGetProperty(property, out var value) &&
        (value.ValueKind == JsonValueKind.String ||
         (value.ValueKind == JsonValueKind.Array && value.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.String)));
}
