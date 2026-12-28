// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticGraphQueryAuthorization;

public class when_a_policy_reads_recorded_state : for_SemanticModelBinder.given.a_semantic_binder
{
    const string NoInstances = "Policy 'OwnsTheArticle' reads recorded state. No read model instances were supplied.";
    const string Opaque = "Policy 'Custom' has an opaque predicate and requires a target provider.";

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
        SemanticGraphQueryAuthorization.Refusal(_query, _plan, Caller, Arguments).ShouldEqual(NoInstances);

    [Theory]
    [InlineData("OwnsTheArticle or IsEditor", "Editor", null)]
    [InlineData("OwnsTheArticle or IsEditor", "Guest", NoInstances)]
    [InlineData("OwnsTheArticle and IsEditor", "Editor", NoInstances)]
    [InlineData("OwnsTheArticle and IsEditor", "Guest", "Caller is not authorized.")]
    [InlineData("OwnsTheArticle or Custom or IsEditor", "Editor", Opaque)]
    [InlineData("OwnsTheArticle and Custom and IsEditor", "Guest", Opaque)]
    void should_let_only_an_evaluated_branch_decide_without_instances(string authorization, string role, string? refusal)
    {
        const string policies = "policy IsEditor\n  require role \"Editor\"\npolicy Custom\n  ```csharp\n  return true;\n  ```\n";
        var combined = Bind(policies + for_SemanticGraphRunner.when_a_policy_reads_recorded_state.Model
            .Replace("authorize OwnsTheArticle", $"authorize {authorization}", StringComparison.Ordinal)).Value!.Model;

        SemanticGraphQueryAuthorization.Refusal(combined.Application.GraphQueries.Single(), SemanticExecutionPlan.Compile(combined).Plan, Caller with { Roles = [role] }, Arguments).ShouldEqual(refusal);
    }

    [Theory]
    [InlineData("==", "alice", null)]
    [InlineData("==", "bob", "Caller is not authorized.")]
    [InlineData("==", null, "Caller is not authorized.")]
    [InlineData("!=", null, "Caller is not authorized.")]
    [InlineData("!=", "", "Caller is not authorized.")]
    void should_decide_by_the_user_name_and_never_by_the_identifier(string @operator, string? userName, string? refusal)
    {
        var source = for_SemanticGraphRunner.when_a_policy_reads_recorded_state.Model.Replace("== $identity.id", $"{@operator} $identity.userName", StringComparison.Ordinal);
        var model = Bind(source).Value!.Model;
        model.SemanticVersion.ShouldEqual(SemanticVersion.V87);

        SemanticGraphQueryAuthorization.Refusal(model.Application.GraphQueries.Single(), SemanticExecutionPlan.Compile(model).Plan, Caller with { UserName = userName }, Arguments, [Article("alice")]).ShouldEqual(refusal);
    }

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
