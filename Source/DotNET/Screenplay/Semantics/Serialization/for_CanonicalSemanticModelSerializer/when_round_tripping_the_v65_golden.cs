// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_round_tripping_the_v65_golden : Specification
{
    byte[] _bytes;
    ExecutableSemanticModel _model;

    void Because()
    {
        golden_vector_regeneration.RegenerateWhenRequested();
        _bytes = canonical_serialization_golden_vectors.EsmV65Bytes;
        _model = SemanticModelSerializer.Deserialize(_bytes);
    }

    [Fact] void should_pin_the_golden() => _bytes.ShouldEqual(SemanticModelSerializer.Serialize(canonical_serialization_golden_vectors.CreateSemanticModelV65()));
    [Fact] void should_round_trip_strictly() => SemanticModelSerializer.Serialize(_model).ShouldEqual(_bytes);
    [Fact] void should_select_v65() => _model.SemanticVersion.ShouldEqual(SemanticVersion.V65);
    [Fact] void should_select_language_v65() => _model.LanguageVersion.ShouldEqual(LanguageVersion.V65);

    [Fact]
    void should_refuse_a_bound_title_read_as_v64()
    {
        var json = JsonNode.Parse(_bytes)!;
        json["schemaVersion"] = 64;
        json["languageVersion"] = "64.0";
        json["semanticVersion"] = "64.0";
        Assert.Throws<InvalidSemanticContract>(() => SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(json.ToJsonString())));
    }

    [Fact]
    void should_refuse_a_title_pointing_to_an_unknown_property()
    {
        var altered = Encoding.UTF8.GetString(_bytes).Replace("\"property\":\"name\"}", "\"property\":\"missing\"}", StringComparison.Ordinal);
        Assert.NotEqual(Encoding.UTF8.GetString(_bytes), altered);
        Assert.Throws<InvalidSemanticContract>(() => SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(altered)));
    }
}
