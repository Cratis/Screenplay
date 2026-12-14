// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

public static partial class SemanticModelCanonicalJson
{
    static void WriteIdentity(Utf8JsonWriter writer, SemanticIdentity identity)
    {
        writer.WritePropertyName("identity");
        writer.WriteStartObject();
        if (identity.Description is not null) CanonicalJson.WriteString(writer, "description", identity.Description);
        WriteArray(writer, "details", identity.Details, WriteIdentityDetail);
        writer.WriteEndObject();
    }

    static void WriteIdentityDetail(Utf8JsonWriter writer, SemanticIdentityDetail detail)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "name", detail.Name);
        writer.WritePropertyName("type");
        WriteTypeReference(writer, detail.Type);
        writer.WritePropertyName("source");
        writer.WriteStartObject();
        switch (detail.Source)
        {
            case SemanticClaimIdentitySource claim:
                writer.WriteString("kind", "claim");
                CanonicalJson.WriteString(writer, "claim", claim.Claim);
                break;
            case SemanticQueryIdentitySource query:
                writer.WriteString("kind", "query");
                writer.WriteString("query", query.Query.ToString());
                writer.WritePropertyName("by");
                WriteContextOperand(writer, query.By);
                break;
            case SemanticCodeIdentitySource code:
                writer.WriteString("kind", "code");
                CanonicalJson.WriteString(writer, "requirementId", code.RequirementId);
                break;
            default: throw new InvalidSemanticContract("Unknown identity source.");
        }

        writer.WriteEndObject();
        writer.WriteEndObject();
    }
}

internal static partial class SemanticModelRead
{
    static SemanticIdentity ReadIdentity(ref Utf8JsonReader reader)
    {
        var seen = NewSeen();
        string? description = null;
        ImmutableArray<SemanticIdentityDetail> details = default;
        while (NextProperty(ref reader, seen, "identity") is { } property)
        {
            switch (property)
            {
                case "description": description = String(ref reader, property); break;
                case "details": details = Array(ref reader, ReadIdentityDetail, property); break;
                default: throw Unknown(property, "identity");
            }
        }

        Required(!details.IsDefault, "identity");
        return new(description, details);
    }

    static SemanticIdentityDetail ReadIdentityDetail(ref Utf8JsonReader reader)
    {
        Object(ref reader, "identity detail");
        var seen = NewSeen();
        string? name = null;
        SemanticTypeReference? type = null;
        SemanticIdentitySource? source = null;
        while (NextProperty(ref reader, seen, "identity detail") is { } property)
        {
            switch (property)
            {
                case "name": name = String(ref reader, property); break;
                case "type": type = Nested(ref reader, TypeReference, property); break;
                case "source": source = Nested(ref reader, ReadIdentitySource, property); break;
                default: throw Unknown(property, "identity detail");
            }
        }

        Required(name is not null && type is not null && source is not null, "identity detail");
        return new(name!, type!, source!);
    }

    static SemanticIdentitySource ReadIdentitySource(ref Utf8JsonReader reader)
    {
        var seen = NewSeen();
        string? kind = null;
        string? claim = null;
        SemanticId? query = null;
        SemanticContextOperand? by = null;
        string? requirement = null;
        while (NextProperty(ref reader, seen, "identity source") is { } property)
        {
            switch (property)
            {
                case "kind": kind = String(ref reader, property); break;
                case "claim": claim = String(ref reader, property); break;
                case "query": query = SemanticId.Parse(String(ref reader, property)); break;
                case "by": by = Nested(ref reader, IdentityQueryKey, property); break;
                case "requirementId": requirement = String(ref reader, property); break;
                default: throw Unknown(property, "identity source");
            }
        }

        return kind switch
        {
            "claim" when seen.Count == 2 && claim is not null => new SemanticClaimIdentitySource(claim),
            "query" when seen.Count == 3 && query is { } id && by is not null => new SemanticQueryIdentitySource(id, by),
            "code" when seen.Count == 2 && requirement is { } id => new SemanticCodeIdentitySource(id),
            _ => throw new InvalidSemanticContract("Invalid identity source.")
        };
    }
}
