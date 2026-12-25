// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.Conformance;

/// <summary>
/// Assigns every identity the canonical semantic model defines a structural key, which is the path of the object that defines it.
/// </summary>
/// <remarks>
/// An object whose <c language="text">id</c> is a semantic or application identity defines a key. Its <c language="text">contractId</c>, when it has one, maps to
/// the same key with <c language="text">#contract</c> appended. The key is the object's normalised path: set elements are named by
/// <see cref="SemanticSiblingSegments"/> and ordered elements by position.
/// </remarks>
internal sealed class SemanticStructuralKeys
{
    readonly Dictionary<string, string> _keys = new(StringComparer.Ordinal);

    SemanticStructuralKeys()
    {
    }

    /// <summary>
    /// Assigns the keys of a canonical semantic model.
    /// </summary>
    /// <param name="root">The root of the canonical JSON.</param>
    /// <returns>The assigned keys.</returns>
    public static SemanticStructuralKeys Assign(JsonElement root)
    {
        var keys = new SemanticStructuralKeys();
        keys.VisitObject(root, string.Empty, string.Empty);
        return keys;
    }

    /// <summary>
    /// Gets the segments of a set by the name each element carries.
    /// </summary>
    /// <param name="elements">The elements.</param>
    /// <param name="nameProperty">The property holding the name.</param>
    /// <returns>The segments.</returns>
    public static SemanticSegment[] Named(IReadOnlyList<JsonElement> elements, string nameProperty) =>
        SemanticSiblingSegments.Assign(elements, element => SemanticSiblingSegments.StringProperty(element, nameProperty));

    /// <summary>
    /// Finds the key an identity maps to.
    /// </summary>
    /// <param name="identity">The identity text.</param>
    /// <param name="key">The key when the identity is defined.</param>
    /// <returns><see langword="true"/> when the identity is defined; otherwise, <see langword="false"/>.</returns>
    public bool TryResolve(string identity, out string key) => _keys.TryGetValue(identity, out key!);

    static SemanticSegment[] ArraySegments(JsonElement[] elements, SemanticArrayRule rule) => rule.Kind switch
    {
        SemanticArrayKind.Ordered => [.. elements.Select((_, index) => new SemanticSegment(index.ToString(System.Globalization.CultureInfo.InvariantCulture), false))],
        SemanticArrayKind.ReferenceSet => SemanticSiblingSegments.Assign(elements, _ => null),
        _ => Named(elements, rule.KeyProperty ?? "name"),
    };

    void RegisterDefinitions(JsonElement element, string path)
    {
        var id = SemanticSiblingSegments.StringProperty(element, "id");
        if (SemanticIdentityText.IsDefinition(id))
        {
            Define(id!, path);
            if (SemanticSiblingSegments.StringProperty(element, "contractId") is { } contractId)
            {
                Define(contractId, $"{path}#contract");
            }
        }
    }

    void VisitObject(JsonElement element, string path, string owner)
    {
        RegisterDefinitions(element, path);
        if (owner == "queries" && element.TryGetProperty("tones", out var tone) &&
            SemanticSiblingSegments.StringProperty(tone, "field") is { } field &&
            SemanticId.TryParse(SemanticSiblingSegments.StringProperty(element, "id"), out var query))
        {
            Define(SemanticQueryTone.ResultFieldId(query, field).ToString(), $"{path}/tones/words");
            Define(SemanticQueryTone.ResultFieldId(query, field + "Tone").ToString(), $"{path}/tones/severity");
        }
        if (owner == "queries") DefineComputedFields(element, path);
        foreach (var member in element.EnumerateObject())
        {
            VisitMember(member, $"{path}/{member.Name}", owner);
        }
    }

    void DefineComputedFields(JsonElement element, string path)
    {
        if (!element.TryGetProperty("computedFields", out var fields) || fields.ValueKind != JsonValueKind.Array ||
            !SemanticId.TryParse(SemanticSiblingSegments.StringProperty(element, "id"), out var query))
        {
            return;
        }

        foreach (var field in fields.EnumerateArray().Select(field => SemanticSiblingSegments.StringProperty(field, "field")).OfType<string>())
        {
            Define(SemanticQueryComputedField.ResultFieldId(query, field).ToString(), $"{path}/computedFields/{field}");
        }
    }

    void VisitMember(JsonProperty member, string path, string owner)
    {
        switch (member.Value.ValueKind)
        {
            case JsonValueKind.Object:
                VisitObject(member.Value, path, member.Name);
                break;
            case JsonValueKind.Array:
                VisitArray(member, path, SemanticArrayClassification.Require(owner, member.Name, path));
                break;
        }
    }

    void VisitArray(JsonProperty member, string path, SemanticArrayRule rule)
    {
        var elements = member.Value.EnumerateArray().ToArray();
        var segments = ArraySegments(elements, rule);

        for (var index = 0; index < elements.Length; index++)
        {
            var elementPath = $"{path}[{segments[index].Value}]";
            if (elements[index].ValueKind == JsonValueKind.Object)
            {
                VisitObject(elements[index], elementPath, member.Name);
            }
        }
    }

    void Define(string identity, string key)
    {
        if (!_keys.TryAdd(identity, key))
        {
            throw new SemanticNormalizationFailed(key, $"the identity '{identity}' is defined more than once");
        }
    }
}
