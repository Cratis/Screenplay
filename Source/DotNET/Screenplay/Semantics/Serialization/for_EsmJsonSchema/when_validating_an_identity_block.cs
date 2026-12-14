// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.Serialization.for_EsmJsonSchema.given;
using Xunit;

namespace Cratis.Screenplay.Semantics.Serialization.for_EsmJsonSchema;

public class when_validating_an_identity_block : Specification
{
    JsonObject _golden = null!;
    json_schema_validator _validator = null!;

    void Establish()
    {
        var (_, _, document) = published_esm_schemas.Documents().First(document => document.Version == SemanticVersion.V81);
        _golden = JsonNode.Parse(document.GetRawText())!.AsObject();
        _validator = new(JsonElement.Parse(EsmJsonSchema.For(SemanticVersion.V81)));
    }

    [Theory]
    [InlineData("identity")]
    [InlineData("details")]
    void should_require_an_identity_block_and_its_details(string member)
    {
        var copy = _golden.DeepClone().AsObject();
        var application = copy["application"]!.AsObject();
        var owner = member == "identity" ? application : application["identity"]!.AsObject();
        owner.Remove(member).ShouldBeTrue();

        Errors(copy).ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData(0, "claim")]
    [InlineData(1, "query")]
    [InlineData(1, "by")]
    [InlineData(2, "requirementId")]
    void should_require_the_fields_of_each_source(int detail, string member)
    {
        var copy = _golden.DeepClone().AsObject();
        Source(copy, detail).Remove(member).ShouldBeTrue();

        Errors(copy).ShouldNotBeEmpty();
    }

    [Fact]
    void should_refuse_a_detail_without_a_source()
    {
        var copy = _golden.DeepClone().AsObject();
        copy["application"]!["identity"]!["details"]![0]!.AsObject().Remove("source").ShouldBeTrue();

        Errors(copy).ShouldNotBeEmpty();
    }

    [Fact]
    void should_refuse_mixed_source_forms()
    {
        var copy = _golden.DeepClone().AsObject();
        Source(copy, 0)["requirementId"] = Source(copy, 2)["requirementId"]!.DeepClone();

        Errors(copy).ShouldNotBeEmpty();
    }

    [Fact]
    void should_refuse_an_unknown_source_kind()
    {
        var copy = _golden.DeepClone().AsObject();
        Source(copy, 0)["kind"] = "unknown";

        Errors(copy).ShouldNotBeEmpty();
    }

    static JsonObject Source(JsonObject document, int detail) => document["application"]!["identity"]!["details"]![detail]!["source"]!.AsObject();

    IReadOnlyList<string> Errors(JsonObject document) => _validator.Validate(JsonElement.Parse(document.ToJsonString()));
}
#endif
