// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticQueryRun;

public class when_resolving_the_query_calendar : Specification
{
    [Theory]
    [InlineData("timeZone", "Europe/Oslo", null, 1)]
    [InlineData("readerZone", null, "Europe/Oslo", 1)]
    [InlineData("timeZone", null, null, -1)]
    [InlineData("readerZone", "Europe/Oslo", null, -1)]
    [InlineData("America/New_York", null, null, 0)]
    [InlineData(null, "Europe/Oslo", "Europe/Oslo", 0)]
    void should_resolve_only_the_zone_the_query_reads(string? member, string? builtIn, string? declared, int expectedRows)
    {
        var calendar = member switch
        {
            null => string.Empty,
            "America/New_York" => "calendar \"America/New_York\"",
            _ => $"calendar from $context.{member}"
        };
        var model = query_filter_source.Compile($$"""
            context
              readerZone time zone
            module Work
              feature Tasks
                slice StateView Browse
                  readmodel Task
                    name String key
                    dueOn Date
                  query Overdue => Task[]
                    {{calendar}}
                    filter dueOn < today
            """).Model;
        var plan = SemanticExecutionPlan.Compile(model).Plan!;
        var query = plan.Queries.Values.Single();
        var readModel = model.Application.Modules.Single().Features.Single().Slices.Single().ReadModels.Single();
        var key = SemanticValue.Text("boundary");
        var row = new SemanticReadModelInstance(
            readModel.Id,
            key,
            [
                new(readModel.Properties.Single(property => property.Name == "name").Id, key),
                new(readModel.Properties.Single(property => property.Name == "dueOn").Id, SemanticValue.Text("2026-11-14"))
            ]);
        var request = new SemanticExecutionRequest(default, [], [new(query.Id, SemanticValue.Null) { QueryClock = new(2026, 11, 14, 23, 30, 0, TimeSpan.Zero) }], [])
        {
            IsReadOnly = true,
            ScenarioTimeZone = expectedRows < 0 || member == "America/New_York" ? "Europe/Oslo" : "UTC",
            ContextTimeZone = builtIn
        };
        if (declared is not null) request = request with { ContextTimeZones = request.ContextTimeZones.Add("readerZone", declared) };
        var world = SemanticWorld.Create([], [row]);

        var result = new SemanticEvaluator().Execute(plan, world, request);

        if (expectedRows < 0)
        {
            var rejected = Assert.IsType<SemanticRejected>(result);
            rejected.Category.ShouldEqual(SemanticRejectionCategory.Contract);
            rejected.Details.ShouldEqual($"Query 'Overdue' reads its calendar from $context.{member}, and the execution request supplies none.");
        }
        else
        {
            Assert.IsType<SemanticAccepted>(result).Queries.Single().Results.Length.ShouldEqual(expectedRows);
        }
    }
}
