// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_serializing_stream_id_prefixes : Specification
{
    const string InvalidPrefix = "A stream id prefix requires a stream key and nonempty Unicode NFC text without control characters.";

    [Fact]
    void should_bind_the_prefixed_model_at_v89()
    {
        var model = canonical_serialization_golden_vectors.CreateSemanticModelV89();
        (model.LanguageVersion, model.SemanticVersion).ShouldEqual((LanguageVersion.V89, SemanticVersion.V89));
    }

    [Fact]
    void should_keep_the_version_and_bytes_when_no_prefix_is_declared()
    {
        var model = canonical_serialization_golden_vectors.BindStreamPrefixGolden(includePrefixes: false);
        var previous = ExecutableSemanticModel.Create(LanguageVersion.V86, SemanticVersion.V86, model.Application);

        SemanticModelSerializer.Serialize(model).ShouldEqual(SemanticModelSerializer.Serialize(previous));
    }

    [Fact]
    void should_refuse_the_prefix_as_an_unknown_member_in_v86()
    {
        var model = canonical_serialization_golden_vectors.BindStreamPrefixGolden(includePrefixes: false);
        var root = JsonNode.Parse(SemanticModelSerializer.Serialize(model))!;
        TextStream(root)["streamIdPrefix"] = "note:";

        var error = Catch.Exception(() => SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(root.ToJsonString())));
        error.ShouldBeOfExactType<InvalidSemanticContract>();
        error.Message.ShouldEqual("Unknown property 'streamIdPrefix' in event stream.");
    }

    [Theory]
    [InlineData("", true, InvalidPrefix)]
    [InlineData("note:\t", true, InvalidPrefix)]
    [InlineData("e\u0301", true, "Canonical JSON field 'streamIdPrefix' must use Unicode NFC text.")]
    [InlineData("note:", false, InvalidPrefix)]
    void should_refuse_an_invalid_prefix_in_v89(string prefix, bool keyed, string message)
    {
        var root = JsonNode.Parse(SemanticModelSerializer.Serialize(canonical_serialization_golden_vectors.CreateSemanticModelV89()))!;
        var stream = TextStream(root);
        stream["streamIdPrefix"] = prefix;
        if (!keyed) stream.Remove("streamIdType");

        var error = Catch.Exception(() => SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(root.ToJsonString())));
        error.ShouldBeOfExactType<InvalidSemanticContract>();
        error.Message.ShouldEqual(message);
    }

    static JsonObject TextStream(JsonNode root) => root["application"]!["eventSources"]![0]!["streams"]!.AsArray().OfType<JsonObject>()
        .Single(stream => stream["name"]!.GetValue<string>() == "Notes");
}
