// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticSpecificationRunner;

public class when_reported_queries_do_not_match : Specification
{
    const string Value = "query-argument-not-needed-for-report";

    SemanticExecutionPlan _plan;
    SemanticSpecification _specification;

    void Establish()
    {
        _plan = SemanticExecutionPlan.Compile(query_filter_source.Compile().Model).Plan!;
        _specification = _plan.Specifications.Values.Single(specification => specification.Name == "DistinctCalls");
    }

    [Theory]
    [InlineData(0, "none")]
    [InlineData(1, "InCategory")]
    void should_report_actual_query_names_without_arguments_on_count_mismatch(int count, string names)
    {
        var actual = Result(_specification.ThenQueries[0]) with { Query = OtherQuery(), Key = SemanticValue.Text(Value) };
        var report = Run(count == 0 ? [] : [actual]);
        report.Passed.ShouldBeFalse();
        report.Failures.ShouldContain($"Actual queries: {names}.");
        string.Join('\n', report.Failures).ShouldNotContain(Value);
    }

    [Theory]
    [InlineData("query name", "InCategory")]
    [InlineData("key", "Filtered")]
    [InlineData("filters", "Filtered")]
    void should_report_only_the_query_parts_that_differ_without_arguments(string part, string name)
    {
        var first = Result(_specification.ThenQueries[0]);
        var second = Result(_specification.ThenQueries[1]);
        var actual = part switch
        {
            "query name" => first with { Query = OtherQuery() },
            "key" => first with { Key = SemanticValue.Text(Value) },
            _ => first with { Filters = [first.Filters.Single() with { Value = SemanticValue.Text(Value) }] }
        };
        var report = Run([actual, second]);
        report.Passed.ShouldBeFalse();
        report.Failures.ShouldContain($"Query 'Filtered' (result 1) differs in {part} (actual query '{name}').");
        string.Join('\n', report.Failures).ShouldNotContain(Value);
    }

    SemanticSpecificationRun Run(ImmutableArray<SemanticQueryResult> results)
    {
        var evaluator = Substitute.For<ISemanticEvaluator>();
        evaluator.Execute(Arg.Any<SemanticExecutionPlan>(), Arg.Any<SemanticWorld>(), Arg.Any<SemanticExecutionRequest>())
            .Returns(new SemanticAccepted(SemanticWorld.Empty, [], results));
        return new SemanticSpecificationRunner(evaluator).RunCore(_plan, _specification.Id, new SemanticSpecificationDifferences(_plan));
    }

    SemanticId OtherQuery() => _plan.Queries.Values.Single(query => query.Name == "InCategory").Id;

    static SemanticQueryResult Result(SemanticSpecificationQueryResult expected) => new(expected.Query, expected.Key, []) { Filters = expected.Filters };
}
