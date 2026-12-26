// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticPolicyEvaluation;

// The v87 golden gates a command and a query, and narrows a list, by the same policy on the caller's user name.
public class when_running_the_user_name_specifications : Specification
{
    ExecutableSemanticModel _model;
    SemanticSpecificationRun[] _runs;

    void Establish() => _model = canonical_serialization_golden_vectors.CreateSemanticModelV87();

    void Because()
    {
        var plan = SemanticExecutionPlan.Compile(_model).Plan!;
        var runner = new SemanticSpecificationRunner();
        _runs = [.. plan.Specifications.Values.Select(specification => runner.Run(plan, specification.Id))];
    }

    [Fact] void should_select_v87() => _model.SemanticVersion.ShouldEqual(SemanticVersion.V87);
    [Fact] void should_run_every_specification() => _runs.Length.ShouldEqual(8);
    [Fact] void should_pass_every_specification() => _runs.SelectMany(run => run.Failures).ShouldBeEmpty();
}
#endif
