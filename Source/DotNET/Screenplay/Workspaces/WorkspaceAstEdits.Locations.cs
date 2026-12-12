// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Workspaces;

internal sealed partial class WorkspaceAstEdits
{
    static bool SameKind(JsonObject previous, JsonObject current) => JsonNode.DeepEquals(previous["kind"], current["kind"]);

    static bool SameNamedKind(JsonNode? previous, JsonNode? current) =>
        previous is JsonObject prior && current is JsonObject named && named["name"] is not null &&
        SameKind(prior, named) && JsonNode.DeepEquals(prior["name"], named["name"]);

    static IEnumerable<(JsonNode Previous, JsonNode Child)> ObjectChildren(JsonObject original, JsonObject replacement)
    {
        foreach (var (name, child) in replacement)
        {
            if (child is not null && original[name] is { } previous) yield return (previous, child);
        }
    }

    static int LocationMatch(JsonArray originals, HashSet<int> matched, (int Index, JsonNode Child, int Count) replacement)
    {
        var available = Enumerable.Range(0, originals.Count).Where(candidate => !matched.Contains(candidate));
        var match = available.FirstOrDefault(candidate => JsonNode.DeepEquals(originals[candidate], replacement.Child), -1);
        if (match >= 0) return match;
        match = NamedLocationMatch(originals, available, replacement.Child);
        if (match >= 0) return match;

        return SameKindAtPosition(originals, matched, replacement) ? replacement.Index : -1;
    }

    static int NamedLocationMatch(JsonArray originals, IEnumerable<int> available, JsonNode child) =>
        child is JsonObject named && named["name"] is not null
            ? available.FirstOrDefault(candidate => SameNamedKind(originals[candidate], named), -1)
            : -1;

    static bool SameKindAtPosition(JsonArray originals, HashSet<int> matched, (int Index, JsonNode Child, int Count) replacement) =>
        originals.Count == replacement.Count && replacement.Index < originals.Count && !matched.Contains(replacement.Index) &&
        originals[replacement.Index] is JsonObject previous && replacement.Child is JsonObject current && SameKind(previous, current);

    static IEnumerable<(SyntaxNode Child, JsonNode Json)> TypedChildren(SyntaxNode node, JsonNode json)
    {
        var descriptor = SyntaxKinds.All.Single(kind => kind.Type == node.GetType());
        foreach (var member in descriptor.Members)
        {
            if (json[member.Name] is not { } childJson) continue;
            foreach (var child in TypedMemberChildren(member.Property.GetValue(node), childJson)) yield return child;
        }
    }

    static IEnumerable<(SyntaxNode Child, JsonNode Json)> TypedMemberChildren(object? value, JsonNode json) => (value, json) switch
    {
        (SyntaxNode child, _) => [(child, json)],
        (IEnumerable children and not string, JsonArray array) => TypedCollectionChildren(children, array),
        _ => []
    };

    static IEnumerable<(SyntaxNode Child, JsonNode Json)> TypedCollectionChildren(IEnumerable children, JsonArray array)
    {
        var position = 0;
        foreach (var item in children)
        {
            if (item is SyntaxNode nested && array[position] is { } element) yield return (nested, element);
            position++;
        }
    }

    /// <summary>
    /// Carries locations across replacement JSON, without adding source metadata to the typed JSON contract.
    /// Unchanged JSON objects retain their own locations in the map. For a replaced subtree, match equal
    /// siblings first, then same-kind named siblings, and only use indexes when collection lengths agree.
    /// </summary>
    /// <param name="original"></param>
    /// <param name="replacement"></param>
    void CarrySourceLocations(JsonNode original, JsonNode replacement)
    {
        CarryPrinterMetadata(original, replacement);
        if (original is JsonObject oldObject && replacement is JsonObject newObject)
        {
            foreach (var (previous, child) in ObjectChildren(oldObject, newObject))
            {
                CarrySourceLocations(previous, child);
            }
        }
        else if (original is JsonArray oldArray && replacement is JsonArray newArray)
        {
            CarryArrayLocations(oldArray, newArray);
        }
    }

    void CarryPrinterMetadata(JsonNode original, JsonNode replacement)
    {
        if (_sourceLocations.TryGetValue(original, out var location))
        {
            _sourceLocations[replacement] = location;
        }

        if (_sourceComments.TryGetValue(original, out var comments))
        {
            _sourceComments[replacement] = comments;
        }

        if (_directiveLocations.TryGetValue(original, out var directives))
        {
            _directiveLocations[replacement] = directives;
        }

        if (_parsedAutoMapModes.TryGetValue(original, out var mode))
        {
            _parsedAutoMapModes[replacement] = mode;
        }
    }

    void CarryArrayLocations(JsonArray originals, JsonArray replacements)
    {
        var matched = new HashSet<int>();
        for (var position = 0; position < replacements.Count; position++)
        {
            if (replacements[position] is not { } child) continue;
            var match = LocationMatch(originals, matched, (position, child, replacements.Count));
            if (match < 0 || originals[match] is not { } previous) continue;
            matched.Add(match);
            CarrySourceLocations(previous, child);
        }
    }

    void CarryReplacementMetadata(SyntaxNode node, JsonNode json)
    {
        CarryReplacementRuleOrigin(node, json);
        CapturePrinterMetadata(node, json);
        foreach (var (child, childJson) in TypedChildren(node, json))
        {
            CarryReplacementMetadata(child, childJson);
        }
    }

    void CapturePrinterMetadata(SyntaxNode node, JsonNode json)
    {
        if (node.SourceComments.Length > 0)
        {
            _sourceComments[json] = node.SourceComments;
        }

        if (node.DirectiveLocations.Count > 0)
        {
            _directiveLocations[json] = node.DirectiveLocations;
        }

        if (node.ParsedAutoMapMode is { } mode)
        {
            _parsedAutoMapModes[json] = mode;
        }

        if (AuthoredPositions.IsSourcePosition(node.Location))
        {
            _sourceLocations[json] = node.Location;
        }
    }

    ApplicationSyntax RestoreSourceLocations(JsonNode json, ApplicationSyntax syntax)
    {
        Restore(json, syntax);
        return syntax;
    }

    void Restore(JsonNode json, SyntaxNode node)
    {
        if (_sourceLocations.TryGetValue(json, out var location))
        {
            // The codec has already admitted the node. Set only server-owned metadata on that decoded tree.
            typeof(SyntaxNode).GetProperty(nameof(SyntaxNode.Location))!.SetValue(node, location);
        }

        if (_sourceComments.TryGetValue(json, out var comments))
        {
            typeof(SyntaxNode).GetProperty(nameof(SyntaxNode.SourceComments))!.SetValue(node, comments);
        }

        if (_directiveLocations.TryGetValue(json, out var directives))
        {
            typeof(SyntaxNode).GetProperty(nameof(SyntaxNode.DirectiveLocations))!.SetValue(node, directives);
        }

        if (_parsedAutoMapModes.TryGetValue(json, out var mode))
        {
            typeof(SyntaxNode).GetProperty(nameof(SyntaxNode.ParsedAutoMapMode))!.SetValue(node, mode);
        }

        foreach (var (child, childJson) in TypedChildren(node, json))
        {
            Restore(childJson, child);
        }
    }
}
