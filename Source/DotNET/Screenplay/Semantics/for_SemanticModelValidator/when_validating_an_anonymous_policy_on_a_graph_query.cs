// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticModelValidator;

public class when_validating_an_anonymous_policy_on_a_graph_query : for_SemanticModelBinder.given.a_semantic_binder
{
    static readonly SemanticAuthorization _anyone = new SemanticPolicyReference("Anyone");
    static readonly SemanticAuthorization _staff = new SemanticPolicyReference("Staff");
    ExecutableSemanticModel _model;

    void Establish() => _model = Bind(
        "concept PersonId : Uuid\nconcept GroupId : Uuid\n" +
        "policy Anyone\n  require anonymous\npolicy Staff\n  require role \"Staff\"\n" +
        "module M\n  feature F\n    slice StateView S\n" +
        "      graph G\n        node Person\n          personId PersonId key\n        node Group\n          groupId GroupId key\n" +
        "        edge MEMBER_OF source Person target Group\n" +
        "      readmodel Membership\n        personId PersonId key\n" +
        "      query Members => Membership[] graph G\n        authorize Anyone\n        match person:Person -MEMBER_OF-> group:Group\n        return\n          personId = person.personId\n").Value!.Model;

    [Fact] void should_admit_it_alone() => Validating(_anyone).ShouldBeNull();

    [Theory]
    [InlineData(SemanticLogicalOperator.And)]
    [InlineData(SemanticLogicalOperator.Or)]
    void should_refuse_it_beside_another_policy(SemanticLogicalOperator combined) =>
        Validating(new SemanticLogicalAuthorization(_anyone, combined, _staff)).ShouldBeOfExactType<InvalidSemanticContract>()
            .Message.ShouldContain("An anonymous policy must be the whole effective authorization");

    Exception? Validating(SemanticAuthorization authorization) => Catch.Exception(() => SemanticModelValidator.Validate(
        _model.Application with { GraphQueries = [_model.Application.GraphQueries.Single() with { Authorization = authorization }] },
        _model.SemanticVersion));
}
