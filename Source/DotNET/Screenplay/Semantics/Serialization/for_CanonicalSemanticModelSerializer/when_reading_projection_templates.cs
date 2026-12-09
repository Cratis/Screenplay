// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_reading_projection_templates : Specification
{
    [Fact]
    void should_admit_the_v68_shape_for_execution_and_inspection()
    {
        var bytes = canonical_serialization_golden_vectors.EsmV68Bytes;
        SemanticModelSerializer.Serialize(SemanticModelSerializer.Deserialize(bytes)).ShouldEqual(bytes);
        var inspection = UnknownPreservingSemanticModelReader.Read(bytes, new(68, 0, 0));
        inspection.CopyBytes().ShouldEqual(bytes);
        inspection.Unknowns.ShouldBeEmpty();
    }

    [Fact]
    void should_refuse_a_template_in_a_v67_model()
    {
        var application = canonical_serialization_golden_vectors.CreateSemanticModelV68().Application;
        Catch.Exception(() => ExecutableSemanticModel.Create(LanguageVersion.V67, SemanticVersion.V67, application))
            .ShouldBeOfExactType<InvalidSemanticContract>();
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("[{}]")]
    [InlineData("[{\"text\":\"prefix\",\"value\":{\"kind\":\"eventSourceIdentity\"}}]")]
    [InlineData("[{\"value\":{\"kind\":\"template\",\"parts\":[{\"text\":\"nested\"}]}}]")]
    [InlineData("[{\"value\":{\"kind\":\"literal\",\"value\":\"literal\"}}]")]
    void should_reject_malformed_parts(string parts)
    {
        var root = JsonNode.Parse(canonical_serialization_golden_vectors.EsmV68Bytes)!;
        var view = root["application"]!["modules"]![0]!["features"]![0]!["slices"]!.AsArray()
            .Single(slice => slice!["projections"] is JsonArray { Count: > 0 })!;
        var mapping = view["projections"]![0]!["scope"]!["from"]![0]!["mappings"]![0]!;
        mapping["source"]!["parts"] = JsonNode.Parse(parts);
        var bytes = Encoding.UTF8.GetBytes(root.ToJsonString());
        Catch.Exception(() => SemanticModelSerializer.Deserialize(bytes)).ShouldBeOfExactType<InvalidSemanticContract>();
    }
}
