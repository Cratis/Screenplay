// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_round_tripping_the_v66_golden : Specification
{
    byte[] _bytes;
    ExecutableSemanticModel _model;

    void Because()
    {
        golden_vector_regeneration.RegenerateWhenRequested();
        _bytes = canonical_serialization_golden_vectors.EsmV66Bytes;
        _model = SemanticModelSerializer.Deserialize(_bytes);
    }

    [Fact] void should_pin_the_golden() => _bytes.ShouldEqual(SemanticModelSerializer.Serialize(canonical_serialization_golden_vectors.CreateSemanticModelV66()));
    [Fact] void should_round_trip_strictly() => SemanticModelSerializer.Serialize(_model).ShouldEqual(_bytes);
    [Fact] void should_select_v66() => _model.SemanticVersion.ShouldEqual(SemanticVersion.V66);
    [Fact] void should_select_language_v66() => _model.LanguageVersion.ShouldEqual(LanguageVersion.V66);

    [Theory]
    [InlineData("missing")]
    [InlineData("repeated")]
    [InlineData("null")]
    [InlineData("type")]
    void should_refuse_invalid_fixed_arguments_at_admission(string change)
    {
        var application = _model.Application;
        var module = application.Modules.Single(module => module.Name == "ProjectLists");
        var feature = module.Features.Single();
        var slice = feature.Slices.Single();
        var screen = slice.Screens.Single();
        var data = screen.Data.Single();
        var filter = data.Filters.Single();
        var supplied = change switch
        {
            "missing" => [filter with { Filter = data.Query }],
            "repeated" => [filter, filter],
            "null" => [filter with { Value = SemanticValue.Null }],
            _ => data.Filters.SetItem(0, filter with { Value = SemanticValue.Text("false") })
        };
        var amended = slice with { Screens = [screen with { Data = [data with { Filters = supplied }] }] };
        var invalid = application with
        {
            Modules = application.Modules.Replace(module, module with { Features = [feature with { Slices = [amended] }] })
        };
        Assert.Throws<InvalidSemanticContract>(() => ExecutableSemanticModel.Create(LanguageVersion.V66, SemanticVersion.V66, invalid));
    }

    [Fact]
    void should_refuse_a_fixed_filter_read_as_v65()
    {
        var json = JsonNode.Parse(_bytes)!;
        json["schemaVersion"] = 65;
        json["languageVersion"] = "65.0";
        json["semanticVersion"] = "65.0";
        Assert.Throws<InvalidSemanticContract>(() => SemanticModelSerializer.Deserialize(JsonSerializer.SerializeToUtf8Bytes(json)));
    }
}
