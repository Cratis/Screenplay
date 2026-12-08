// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticBodyExecution.when_authorizing_with_a_body;

public class and_an_untoned_query_specification_has_a_clock : given.a_policy
{
    SemanticSpecificationRun _run;

    void Because()
    {
        Configure(Source + "\n" + """
                  specification ClockDoesNotSupplyAnOccurrence
                    given clock "2026-10-02T12:00:00Z"
                    given caller
                      authenticated
                    then query OrderByName
                      arguments
                        name = "First"
                    then denied
            """);
        Answer = SemanticPolicyBodyResult.Deny();
        _run = new SemanticSpecificationRunner(new SemanticEvaluator(Provider, Bodies)).Run(Plan, Plan.Specifications.Keys.Single());
    }

    [Fact] void should_authorize_without_an_occurrence() => (Contexts.Single().Occurred, _run.Passed).ShouldEqual((null, true));
}
