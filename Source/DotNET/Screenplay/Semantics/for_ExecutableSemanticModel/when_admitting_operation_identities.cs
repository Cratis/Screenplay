// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.for_ExecutableSemanticModel;

public class when_admitting_operation_identities : Specification
{
    static ExecutableSemanticModel Model => canonical_serialization_golden_vectors.CreateSemanticModelV79();

    static ExecutableSemanticModel Admit(Func<SemanticApplication, SemanticSlice, SemanticPerformedQuery, SemanticApplication> change)
    {
        var model = Model;
        var module = model.Application.Modules.Single();
        var feature = module.Features.Single();
        var slice = feature.Slices.Single(candidate => !candidate.PerformedQueries.IsDefaultOrEmpty);
        var changed = change(model.Application with { Modules = [module with { Features = [feature with { Slices = feature.Slices.Replace(slice, slice) }] }] }, slice, slice.PerformedQueries[0]);
        return ExecutableSemanticModel.Create(model.LanguageVersion, model.SemanticVersion, changed);
    }

    static SemanticApplication ReplacePerformed(SemanticApplication application, SemanticSlice slice, SemanticPerformedQuery replacement)
    {
        var module = application.Modules.Single();
        var feature = module.Features.Single();
        var changedSlice = slice with { PerformedQueries = [replacement, .. slice.PerformedQueries.Skip(1)] };
        return application with { Modules = [module with { Features = [feature with { Slices = feature.Slices.Replace(slice, changedSlice) }] }] };
    }

    [Fact] void should_admit_the_unchanged_model() => Catch.Exception(() => Admit((application, _, _) => application)).ShouldBeNull();

    [Fact]
    void should_refuse_a_performed_query_whose_read_model_does_not_exist() =>
        Catch.Exception(() => Admit((application, slice, query) => ReplacePerformed(application, slice, query with { ReadModel = SemanticId.Parse("sem1:" + new string('a', 64)) })))
            .ShouldBeOfExactType<InvalidSemanticContract>();

    [Fact]
    void should_refuse_a_performed_query_identity_equal_to_its_slice() =>
        Catch.Exception(() => Admit((application, slice, query) => ReplacePerformed(application, slice, query with { Id = slice.Id })))
            .ShouldBeOfExactType<InvalidSemanticContract>();

    [Fact]
    void should_refuse_a_performed_query_that_combines_an_anonymous_policy() =>
        Catch.Exception(() => Admit((application, slice, query) => ReplacePerformed(
            application with { Policies = [.. application.Policies, application.Policies[0] with { Name = "Anyone", Condition = new SemanticAnonymousCondition() }] },
            slice,
            query with { Authorization = new SemanticLogicalAuthorization(new SemanticPolicyReference("Staff"), SemanticLogicalOperator.And, new SemanticPolicyReference("Anyone")) })))!.Message.ShouldEqual("An anonymous policy must be the whole effective authorization of a command or query.");

    [Fact]
    void should_admit_a_performed_query_with_only_an_anonymous_policy() =>
        Catch.Exception(() => Admit((application, slice, query) => ReplacePerformed(
            application with { Policies = [.. application.Policies, application.Policies[0] with { Name = "Anyone", Condition = new SemanticAnonymousCondition() }] },
            slice,
            query with { Authorization = new SemanticPolicyReference("Anyone") }))).ShouldBeNull();

    [Fact]
    void should_refuse_a_graph_query_identity_equal_to_its_slice() =>
        Catch.Exception(() => Admit((application, slice, _) => application with { GraphQueries = [application.GraphQueries[0] with { Id = slice.Id }, .. application.GraphQueries.Skip(1)] }))
            .ShouldBeOfExactType<InvalidSemanticContract>();
}
