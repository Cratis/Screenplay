// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticEvaluator;

public class when_computing_query_day_differences : Specification
{
    static readonly DateTimeOffset _lateEvening = new(2026, 11, 14, 23, 30, 0, TimeSpan.Zero);

    SemanticExecutionPlan _plan;
    SemanticApplication _application;

    void Establish()
    {
        _plan = SemanticExecutionPlan.Compile(query_day_differences.Model()).Plan!;
        _application = _plan.Model.Application;
    }

    [Theory]
    [InlineData("Tasks", "2026-11-10", "2026-11-14", 4)]
    [InlineData("FindTask", "2026-11-10", "2026-11-14", 4)]
    [InlineData("Tasks", "2026-11-14", "2026-11-14", 0)]
    [InlineData("Tasks", "2026-11-20", "2026-11-14", -6)]
    [InlineData("Tasks", "2028-02-28", "2028-03-01", 2)]
    [InlineData("Tasks", "2026-02-28", "2026-03-01", 1)]
    [InlineData("Tasks", "2026-12-31", "2027-01-01", 1)]
    void should_count_signed_calendar_days(string query, string dueOn, string today, int days)
    {
        var now = DateTimeOffset.Parse($"{today}T12:00:00Z", CultureInfo.InvariantCulture);
        Days(Execute(With(query, "dueOn", null), now, "UTC", ("dueOn", dueOn))).ShouldEqual(SemanticValue.Number(days));
        Days(Execute(With(query, null, "dueOn"), now, "UTC", ("dueOn", dueOn))).ShouldEqual(SemanticValue.Number(-days));
    }

    [Theory]
    [InlineData("Europe/Oslo", 1)]
    [InlineData("UTC", 0)]
    void should_read_today_in_the_local_zone(string zone, int days) =>
        Days(Execute(With("Tasks", "dueOn", null), _lateEvening, zone, ("dueOn", "2026-11-14"))).ShouldEqual(SemanticValue.Number(days));

    // The query declares the Oslo calendar, so the filter, the tone and the field must all ignore the UTC scenario zone.
    [Fact]
    void should_agree_with_the_filter_and_the_tone_on_today()
    {
        var query = With("JudgedTasks", "dueOn", null);
        var result = Execute(query, _lateEvening, "UTC", ("dueOn", "2026-11-14"));
        Days(result).ShouldEqual(SemanticValue.Number(1));
        Value(result, query.Tones!.WordsProperty(query.Id).Id).ShouldEqual(SemanticValue.Text("Overdue"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_give_null_without_a_date(bool stored)
    {
        (string, string?)[] values = stored ? [("dueOn", "2026-11-10"), ("closedOn", null)] : [("dueOn", "2026-11-10")];
        Days(Execute(With("Tasks", "dueOn", "closedOn"), null, "UTC", values)).ShouldEqual(SemanticValue.Null);
    }

    [Fact]
    void should_refuse_today_without_a_clock()
    {
        var rejected = Assert.IsType<SemanticRejected>(Execute(With("Tasks", "dueOn", null), null, "UTC", ("dueOn", "2026-11-10")));
        rejected.Category.ShouldEqual(SemanticRejectionCategory.Contract);
        rejected.Details.ShouldEqual("A query with a clock-based tone or computed field needs the execution instant.");
    }

    [Fact]
    void should_need_no_clock_for_stored_dates() =>
        Days(Execute(With("Tasks", "dueOn", "closedOn"), null, "UTC", ("dueOn", "2026-11-10"), ("closedOn", "2026-11-12"))).ShouldEqual(SemanticValue.Number(2));

    static SemanticValue Days(SemanticExecutionResult result) =>
        Value(result, SemanticQueryComputedField.ResultFieldId(Assert.IsType<SemanticAccepted>(result).Queries.Single().Query, "days"));

    static SemanticValue Value(SemanticExecutionResult result, SemanticId property) =>
        Assert.IsType<SemanticAccepted>(result).Queries.Single().Results.Single().Values.Single(value => value.TargetProperty == property).Value;

    SemanticKeyedQuery With(string query, string? from, string? to) => query_day_differences.Query(_application, query) with
    {
        ComputedFields = [new("days", query_day_differences.Operand(_application, from), query_day_differences.Operand(_application, to))]
    };

    SemanticExecutionResult Execute(SemanticKeyedQuery query, DateTimeOffset? now, string zone, params (string Property, string? Value)[] values)
    {
        var plan = new SemanticExecutionPlan(
            _plan.Model,
            _plan.Commands,
            _plan.Events,
            _plan.Projections,
            _plan.ReadModels,
            _plan.Queries.SetItem(query.Id, query),
            _plan.Specifications,
            _plan.Constraints,
            _plan.Reactions,
            _plan.Captures,
            _plan.UnadmittedArtifacts);
        var key = SemanticValue.Text("boundary");
        ImmutableArray<SemanticPropertyValue> stored =
        [
            new(query_day_differences.Property(_application, "name"), key),
            .. values.Select(value => new SemanticPropertyValue(
                query_day_differences.Property(_application, value.Property),
                value.Value is { } text ? SemanticValue.Text(text) : SemanticValue.Null))
        ];
        var row = new SemanticReadModelInstance(query.ReadModel, key, stored);
        var request = new SemanticExecutionRequest(default, [], [new(query.Id, query.Argument is null ? SemanticValue.Null : key) { QueryClock = now }], [])
        {
            IsReadOnly = true,
            ScenarioTimeZone = zone
        };
        return new SemanticEvaluator().Execute(plan, SemanticWorld.Create([], [row]), request);
    }
}
