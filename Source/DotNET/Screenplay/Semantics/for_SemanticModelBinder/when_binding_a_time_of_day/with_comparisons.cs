// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_a_time_of_day;

public class with_comparisons : given.a_time_model
{
    [Theory]
    [InlineData("11:59:59.9999999", true)]
    [InlineData("09:00:00.0000000", true)]
    [InlineData("12:00:00.0000000", false)]
    [InlineData("23:00:00.0000000", false)]
    public void should_compare_in_the_order_of_the_day(string value, bool earlier)
    {
        var rule = CommandOf(Bind(Model("Time", clause: "opensAt < \"12:00\"")).Value!.Model).Validations.Single();

        rule.Operand.ShouldEqual(SemanticValue.Text("12:00:00.0000000"));
        SemanticDateComparisons.Check(rule, SemanticValue.Text(value), SemanticPrimitiveType.Time).Status
            .ShouldEqual(earlier ? SemanticRuleStatus.Satisfied : SemanticRuleStatus.Failed);
    }

    [Theory]
    [InlineData("8:30")]
    [InlineData("24:00")]
    [InlineData("12:60")]
    [InlineData("08:30Z")]
    [InlineData("08:30+01:00")]
    [InlineData("08:30:00.12345678")]
    [InlineData("now")]
    public void should_refuse_a_literal_that_is_not_a_time_of_day(string literal) =>
        Bind(Model("Time", clause: $"opensAt < \"{literal}\"")).Success.ShouldBeFalse();
}
