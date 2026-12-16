// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_an_audit_identity_fixture : given.a_semantic_binder
{
    const string Source = """
        module M
          feature F
            slice StateChange S
              command Register
                produces Registered
              event Registered
              specification Checking
                given caller
                  authenticated
                  id "authorization-id"
                when Register
                then Registered
        """;
    ExecutableSemanticModel _withFixture;
    ExecutableSemanticModel _withoutFixture;

    void Because()
    {
        _withFixture = Bind(Source.Replace("        when Register", "        given identity\n          subject \"audit-id\"\n        when Register", StringComparison.Ordinal)).Value!.Model;
        _withoutFixture = Bind(Source).Value!.Model;
    }

    [Fact] void should_admit_the_explicit_fixture_at_v85() => _withFixture.SemanticVersion.ShouldEqual(SemanticVersion.V85);
    [Fact] void should_bind_audit_identity_independently_and_use_empty_strings_for_omissions() =>
        SpecificationOf(_withFixture).GivenIdentity.ShouldEqual(new SemanticSpecificationIdentity("audit-id", "", ""));
    [Fact] void should_leave_the_authorization_caller_unchanged() =>
        SpecificationOf(_withFixture).GivenCaller!.Id.ShouldEqual(SpecificationOf(_withoutFixture).GivenCaller!.Id);
    [Fact] void should_not_admit_v85_without_the_fixture() => _withoutFixture.SemanticVersion.ShouldNotEqual(SemanticVersion.V85);
    [Fact] void should_not_write_the_fixture_member_when_absent() =>
        System.Text.Encoding.UTF8.GetString(SemanticModelSerializer.Serialize(_withoutFixture)).ShouldNotContain("givenIdentity");

    static SemanticSpecification SpecificationOf(ExecutableSemanticModel model) => model.Application.Modules.Single().Features.Single().Slices.Single().Specifications.Single();
}
