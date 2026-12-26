// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_AnonymousComposites;

public class when_deciding_whether_a_composite_is_accepted : Specification
{
    static readonly System.Collections.Immutable.ImmutableArray<SemanticPolicy> _policies =
    [
        new("Anyone", new SemanticAnonymousCondition()),
        new("Open", new SemanticAnonymousCondition()),
        new("X", new SemanticRoleCondition("X")),
        new("Y", new SemanticRoleCondition("Y"))
    ];

    static readonly SemanticPolicyReference _anyone = new("Anyone");
    static readonly SemanticPolicyReference _open = new("Open");
    static readonly SemanticPolicyReference _x = new("X");
    static readonly SemanticPolicyReference _y = new("Y");

    static SemanticLogicalAuthorization And(SemanticAuthorization left, SemanticAuthorization right) => new(left, SemanticLogicalOperator.And, right);
    static SemanticLogicalAuthorization Or(SemanticAuthorization left, SemanticAuthorization right) => new(left, SemanticLogicalOperator.Or, right);
    static bool Accepted(SemanticAuthorization authorization) => AnonymousComposites.IsAccepted(authorization, _policies);
    static SemanticPolicyReference Mapping(params string[] properties) =>
        new("X") { Mappings = [.. properties.Select(property => new SemanticPolicyInputMapping("account", property))] };

    [Fact] void should_accept_a_bare_anonymous_policy() => Accepted(_anyone).ShouldBeTrue();
    [Fact] void should_accept_anonymous_and_another() => Accepted(And(_anyone, _x)).ShouldBeTrue();
    [Fact] void should_accept_another_and_anonymous() => Accepted(And(_x, _anyone)).ShouldBeTrue();
    [Fact] void should_accept_anonymous_in_a_chain_of_and() => Accepted(And(And(_anyone, _open), _x)).ShouldBeTrue();
    [Fact] void should_accept_anonymous_beside_a_group_of_others() => Accepted(And(_anyone, Or(_x, _y))).ShouldBeTrue();
    [Fact] void should_refuse_anonymous_or_another() => Accepted(Or(_anyone, _x)).ShouldBeFalse();
    [Fact] void should_refuse_only_anonymous_policies() => Accepted(And(_anyone, _open)).ShouldBeFalse();
    [Fact] void should_refuse_anonymous_under_or_below_and() => Accepted(And(_anyone, Or(_anyone, _x))).ShouldBeFalse();
    [Fact] void should_refuse_anonymous_under_or_beside_another() => Accepted(And(_x, Or(_anyone, _y))).ShouldBeFalse();
    [Fact] void should_refuse_a_sound_and_under_or() => Accepted(Or(And(_anyone, _x), _y)).ShouldBeFalse();
    [Fact] void should_refuse_anonymous_and_an_unresolved_policy() => Accepted(And(_anyone, new SemanticPolicyReference("Missing"))).ShouldBeFalse();
    [Fact] void should_refuse_an_unresolved_policy_beside_a_resolved_one() => Accepted(And(And(_anyone, _x), new SemanticPolicyReference("Missing"))).ShouldBeFalse();
    [Fact] void should_refuse_a_composite_that_maps_one_input_to_two_properties() => Accepted(And(_anyone, Mapping("sourceId", "targetId"))).ShouldBeFalse();
    [Fact] void should_refuse_a_composite_that_repeats_a_mapped_policy() => Accepted(And(_anyone, And(Mapping("sourceId"), Mapping("sourceId")))).ShouldBeFalse();
    [Fact] void should_refuse_a_composite_with_two_mapped_policies() => Accepted(And(_anyone, And(Mapping("sourceId"), Mapping("sourceId") with { Name = "Y" }))).ShouldBeFalse();
    [Fact] void should_accept_a_composite_with_one_mapped_policy() => Accepted(And(_anyone, Mapping("sourceId"))).ShouldBeTrue();
    [Fact] void should_leave_mappings_alone_without_an_anonymous_policy() => Accepted(And(Mapping("sourceId"), Mapping("targetId"))).ShouldBeTrue();
    [Fact] void should_not_be_admitted_by_the_default_version() => AnonymousComposites.AdmittedIn(default).ShouldBeFalse();
}
