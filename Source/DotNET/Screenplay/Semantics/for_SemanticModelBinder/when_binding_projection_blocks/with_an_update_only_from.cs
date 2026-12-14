// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_projection_blocks;

[PerFactSpecificationLifecycle]
public class with_an_update_only_from : given.a_projection_block_binder
{
    const string Header = "projection Orders => OrderView";
    const string Body = "from OrderPlaced key orderId";

    [Fact]
    void should_select_v82_and_preserve_the_update_only_scope_on_round_trip()
    {
        var model = BindModel(" update only");
        model.LanguageVersion.Major.ShouldEqual(82u);
        model.SemanticVersion.Major.ShouldEqual(82u);
        var bytes = SemanticModelSerializer.Serialize(model);
        var document = JsonNode.Parse(bytes)!;
        Transition(document)["updateOnly"]!.GetValue<bool>().ShouldBeTrue();
        SemanticModelSerializer.Serialize(SemanticModelSerializer.Deserialize(bytes)).ShouldEqual(bytes);
    }

    [Fact]
    void should_keep_the_existing_version_and_flat_shape_for_a_plain_handler()
    {
        var model = BindModel(string.Empty);
        model.SemanticVersion.ShouldEqual(SemanticVersion.V1);
        Projection.Scope.ShouldBeNull();
    }

    [Theory]
    [InlineData("oldVersion")]
    [InlineData("falseFlag")]
    [InlineData("parentKey")]
    [InlineData("eventSourceKey")]
    [InlineData("missingFlag")]
    void should_refuse_a_noncanonical_update_only_handler(string invalid)
    {
        var document = JsonNode.Parse(SemanticModelSerializer.Serialize(BindModel(" update only")))!;
        var transition = Transition(document);
        switch (invalid)
        {
            case "oldVersion":
                document["schemaVersion"] = 81;
                document["semanticVersion"] = "81.0";
                document["languageVersion"] = "81.0";
                break;
            case "falseFlag":
                transition["updateOnly"] = false;
                break;
            case "parentKey":
                transition["parentKey"] = transition["key"]!.DeepClone();
                break;
            case "eventSourceKey":
                transition["key"] = JsonNode.Parse("""{"kind":"value","value":{"kind":"eventSourceId"}}""");
                break;
            case "missingFlag":
                transition.AsObject().Remove("updateOnly");
                break;
        }

        Catch.Exception(() => SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(document.ToJsonString()))).ShouldBeOfExactType<InvalidSemanticContract>();
    }

    static JsonNode Transition(JsonNode document) => document["application"]!["modules"]![0]!["features"]![0]!["slices"]!.AsArray()
        .SelectMany(slice => slice!["projections"]?.AsArray() ?? []).Single()!["scope"]!["from"]![0]!;

    ExecutableSemanticModel BindModel(string suffix)
    {
        _result = BindProjection(Header, Body + suffix + "\n  label = label");
        Errors.Select(diagnostic => diagnostic.Code).ShouldBeEmpty();
        return _result.Value!.Model;
    }
}
