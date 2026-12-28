// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder;

namespace Cratis.Screenplay.Semantics.Serialization.for_StrictSemanticDocument;

public class when_reading_incompatible_graph_projection_types : for_SemanticModelBinder.given.a_graph_projection_source
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_refuse_a_document_with_an_incompatible_graph_source(bool key)
    {
        var model = Compile(when_checking_graph_projection_types.Source);
        var document = JsonNode.Parse(SemanticModelSerializer.Serialize(model))!.AsObject();
        var handler = document["application"]!["graphProjections"]![0]!["nodes"]![0]!["handlers"]![0]!;
        var mappings = handler["mappings"]!.AsArray();
        var name = mappings.Single(mapping => (string?)mapping!["name"] == "label")!["source"]!.DeepClone();
        if (key)
        {
            handler["key"] = name;
        }
        else
        {
            mappings.Single(mapping => (string?)mapping!["name"] == "age")!["source"] = name;
        }

        var bytes = for_UnknownPreservingSemanticModelReader.given.documents.Seal(document);
        Catch.Exception(() => StrictSemanticDocument.Read(bytes)).ShouldBeOfExactType<InvalidSemanticContract>();
    }

    [Theory]
    [InlineData("eventSourceId", true)]
    [InlineData("occurred", false)]
    void should_check_an_event_context_key_only_when_its_type_is_known(string path, bool accepted)
    {
        var model = Compile(when_checking_graph_projection_types.Source);
        var document = JsonNode.Parse(SemanticModelSerializer.Serialize(model))!.AsObject();
        var handler = document["application"]!["graphProjections"]![0]!["nodes"]![0]!["handlers"]![0]!;
        handler["key"] = new JsonObject { ["kind"] = "eventContext", ["path"] = path };

        var bytes = for_UnknownPreservingSemanticModelReader.given.documents.Seal(document);
        var failure = Catch.Exception(() => StrictSemanticDocument.Read(bytes));
        (failure is null).ShouldEqual(accepted);
        if (!accepted) failure.ShouldBeOfExactType<InvalidSemanticContract>();
    }
}
