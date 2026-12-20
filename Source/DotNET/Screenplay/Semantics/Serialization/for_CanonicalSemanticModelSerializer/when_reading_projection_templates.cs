// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.given;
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
    [InlineData("${", "")]
    [InlineData("\\${", "")]
    [InlineData("$", "{")]
    [InlineData("\\", null)]
    [InlineData(null, null)]
    void should_refuse_parts_that_cannot_be_lowered_portably(string? firstText, string? secondText)
    {
        var model = canonical_serialization_golden_vectors.CreateSemanticModelV68();
        var module = model.Application.Modules.Single();
        var feature = module.Features.Single();
        var view = feature.Slices.Single(slice => !slice.Projections.IsEmpty);
        var projection = view.Projections.Single();
        var scope = projection.Scope!;
        var handler = scope.From.Single();
        var mapping = handler.Mappings.Single();
        var parts = new SemanticProjectionTemplate([
            new(firstText, firstText is null ? new SemanticProjectionEventContextValue("occurred") : null),
            new(secondText, secondText is null ? SemanticProjectionValue.EventSourceIdentity : null)
        ]);
        var changedHandler = handler with { Mappings = [mapping with { Source = parts }] };
        var changedProjection = projection with { Scope = scope with { From = [changedHandler] } };
        var slices = feature.Slices.Replace(view, view with { Projections = [changedProjection] });
        var application = model.Application with { Modules = [module with { Features = [feature with { Slices = slices }] }] };

        Catch.Exception(() => ExecutableSemanticModel.Create(model.LanguageVersion, model.SemanticVersion, application))
            .ShouldBeOfExactType<InvalidSemanticContract>();
    }

    [Fact]
    void should_reject_a_template_assigning_an_enum_property()
    {
        var model = query_filter_source.Compile(
            """
            concept ContactLabel : String
            module Contacts
              feature Registration
                slice StateChange Register
                  event Registered
                    label String
                slice StateView Browse
                  readmodel Contact
                    id String key
                    label ContactLabel
                  projection Contacts => Contact
                    from Registered
                      label = `${label}`
            """).Model;
        var bytes = SemanticModelSerializer.Serialize(model);
        StrictSemanticDocument.Read(bytes).CopyBytes().ShouldEqual(bytes);
        var root = JsonNode.Parse(bytes)!.AsObject();
        root["application"]!["concepts"]![0]!["values"] = new JsonArray("open", "closed");

        var enumContract = for_UnknownPreservingSemanticModelReader.given.documents.Seal(root);
        Catch.Exception(() => StrictSemanticDocument.Read(enumContract)).ShouldBeOfExactType<InvalidSemanticContract>();
    }

    [Fact]
    void should_reject_a_template_event_property_with_an_unsafe_name()
    {
        var root = JsonNode.Parse(canonical_serialization_golden_vectors.EsmV68Bytes)!;
        var slices = root["application"]!["modules"]![0]!["features"]![0]!["slices"]!.AsArray();
        var @event = slices.Single(slice => slice!["events"] is JsonArray { Count: > 0 })!["events"]![0]!;
        @event["properties"]![0]!["name"] = "label}${timestamp";

        var bytes = for_UnknownPreservingSemanticModelReader.given.documents.Seal(root.AsObject());
        Catch.Exception(() => StrictSemanticDocument.Read(bytes)).ShouldBeOfExactType<InvalidSemanticContract>();
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("[{}]")]
    [InlineData(/*lang=json,strict*/ "[{\"text\":\"prefix\",\"value\":{\"kind\":\"eventSourceIdentity\"}}]")]
    [InlineData(/*lang=json,strict*/ "[{\"value\":{\"kind\":\"template\",\"parts\":[{\"text\":\"nested\"}]}}]")]
    [InlineData(/*lang=json,strict*/ "[{\"value\":{\"kind\":\"literal\",\"value\":\"literal\"}}]")]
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
