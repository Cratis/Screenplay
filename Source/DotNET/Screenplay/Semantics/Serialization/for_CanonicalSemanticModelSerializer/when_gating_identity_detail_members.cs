// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_gating_identity_detail_members : Specification
{
    ExecutableSemanticModel _model;
    SemanticReadModel _office;
    SemanticIdentityDetailExpression _source;

    void Establish()
    {
        _model = query_filter_source.Compile("""
            identity
              department String from claim "department"
              office Office optional from query MyOffice by $identity.id

            module Projects
              feature Registration
                slice StateChange RegisterProject
                  command RegisterProject
                    projectId Uuid identifier
                    produces ProjectRegistered
                      for projectId
                      officeName = $identity.office.name
                  event ProjectRegistered
                    officeName String
                slice StateView FindOffice
                  readmodel Office
                    name String
                    tags String[]
                    person String
                  query MyOffice => Office optional
                    by person String
            """).Model;
        _office = Slices(_model.Application).SelectMany(slice => slice.ReadModels).Single();
        _source = (SemanticIdentityDetailExpression)Slices(_model.Application).SelectMany(slice => slice.Commands).Single().Produces.Single().Mappings.Single().Source;
    }

    [Fact]
    void should_round_trip_the_member()
    {
        var bytes = SemanticModelSerializer.Serialize(_model);

        SemanticModelSerializer.Serialize(SemanticModelSerializer.Deserialize(bytes)).ShouldEqual(bytes);
        UnknownPreservingSemanticModelReader.Read(bytes, new EsmAdmissionRange(90, 0, 0)).CopyBytes().ShouldEqual(bytes);
    }

    [Fact]
    void should_read_the_member_only_from_v90()
    {
        using var document = JsonDocument.Parse(SemanticModelSerializer.Serialize(_model));
        var json = document.RootElement.GetProperty("application").GetProperty("modules")[0].GetProperty("features")[0].GetProperty("slices")
            .EnumerateArray().SelectMany(slice => slice.GetProperty("commands").EnumerateArray()).Single()
            .GetProperty("produces")[0].GetProperty("mappings")[0].GetProperty("source").GetRawText();

        json.ShouldContain($"\"property\":\"{_source.Member}\"");
        Expression(json, 90).ShouldEqual(_source);
        foreach (var version in EsmSchemaV89Support.SemanticVersions.Where(version => version.IsAtLeast(SemanticVersion.V81)))
        {
            ShouldBeRefused(() => Expression(json, version.Major));
        }
    }

    [Theory]
    [InlineData(87)]
    [InlineData(88)]
    [InlineData(89)]
    void should_refuse_a_complete_model_marked_below_v90(uint major)
    {
        var bytes = SemanticModelSerializer.Serialize(_model);

        // Proves the sealing itself is faithful, so the refusals below can only come from the version.
        Seal(bytes, 90).ShouldEqual(bytes);
        var downgraded = Seal(bytes, major);
        ShouldBeRefused(() => SemanticModelSerializer.Deserialize(downgraded));
        ShouldBeRefused(() => UnknownPreservingSemanticModelReader.Read(downgraded, new EsmAdmissionRange(major, 0, 0)));
        ShouldBeRefused(() => ExecutableSemanticModel.Create(new(major, 0), new(major, 0), _model.Application));
    }

    [Fact]
    void should_refuse_to_write_the_member_below_v90()
    {
        SemanticModelCanonicalJson.SerializeWithoutRevision(LanguageVersion.V90, SemanticVersion.V90, _model.Application).ShouldNotBeEmpty();
        ShouldBeRefused(() => SemanticModelCanonicalJson.SerializeWithoutRevision(LanguageVersion.V89, SemanticVersion.V89, _model.Application));
    }

    [Fact]
    void should_refuse_a_v90_model_without_a_member()
    {
        var department = _model.Application.Identity!.Details.Single(detail => detail.Name == "department");

        Catch.Exception(() => Create(new(department.Name, department.Type))).Message.ShouldContain("must map a member of an identity detail");
    }

    [Fact]
    void should_refuse_a_member_of_an_unknown_detail() => ShouldBeRefused(() => Create(_source with { Detail = "branch" }));

    [Fact]
    void should_refuse_a_source_that_does_not_match_the_declared_member()
    {
        var tags = _office.Properties.Single(property => property.Name == "tags");
        var foreign = Slices(_model.Application).SelectMany(slice => slice.Events).Single().Properties.Single();

        // Proves replacing the source is faithful, so the refusals below can only come from the changed source.
        Create(_source).Revision.ShouldEqual(_model.Revision);
        ShouldBeRefused(() => Create(_source with { Type = _source.Type with { IsOptional = true } }));
        ShouldBeRefused(() => Create(_source with { Member = foreign.Id }));
        ShouldBeRefused(() => Create(_source with { Member = default(SemanticId) }));
        ShouldBeRefused(() => Create(_source with { Detail = "department" }));
        ShouldBeRefused(() => Create(new("office", tags.Type) { Member = tags.Id }));
    }

    [Theory]
    [InlineData(" pii", true)]
    [InlineData("", false)]
    void should_only_let_an_unprotected_property_take_a_member_without_personal_data(string protection, bool refused)
    {
        var model = query_filter_source.Compile($"""
            concept EmailAddress : String{protection}

            identity
              office Office optional from query MyOffice by $identity.id

            module Projects
              feature Registration
                slice StateChange RegisterProject
                  command RegisterProject
                    projectId Uuid identifier
                    produces ProjectRegistered
                      for projectId
                      email = $identity.office.email
                  event ProjectRegistered
                    email EmailAddress
                slice StateView FindOffice
                  readmodel Office
                    email EmailAddress
                    person String
                  query MyOffice => Office optional
                    by person String
            """).Model;
        var module = model.Application.Modules.Single();
        var feature = module.Features.Single();
        var slice = feature.Slices.Single(candidate => !candidate.Events.IsEmpty);
        var registered = slice.Events.Single();
        var email = registered.Properties.Single();
        var unprotected = email with { Type = SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text) };
        var changed = slice with { Events = [registered with { Properties = [unprotected] }] };
        var application = model.Application with
        {
            Modules = [module with { Features = [feature with { Slices = feature.Slices.Replace(slice, changed) }] }]
        };

        var failure = Catch.Exception(() => ExecutableSemanticModel.Create(model.LanguageVersion, model.SemanticVersion, application));

        if (refused) failure.ShouldBeOfExactType<InvalidSemanticContract>();
        else failure.ShouldBeNull();
    }

    static IEnumerable<SemanticSlice> Slices(SemanticApplication application) => application.Modules.Single().Features.Single().Slices;

    static void ShouldBeRefused(Action action) => Catch.Exception(action).ShouldBeOfExactType<InvalidSemanticContract>();

    static SemanticExpression Expression(string json, uint version)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        reader.Read();
        return SemanticModelRead.Expression(ref reader, version);
    }

    static byte[] Seal(byte[] original, uint major)
    {
        var root = JsonNode.Parse(original)!.AsObject();
        root["schemaVersion"] = major;
        root["languageVersion"] = $"{major}.0";
        root["semanticVersion"] = $"{major}.0";
        root.Remove("revision");
        var revision = SemanticRevision.Compute(Encoding.UTF8.GetBytes(root.ToJsonString()));
        root.Insert(root.IndexOf("semanticVersion") + 1, "revision", revision.ToString());
        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }

    ExecutableSemanticModel Create(SemanticIdentityDetailExpression source)
    {
        var module = _model.Application.Modules.Single();
        var feature = module.Features.Single();
        var slice = feature.Slices.Single(candidate => !candidate.Commands.IsEmpty);
        var command = slice.Commands.Single();
        var produced = command.Produces.Single();
        var changed = command with { Produces = [produced with { Mappings = [produced.Mappings.Single() with { Source = source }] }] };
        return ExecutableSemanticModel.Create(_model.LanguageVersion, _model.SemanticVersion, _model.Application with
        {
            Modules = [module with { Features = [feature with { Slices = feature.Slices.Replace(slice, slice with { Commands = [changed] }) }] }]
        });
    }
}
