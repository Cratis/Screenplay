// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_rehearsal_access : given.a_semantic_binder
{
    const string Source =
        """
        audience Rehearsers
        audience Testers

        policy RehearsalUsers
          require role "Tester" or claim "access" matches "rehearsal"

        rehearsal Staging
          available for Rehearsers
          authorize RehearsalUsers
          overrides widen for Testers
            authorize RehearsalUsers

        rehearsal Demo
        """;

    CompilationResult<SemanticCompilation> _result;

    void Because() => _result = Bind(Source);

    ExecutableSemanticModel Model => _result.Value!.Model;

    SemanticRehearsal Rehearsal(string name) => Model.Application.Rehearsals.Single(rehearsal => rehearsal.Name == name);

    [Fact] void should_bind() => Assert.True(_result.Success, string.Join('\n', _result.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")));
    [Fact] void should_select_esm_v77() => Model.SemanticVersion.ShouldEqual(SemanticVersion.V77);
    [Fact] void should_carry_who_it_is_available_for() => Rehearsal("Staging").Availability.ShouldContainOnly(new SemanticAudienceRequirement("Rehearsers"));
    [Fact] void should_carry_the_policy() => Rehearsal("Staging").Policy.ShouldEqual("RehearsalUsers");
    [Fact] void should_carry_the_override_permission() => Rehearsal("Staging").Overrides!.Permission.ShouldEqual(SemanticAvailabilityOverridePermission.Widen);
    [Fact] void should_carry_who_may_override() => Rehearsal("Staging").Overrides!.Availability.ShouldContainOnly(new SemanticAudienceRequirement("Testers"));
    [Fact] void should_carry_the_policy_overriding_requires() => Rehearsal("Staging").Overrides!.Policy.ShouldEqual("RehearsalUsers");
    [Fact] void should_leave_a_rehearsal_without_access_open_to_nobody() => (Rehearsal("Demo").Availability.IsEmpty && Rehearsal("Demo").Policy is null && Rehearsal("Demo").Overrides is null).ShouldBeTrue();
    [Fact] void should_round_trip_through_the_canonical_form() => SemanticModelSerializer.Serialize(SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(Model))).ShouldEqual(SemanticModelSerializer.Serialize(Model));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_refuse_subject_dependent_policies_in_an_executable_model(bool forOverrides)
    {
        var rehearsal = Rehearsal("Staging");
        var policy = new SemanticPolicy("OwnsAsset", new SemanticNotPolicyCondition(new SemanticClaimCondition("owner", SemanticClaimTargetKind.Subject, null)));
        var restricted = forOverrides
            ? rehearsal with { Overrides = rehearsal.Overrides! with { Policy = policy.Name } }
            : rehearsal with { Policy = policy.Name };
        var application = Model.Application with { Rehearsals = [restricted], Policies = Model.Application.Policies.Add(policy) };

        Catch.Exception(() => ExecutableSemanticModel.Create(Model.LanguageVersion, Model.SemanticVersion, application))
            .ShouldBeOfExactType<InvalidSemanticContract>();
    }
}
