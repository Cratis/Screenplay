// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Api;
using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticEvaluator;

public class when_running_a_caller_sourced_query : for_SemanticModelBinder.given.a_semantic_binder
{
    const string Source = """
        policy CanRead
          require claim "userName" matches reader

        module Directory
          feature People
            slice StateView Profile
              readmodel ProfileRow
                reader String key
              query MyProfile => ProfileRow?
                by reader String from $identity.id
                authorize CanRead

              specification OwnRow
                given caller
                  authenticated
                  id "alice"
                  claim "userName" = "alice"
                given readmodel ProfileRow
                  reader = "alice"
                given readmodel ProfileRow
                  reader = "bob"
                then query MyProfile
                  result
                    reader = "alice"
        """;

    SemanticExecutionPlan _plan;
    SemanticWorld _world;

    void Establish()
    {
        var result = Bind(Source);
        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        _plan = SemanticExecutionPlan.Compile(result.Value!.Model).Plan!;
        var fixture = _plan.Specifications.Values.Single();
        _world = SemanticWorld.Create([], [.. fixture.GivenReadModels.Select(state => new SemanticReadModelInstance(state.ReadModel, state.Key, state.Values))]);
    }

    [Fact]
    void should_not_publish_a_request_parameter_for_the_caller_key() =>
        ApiDescription.For(_plan.Model).Operations.Single().Parameters.ShouldBeEmpty();

    [Theory]
    [InlineData(null)]
    [InlineData("bob")]
    void should_use_only_the_authenticated_callers_key(string? requestKey)
    {
        var result = Execute(requestKey, new(true, [], [new("userName", "alice")]) { Id = "alice" });

        ((SemanticAccepted)result).Queries.Single().Results.Single().Key.ShouldEqual(SemanticValue.Text("alice"));
    }

    [Theory]
    [InlineData(false, false, null, "alice")]
    [InlineData(true, false, "alice", "alice")]
    [InlineData(true, true, null, "alice")]
    [InlineData(true, true, "alice", "bob")]
    void should_refuse_missing_authentication_missing_identity_and_policy_mismatch(bool hasCaller, bool authenticated, string? id, string claim)
    {
        var result = Execute("bob", hasCaller ? new(authenticated, [], [new("userName", claim)]) { Id = id } : null);

        ((SemanticRejected)result).Category.ShouldEqual(SemanticRejectionCategory.Unauthorized);
    }

    SemanticExecutionResult Execute(string? key, SemanticCaller? caller) => new SemanticEvaluator().Execute(
        _plan,
        _world,
        SemanticExecutionRequest.ForQueries([new(_plan.Queries.Values.Single().Id, key is null ? SemanticValue.Null : SemanticValue.Text(key))]) with { Caller = caller });
}
