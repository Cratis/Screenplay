// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticGraphQueryAuthorization;

public class when_a_policy_reads_recorded_state : for_SemanticModelBinder.given.a_semantic_binder
{
    SemanticExecutionPlan _plan;
    SemanticGraphQuery _query;
    SemanticReadModel _article;

    void Establish()
    {
        var model = Bind(for_SemanticGraphRunner.when_a_policy_reads_recorded_state.Model).Value!.Model;
        _plan = SemanticExecutionPlan.Compile(model).Plan;
        _query = model.Application.GraphQueries.Single();
        _article = _plan.ReadModels.Values.Single(value => value.Name == "ArticleSummary");
    }

    [Fact] void should_allow_when_the_state_allows() => Refusal([Article("alice")]).ShouldBeNull();
    [Fact] void should_refuse_when_the_state_denies() => Refusal([Article("bob")]).ShouldEqual("Caller is not authorized.");
    [Fact] void should_refuse_when_the_state_is_missing() => Refusal([]).ShouldEqual("Caller is not authorized.");

    [Fact]
    void should_say_that_the_policy_was_not_evaluated_without_instances() =>
        SemanticGraphQueryAuthorization.Refusal(_query, _plan, Caller, Arguments).ShouldEqual("Policy 'OwnsTheArticle' reads recorded state. No read model instances were supplied.");

    static SemanticCaller Caller => new(true, [], []) { Id = "alice" };

    static Dictionary<string, SemanticValue> Arguments => new(StringComparer.Ordinal) { ["slug"] = SemanticValue.Text("intro") };

    string? Refusal(ImmutableArray<SemanticReadModelInstance> readModels) => SemanticGraphQueryAuthorization.Refusal(_query, _plan, Caller, Arguments, readModels);

    SemanticReadModelInstance Article(string author) => new(_article.Id, SemanticValue.Text("intro"),
    [
        new(Property("slug"), SemanticValue.Text("intro")),
        new(Property("author"), SemanticValue.Text(author))
    ]);

    SemanticId Property(string name) => _article.Properties.Single(property => property.Name == name).Id;
}
