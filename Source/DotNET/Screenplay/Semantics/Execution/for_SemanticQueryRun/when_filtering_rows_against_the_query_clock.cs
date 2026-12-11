// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticQueryRun;

public class when_filtering_rows_against_the_query_clock : Specification
{
    [Theory]
    [InlineData("<", "today", "Date", "2026-11-13")]
    [InlineData("<=", "today", "Date", "2026-11-13", "2026-11-14")]
    [InlineData("==", "today", "Date", "2026-11-14")]
    [InlineData("<", "today - 7 days", "Date", "2026-11-06")]
    [InlineData("<=", "today - 7 days", "Date", "2026-11-06", "2026-11-07")]
    [InlineData("==", "today - 7 days", "Date", "2026-11-07")]
    [InlineData("<", "now - 7 days", "DateTime", "2026-11-06T10:00:00Z")]
    [InlineData("<=", "now - 7 days", "DateTime", "2026-11-06T10:00:00Z", "2026-11-07T10:00:00Z")]
    [InlineData("==", "now - 7 days", "DateTime", "2026-11-07T10:00:00Z")]
    void should_keep_rows_matching_the_cutoff(string comparison, string operand, string type, string first, string? second = null)
    {
        var source = $$"""
            module Work
              feature Tasks
                slice StateView Stale
                  readmodel Row
                    id String key
                    deadline {{type}}
                    completed Bool
                  query Pending => Row[]
                    filter deadline {{comparison}} {{operand}}
                    filter completed == false
                  specification MatchesTheCutoff
                    given clock "2026-11-14T10:00:00Z"
                    given time zone "Europe/Oslo"
            """;
        string[] values = (type, operand) switch
        {
            ("DateTime", _) => ["2026-11-06T10:00:00Z", "2026-11-07T10:00:00Z", "2026-11-08T10:00:00Z"],
            (_, "today") => ["2026-11-13", "2026-11-14", "2026-11-15"],
            _ => ["2026-11-06", "2026-11-07", "2026-11-08"]
        };
        source += '\n' + string.Join('\n', values.Select(value => Fixture(value))) + '\n' + Fixture(values[0], completed: true);
        source += $"\n        when query Pending\n        then result\n          id = \"{first}\"";
        if (second is not null) source += $"\n        then result\n          id = \"{second}\"";

        var model = query_filter_source.Compile(source).Model;
        var plan = SemanticExecutionPlan.Compile(model).Plan!;
        var specification = model.Application.Modules.Single().Features.Single().Slices.Single().Specifications.Single();
        var run = new SemanticSpecificationRunner().Run(plan, specification.Id);
        Assert.True(run.Passed, $"{run.Execution}\n{string.Join('\n', run.Failures)}");
    }

    static string Fixture(string value, bool completed = false) => $$"""
                given readmodel Row
                  id = "{{value}}{{(completed ? "-completed" : string.Empty)}}"
                  deadline = "{{value}}"
                  completed = {{(completed ? "true" : "false")}}
        """;
}
