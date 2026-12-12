// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces;

internal sealed partial class WorkspaceAstEdits
{
    static bool IsRule(JsonNode? node) => node is JsonObject rule && rule["kind"]?.GetValue<string>() == "ValidationRuleSyntax";

    static bool IsPending(SyntaxNode node) => node is ValidationRuleSyntax { Implementation: not null, File: null, Code: null };
    static bool PendingRule(JsonNode? node) => IsRule(node) && node!["implementation"] is not null && node["file"] is null && node["code"] is null;
    static bool BareRule(JsonNode? node) => IsRule(node) && node!["implementation"] is null && node["file"] is null && node["code"] is null;
    static bool SameRuleHeader(JsonNode previous, JsonNode current) => JsonNode.DeepEquals(previous["property"], current["property"]) &&
        JsonNode.DeepEquals(previous["rule"], current["rule"]) && JsonNode.DeepEquals(previous["value"], current["value"]);

    static bool AmbiguousBareRule(JsonArray originals, JsonNode? candidate) => BareRule(candidate) &&
        originals.Any(previous => PendingRule(previous) && SameRuleHeader(previous!, candidate!));

    static bool CompetingBareRule(JsonArray candidates, JsonNode? previous) => PendingRule(previous) &&
        candidates.Any(current => BareRule(current) && SameRuleHeader(previous!, current!));

    static bool HasBareRuleCompetitor(JsonArray originals, JsonArray candidates, JsonObject previous, JsonObject current) =>
        CompetingBareRule(candidates, previous) || AmbiguousBareRule(originals, current);

    /// <summary>
    /// Carries rule-occurrence lineage (pending proof) only. Never touches printer metadata.
    /// </summary>
    /// <param name="original"></param>
    /// <param name="replacement"></param>
    /// <param name="ruleLineage"></param>
    void CarryRuleLineage(JsonNode original, JsonNode replacement, bool ruleLineage)
    {
        CarryNodeMetadata(original, replacement, ruleLineage);
        if (original is JsonObject oldObject && replacement is JsonObject newObject)
        {
            foreach (var (previous, child) in ObjectChildren(oldObject, newObject))
            {
                CarryRuleLineage(previous, child, ruleLineage);
            }
        }
        else if (original is JsonArray oldArray && replacement is JsonArray newArray)
        {
            CarryArrayLineage(oldArray, newArray, ruleLineage);
        }
    }

    void CarryArrayLineage(JsonArray originals, JsonArray candidates, bool ruleLineage)
    {
        var matched = new HashSet<int>();
        var carried = new HashSet<int>();

        // Equal JSON is not occurrence evidence when copied pending guidance competes with a
        // surviving bare original. Actual reused node/member lineage is recorded separately.
        Match((previous, current) => JsonNode.DeepEquals(previous, current) && !AmbiguousBareRule(originals, current));
        Match(SameNamedKind);

        // Coordinates and equal collection lengths are printer hints, not rule-occurrence identity.
        if (ruleLineage && originals.Count == candidates.Count)
        {
            CarryUnmatchedLineage(originals, candidates, matched, carried);
        }

        void Match(Func<JsonNode?, JsonNode?, bool> equal)
        {
            var matches = Enumerable.Range(0, candidates.Count).Where(position => !carried.Contains(position) && candidates[position] is not null)
                .ToDictionary(position => position, position => Enumerable.Range(0, originals.Count).Where(candidate => !matched.Contains(candidate) && !CompetingBareRule(candidates, originals[candidate]) && equal(originals[candidate], candidates[position])).ToArray());
            foreach (var (position, possible) in matches)
            {
                if (possible.Length == 1 && matches.Count(pair => pair.Value.Contains(possible[0])) == 1)
                {
                    matched.Add(possible[0]);
                    carried.Add(position);
                    CarryRuleLineage(originals[possible[0]]!, candidates[position]!, ruleLineage);
                }
            }
        }
    }

