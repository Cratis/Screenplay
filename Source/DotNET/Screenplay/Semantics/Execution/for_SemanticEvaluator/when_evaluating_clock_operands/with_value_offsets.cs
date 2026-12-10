// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticEvaluator.when_evaluating_clock_operands;

public class with_value_offsets : Specification
{
    [Theory]
    [InlineData("require", "now", "-1")]
    [InlineData("validate", "now", "-1")]
    [InlineData("produces", "now", "-1")]
    [InlineData("require", "now", "79228162514264337593543950335")]
    [InlineData("require", "now", null)]
    [InlineData("require", "today", "1.5")]
    public void should_refuse_an_invalid_amount_without_changing_the_world(string position, string clock, string? amount)
    {
        var startsAt = clock == "today" ? "2026-03-12" : "2026-03-12T00:00:00Z";
        var result = Execute(position, clock, "days", amount is null ? new SemanticNullValue() : SemanticValue.Number(decimal.Parse(amount, CultureInfo.InvariantCulture)), startsAt);

        var rejection = Assert.IsType<SemanticRejected>(result);
        rejection.Category.ShouldEqual(SemanticRejectionCategory.Contract);
        rejection.World.Facts.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0, SemanticExecutionOutcomeKind.Accepted)]
    [InlineData(-1, SemanticExecutionOutcomeKind.Rejected)]
    public void should_preserve_a_fraction_of_a_minute_at_a_distant_boundary(int ticksFromBoundary, SemanticExecutionOutcomeKind expected)
    {
        var boundary = DateTimeOffset.UnixEpoch.AddTicks(600_000_000_000_000_003L + ticksFromBoundary);

        var result = Execute("require", "now", "minutes", SemanticValue.Number(1_000_000_000.000000005m), boundary.ToString("O", CultureInfo.InvariantCulture));

        result.Kind.ShouldEqual(expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(45)]
    public void should_apply_a_now_offset_to_the_same_instant_regardless_of_utc_offset(int utcOffsetMinutes)
    {
        var instant = new DateTimeOffset(9999, 12, 31, 23, 0, 0, TimeSpan.Zero).ToOffset(TimeSpan.FromMinutes(utcOffsetMinutes));

        var result = Execute("require", "now", "minutes", SemanticValue.Number(30), "9999-12-31T23:30:00.0000000Z", instant);

        result.Kind.ShouldEqual(SemanticExecutionOutcomeKind.Accepted);
    }

    static SemanticExecutionResult Execute(string position, string clock, string unit, SemanticValue amount, string startsAt, DateTimeOffset? instant = null)
    {
        var comparison = $"startsAt >= {clock} + notice {unit}";
        var declarations = position switch
        {
            "validate" => $"validate\n          {comparison}\n        produces Scheduled\n          for id",
            "produces" => $"produces when {comparison}\n          Scheduled\n            for id",
            _ => $"validate\n          require {comparison}\n        produces Scheduled\n          for id"
        };
        var model = query_filter_source.Compile(
            $$"""
            module Scheduling
              feature Notice
                slice StateChange Schedule
                  event Scheduled
                  command Schedule
                    id String identifier
                    startsAt {{(clock == "today" ? "Date" : "DateTime")}}
                    notice Decimal
                    {{declarations}}
            """).Model;
        var command = model.Application.Modules.Single().Features.Single().Slices.Single().Commands.Single();
        var request = SemanticExecutionRequest.Create(
            command.Id,
            [Value("id", SemanticValue.Text("a")), Value("startsAt", SemanticValue.Text(startsAt)), Value("notice", amount)],
            []) with
        {
            Occurrence = new(instant ?? DateTimeOffset.UnixEpoch, string.Empty, string.Empty, string.Empty) { IsTimeOnly = true }
        };

        return new SemanticEvaluator().Execute(SemanticExecutionPlan.Compile(model).Plan!, SemanticWorld.Empty, request);

        SemanticPropertyValue Value(string name, SemanticValue value) => new(command.Properties.Single(property => property.Name == name).Id, value);
    }
}
