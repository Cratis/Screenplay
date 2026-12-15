// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticEvaluator;

public class when_reading_by_a_partly_caller_sourced_key : for_SemanticModelBinder.given.a_semantic_binder
{
    const string Source = """
        module Directory
          feature People
            slice StateView Assignments
              readmodel Assignment
                reader String key
                team String key
                label String
              query MyAssignment => Assignment optional
                by
                  reader String from $identity.userName
                  team String

              specification MyTeam
                given caller
                  authenticated
                  userName "alice"
                given readmodel Assignment
                  reader = "alice"
                  team = "library"
                  label = "own team"
                given readmodel Assignment
                  reader = "bob"
                  team = "library"
                  label = "another reader's team"
                given readmodel Assignment
                  reader = "alice"
                  team = "warehouse"
                  label = "another team"
                then query MyAssignment
                  arguments
                    team = "library"
        """;

    [Fact]
    void should_discard_the_supplied_user_name_but_keep_the_requested_team()
    {
        var bound = Bind(Source);
        bound.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        var plan = SemanticExecutionPlan.Compile(bound.Value!.Model).Plan!;
        var fixture = plan.Specifications.Values.Single();
        var world = SemanticWorld.Create([], [.. fixture.GivenReadModels.Select(state => new SemanticReadModelInstance(state.ReadModel, state.Key, state.Values))]);
        var query = plan.Queries.Values.Single();
        var key = SemanticValue.Composite([.. query.KeyParts.Select(part => new SemanticPropertyValue(part.KeyProperty, SemanticValue.Text(part.Name == "team" ? "library" : "bob")))]);
        var request = SemanticExecutionRequest.ForQueries([new(query.Id, key)]) with { Caller = new(true, [], []) { Id = "subject", UserName = "alice" } };

        var accepted = (SemanticAccepted)new SemanticEvaluator().Execute(plan, world, request);

        accepted.Queries.Single().Results.Single().Values.ShouldContain(value => value.Value == SemanticValue.Text("own team"));
    }
}
