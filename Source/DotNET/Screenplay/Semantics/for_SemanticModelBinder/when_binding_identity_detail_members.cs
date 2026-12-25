// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_identity_detail_members : given.a_semantic_binder
{
    [Theory]
    [InlineData("name", "String")]
    [InlineData("title", "OfficeTitle")]
    [InlineData("email", "EmailAddress")]
    [InlineData("nickname", "String optional")]
    [InlineData("name", "String optional")]
    void should_bind_a_scalar_member_by_its_property_identity(string member, string target)
    {
        var result = BindMapping($"$identity.office.{member}", target);

        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        var model = result.Value!.Model;
        model.SemanticVersion.ShouldEqual(SemanticVersion.V90);
        model.LanguageVersion.ShouldEqual(LanguageVersion.V90);
        var slices = model.Application.Modules.Single().Features.SelectMany(feature => feature.Slices).ToArray();
        var property = slices.SelectMany(slice => slice.ReadModels).Single().Properties.Single(property => property.Name == member);
        var source = slices.SelectMany(slice => slice.Commands).Single().Produces.Single().Mappings.Single().Source;
        source.ShouldEqual(new SemanticIdentityDetailExpression("office", property.Type) { Member = property.Id });
    }

    [Fact]
    void should_point_a_whole_read_model_to_its_first_scalar_member()
    {
        var error = Refusal("$identity.office", "String");

        error.Code.ShouldEqual(DiagnosticCodes.UnsupportedSemanticSyntax);
        error.Message.ShouldContain("$identity.office.name");
    }

    [Theory]
    [InlineData("$identity.office.unknown", "String", DiagnosticCodes.InvalidSemanticBinding)]
    [InlineData("$identity.office.tags", "String[]", DiagnosticCodes.UnsupportedSemanticSyntax)]
    [InlineData("$identity.office.address", "Address", DiagnosticCodes.UnsupportedSemanticSyntax)]
    [InlineData("$identity.office.address.city", "String", DiagnosticCodes.UnsupportedSemanticSyntax)]
    [InlineData("$identity.department.name", "String", DiagnosticCodes.UnsupportedSemanticSyntax)]
    [InlineData("$identity.office.nickname", "String", DiagnosticCodes.InvalidSemanticBinding)]
    [InlineData("$identity.office.name", "Bool", DiagnosticCodes.InvalidSemanticBinding)]
    [InlineData("$identity.office.email", "String", DiagnosticCodes.InvalidSemanticBinding)]
    void should_refuse_a_member_that_cannot_fill_the_event_property(string source, string target, string code) =>
        Refusal(source, target).Code.ShouldEqual(code);

    [Fact]
    void should_keep_the_version_of_a_model_that_maps_a_scalar_detail() =>
        BindMapping("$identity.department", "String").Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V81);

    Diagnostic Refusal(string source, string target)
    {
        var result = BindMapping(source, target);
        result.Success.ShouldBeFalse();
        return result.Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
    }

    CompilationResult<SemanticCompilation> BindMapping(string source, string target) => Bind($"""
        concept OfficeTitle : String
        concept EmailAddress : String pii
        type Address
          city String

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
                  value = {source}
              event ProjectRegistered
                value {target}
          feature Directory
            slice StateView FindOffice
              readmodel Office
                address Address
                name String
                title OfficeTitle
                email EmailAddress
                nickname String optional
                tags String[]
                person String
              query MyOffice => Office optional
                by person String
        """);
}
