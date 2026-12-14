// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_reading_unknown_fields_on_operation_identities : Specification
{
    UnknownPreservingSemanticDocument _document = null!;
    SemanticId _performedQuery;
    SemanticId _graphQuery;

    void Because()
    {
        var root = JsonNode.Parse(canonical_serialization_golden_vectors.EsmV79Bytes)!;
        root["languageVersion"] = "79.1";
        root["semanticVersion"] = "79.1";
        var application = root["application"]!;
        var slice = FindSlice(application["modules"]!.AsArray());
        var performed = slice["performedQueries"]!.AsArray()[0]!;
        performed["zFuture"] = 1;
        var graph = application["graphQueries"]!.AsArray()[0]!;
        graph["zFuture"] = 1;
        _performedQuery = SemanticId.Parse(performed["id"]!.GetValue<string>());
        _graphQuery = SemanticId.Parse(graph["id"]!.GetValue<string>());
        var revision = root.AsObject();
        revision.Remove("revision");
        var computed = SemanticRevision.Compute(Encoding.UTF8.GetBytes(root.ToJsonString()));
        var rebuilt = new JsonObject { ["schema"] = root["schema"]!.DeepClone(), ["schemaVersion"] = root["schemaVersion"]!.DeepClone(), ["languageVersion"] = root["languageVersion"]!.DeepClone(), ["semanticVersion"] = root["semanticVersion"]!.DeepClone(), ["revision"] = computed.ToString(), ["application"] = root["application"]!.DeepClone() };
        _document = UnknownPreservingSemanticModelReader.Read(Encoding.UTF8.GetBytes(rebuilt.ToJsonString()), new(79, 0, 1));
    }

    static JsonNode FindSlice(JsonArray modules)
    {
        foreach (var module in modules)
        {
            foreach (var feature in module!["features"]!.AsArray())
            {
                foreach (var slice in feature!["slices"]!.AsArray())
                {
                    if (slice!["performedQueries"] is JsonArray) return slice;
                }
            }
        }

        throw new InvalidOperationException("No slice lists performed queries.");
    }

    [Fact] void should_attribute_the_performed_query_field_to_the_query() => _document.Unknowns.Single(member => member.Path.Contains("performedQueries", StringComparison.Ordinal)).Owner.ShouldEqual(_performedQuery);
    [Fact] void should_attribute_the_graph_query_field_to_the_query() => _document.Unknowns.Single(member => member.Path.Contains("graphQueries", StringComparison.Ordinal)).Owner.ShouldEqual(_graphQuery);
}
