// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticEvaluator;

public class when_evaluating_condition_arithmetic : Specification
{
    const string Source = """
        module Inventory
          feature Reservations
            slice StateChange Reserve
              event Reserved
              command Reserve
                id String identifier
                capacity Decimal
                requested Decimal
                held Decimal
                validate
                  require capacity - requested - held >= 0
                    message "Unavailable"
                produces Reserved
                  for id
        """;

    [Theory]
    [InlineData(10, 7, 3, SemanticExecutionOutcomeKind.Accepted)]
    [InlineData(10, 7, 4, SemanticExecutionOutcomeKind.Rejected)]
    void should_subtract_left_to_right(int capacity, int requested, int held, SemanticExecutionOutcomeKind expected) =>
        Execute(Source, capacity, requested, held).Kind.ShouldEqual(expected);

    [Fact]
    void should_reject_decimal_overflow_as_a_contract_failure()
    {
        var result = Execute(Source, decimal.MinValue, 1, 0);

        Assert.IsType<SemanticRejected>(result).Category.ShouldEqual(SemanticRejectionCategory.Contract);
        result.World.Facts.ShouldBeEmpty();
    }

    static SemanticExecutionResult Execute(string source, decimal capacity, decimal requested, decimal held)
    {
        var plan = SemanticExecutionPlan.Compile(query_filter_source.Compile(source).Model).Plan!;
        var command = plan.Commands.Values.Single();
        SemanticPropertyValue Argument(string name, SemanticValue value) => new(command.Properties.Single(property => property.Name == name).Id, value);
        SemanticPropertyValue[] arguments =
        [
            Argument("id", SemanticValue.Text("bin")),
            Argument("capacity", SemanticValue.Number(capacity)),
            Argument("requested", SemanticValue.Number(requested)),
            Argument("held", SemanticValue.Number(held))
        ];
        return new SemanticEvaluator().Execute(plan, SemanticWorld.Empty, SemanticExecutionRequest.Create(command.Id, [.. arguments], []));
    }
}
