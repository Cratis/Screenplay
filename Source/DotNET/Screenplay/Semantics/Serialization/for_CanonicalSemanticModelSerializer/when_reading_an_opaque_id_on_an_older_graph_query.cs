// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_reading_an_opaque_id_on_an_older_graph_query : Specification
{
    UnknownPreservingSemanticDocument _document = null!;
    SemanticId _application;

    void Because()
    {
        var root = JsonNode.Parse(canonical_serialization_golden_vectors.EsmV40Bytes)!.AsObject();
        root["languageVersion"] = "40.1";
        root["semanticVersion"] = "40.1";
        var application = root["application"]!;
        application["graphQueries"]!.AsArray()[0]!["id"] = 1;
        _application = SemanticId.Parse(application["id"]!.GetValue<string>());
        root.Remove("revision");
        var computed = SemanticRevision.Compute(Encoding.UTF8.GetBytes(root.ToJsonString()));
        var rebuilt = new JsonObject
        {
            ["schema"] = root["schema"]!.DeepClone(),
            ["schemaVersion"] = root["schemaVersion"]!.DeepClone(),
            ["languageVersion"] = root["languageVersion"]!.DeepClone(),
            ["semanticVersion"] = root["semanticVersion"]!.DeepClone(),
            ["revision"] = computed.ToString(),
            ["application"] = root["application"]!.DeepClone()
        };
        _document = UnknownPreservingSemanticModelReader.Read(Encoding.UTF8.GetBytes(rebuilt.ToJsonString()), new(40, 0, 1));
    }

    [Fact] void should_preserve_the_field_under_the_application() => _document.Unknowns.Single(member => member.Path.Contains("graphQueries", StringComparison.Ordinal)).Owner.ShouldEqual(_application);
}
