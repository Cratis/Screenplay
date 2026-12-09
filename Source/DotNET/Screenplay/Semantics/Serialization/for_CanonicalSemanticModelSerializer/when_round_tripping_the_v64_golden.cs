// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_round_tripping_the_v64_golden : Specification
{
    byte[] _bytes;
    ExecutableSemanticModel _model;

    void Because()
    {
        golden_vector_regeneration.RegenerateWhenRequested();
        _bytes = canonical_serialization_golden_vectors.EsmV64Bytes;
        _model = SemanticModelSerializer.Deserialize(_bytes);
    }

    [Fact] void should_pin_the_golden() => _bytes.ShouldEqual(SemanticModelSerializer.Serialize(canonical_serialization_golden_vectors.CreateSemanticModelV64()));
    [Fact] void should_round_trip_strictly() => SemanticModelSerializer.Serialize(_model).ShouldEqual(_bytes);
    [Fact] void should_select_v64() => _model.SemanticVersion.ShouldEqual(SemanticVersion.V64);
    [Fact] void should_select_language_v64() => _model.LanguageVersion.ShouldEqual(LanguageVersion.V64);

    [Fact]
    void should_refuse_a_query_tone_read_as_v63()
    {
        var json = JsonNode.Parse(_bytes)!;
        json["schemaVersion"] = 63;
        json["languageVersion"] = "63.0";
        json["semanticVersion"] = "63.0";
        Assert.Throws<InvalidSemanticContract>(() => SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(json.ToJsonString())));
    }
}
