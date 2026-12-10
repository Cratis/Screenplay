// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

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
        var comparison = $"startsAt >= {clock} + notice days";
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
            [Value("id", SemanticValue.Text("a")), Value("startsAt", SemanticValue.Text(clock == "today" ? "2026-03-12" : "2026-03-12T00:00:00Z")),
                Value("notice", amount is null ? new SemanticNullValue() : SemanticValue.Number(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)))],
            []) with
        {
            Occurrence = new(DateTimeOffset.UnixEpoch, string.Empty, string.Empty, string.Empty) { IsTimeOnly = true }
        };

        var result = new SemanticEvaluator().Execute(SemanticExecutionPlan.Compile(model).Plan!, SemanticWorld.Empty, request);

        var rejection = Assert.IsType<SemanticRejected>(result);
        rejection.Category.ShouldEqual(SemanticRejectionCategory.Contract);
        rejection.World.Facts.ShouldBeEmpty();

        SemanticPropertyValue Value(string name, SemanticValue value) => new(command.Properties.Single(property => property.Name == name).Id, value);
    }
}
