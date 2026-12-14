// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_running_a_group_gated_command_specification : given.a_semantic_binder
{
    const string Source = """
        group Finance
        policy Finance
          require group "Finance"
        persona Accountant
          policy Finance
        module Payments
          feature Settlement
            slice StateChange SettleInvoice
              event Settled
                value String
              command Settle
                value String
                authorize Finance
                produces Settled
                  for value

                  value = value
              specification GroupMember
                given caller
                  authenticated
                  claim "groups" = "Finance"
                when Settle value = "ok"
                then Settled value = "ok"
              specification GroupClaimTypeIgnoresCase
                given caller
                  authenticated
                  claim "Groups" = "Finance"
                when Settle value = "ok"
                then Settled value = "ok"
              specification GroupNameChecksCase
                given caller
                  authenticated
                  claim "groups" = "finance"
                when Settle value = "ok"
                then denied
              specification CallerHasNoGroup
                given caller
                  authenticated
                when Settle value = "ok"
                then denied
              specification PersonaBelongsToTheGroup
                given caller as Accountant
                when Settle value = "ok"
                then Settled value = "ok"
        """;

    CompilationResult<SemanticCompilation> _bound;

    void Because() => _bound = Bind(Source);

    [Fact]
    void should_run_the_membership_cases()
    {
        Assert.True(_bound.Success, string.Join('\n', _bound.Diagnostics.Select(diagnostic => diagnostic.Code)));
        var compilation = _bound.Value!;
        Assert.True(compilation.RefusedSpecifications.IsEmpty, string.Join('\n', compilation.RefusedSpecifications.SelectMany(refusal => refusal.Diagnostics).Select(diagnostic => diagnostic.Message)));
        var plan = SemanticExecutionPlan.Compile(compilation.Model).Plan!;
        plan.Specifications.Count.ShouldEqual(5);
        foreach (var specification in plan.Specifications.Values)
        {
            var run = new SemanticSpecificationRunner().Run(plan, specification.Id);
            Assert.True(run.Passed, $"{specification.Id}: {string.Join('\n', run.Failures)}");
        }
    }
}