    void CarryUnmatchedLineage(JsonArray originals, JsonArray candidates, HashSet<int> matched, HashSet<int> carried)
    {
        for (var position = 0; position < candidates.Count; position++)
        {
            if (carried.Contains(position) || matched.Contains(position)) continue;
            CarryPositionalLineage(originals, candidates, position);
        }
    }

    void CarryPositionalLineage(JsonArray originals, JsonArray candidates, int position)
    {
        if ((originals[position], candidates[position]) is not (JsonObject previous, JsonObject current)) return;
        if (!SameKind(previous, current)) return;
        if (IsRule(current) && HasBareRuleCompetitor(originals, candidates, previous, current)) return;

        CarryRuleLineage(previous, current, !IsRule(current));
    }

    /// <summary>
    /// Carries metadata across a validated unchanged subtree by exact position. A move keeps its whole subtree
    /// unchanged, so each descendant corresponds to the descendant at the same path; this is not ambiguous
    /// replacement matching, which cannot tell structurally identical siblings apart.
    /// </summary>
    /// <param name="original"></param>
    /// <param name="moved"></param>
    void CarryExactCorrespondence(JsonNode original, JsonNode moved)
    {
        CarryNodeMetadata(original, moved, ruleLineage: true);
        if (original is JsonObject oldObject && moved is JsonObject newObject)
        {
            foreach (var (name, child) in newObject.Where(pair => pair.Value is not null && oldObject[pair.Key] is not null).ToArray())
            {
                CarryExactCorrespondence(oldObject[name]!, child!);
            }
        }
        else if (original is JsonArray oldArray && moved is JsonArray newArray)
        {
            CarryExactArrayCorrespondence(oldArray, newArray);
        }
    }

    void CarryExactArrayCorrespondence(JsonArray original, JsonArray moved)
    {
        if (original.Count != moved.Count) return;
        for (var position = 0; position < moved.Count; position++)
        {
            if ((original[position], moved[position]) is ({ } previous, { } current)) CarryExactCorrespondence(previous, current);
        }
    }

    void CarryNodeMetadata(JsonNode original, JsonNode replacement, bool ruleLineage)
    {
        // Lineage only: printer metadata follows the unchanged merge-base matching in CarrySourceLocations.
        if (ruleLineage && _ruleOrigins.TryGetValue(original, out var origin))
        {
            _ruleOrigins[replacement] = origin;
        }
    }

    // A reused typed rule or its actual value child establishes occurrence lineage. A coincident source
    // coordinate cannot override a structural match (or establish lineage for a newly parsed document).
    void CarryReplacementRuleOrigin(SyntaxNode node, JsonNode json)
    {
        if (node is not ValidationRuleSyntax rule || ReplacementOrigin(rule) is not { Node: ValidationRuleSyntax } origin) return;

        // Direct replacement-target lineage is authoritative; a reused node with different
        // provenance must not overwrite it, and a conflict is refused rather than discharged.
        if (ConflictsWithPendingOrigin(json, origin))
        {
            throw new InvalidWorkspaceAuthoring("A replacement reuses a validation rule from a different original occurrence than the rule it replaces, so pending rule intent cannot be conserved.");
        }

        _ruleOrigins[json] = origin;
    }

    WorkspaceSyntaxEntry? ReplacementOrigin(ValidationRuleSyntax rule)
    {
        var origin = _expectedOrigins.GetValueOrDefault(rule);
        if (origin is not null || rule.Value is not { } value) return origin;

        return _expectedOrigins.GetValueOrDefault(value)?.Parent is { } parent ? index.Find(parent) : null;
    }

    bool ConflictsWithPendingOrigin(JsonNode json, WorkspaceSyntaxEntry origin) =>
        _ruleOrigins.TryGetValue(json, out var existing) && existing.Handle != origin.Handle && (IsPending(existing.Node) || IsPending(origin.Node));
}
