// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_clock_operands.given;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_a_clock_mapping_source : a_clock_binder
{
    [Theory]
    [InlineData("Date", "today + 14 days")]
    [InlineData("Date", "today")]
    [InlineData("Date", "date of now")]
    [InlineData("Date", "date of now + 2 hours")]
    [InlineData("DateTime", "now + 2 hours")]
    public void should_bind_the_clock_without_adding_a_command_input(string type, string operand)
    {
        var result = BindClock(Mapping(type, operand));
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")));
        result.Value!.SemanticVersion.Major.ShouldEqual(62u);
        var command = Command(result.Value);
        command.Properties.Select(property => property.Name).ShouldNotContain("deadline");
        command.Produces.Single().Mappings.Single().Source.Kind.ToString().ShouldEqual("Clock");
    }

    [Fact]
    void should_prefer_a_command_property_over_the_bare_clock()
    {
        var result = BindClock(Mapping("Date", "today", "        today Date\n"));
        Assert.True(result.Success);
        Command(result.Value!).Produces.Single().Mappings.Single().Source.ShouldBeOfExactType<SemanticResolvedExpression>();
        result.Value!.SemanticVersion.Major.ShouldBeLessThan(62u);
    }

    [Theory]
    [InlineData("today + 3 hours")]
    [InlineData("date of dueDate")]
    public void should_refuse_clock_forms_that_do_not_compute_a_portable_date(string operand) =>
        BindClock(Mapping("Date", operand)).Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax);

    [Theory]
    [InlineData("    slice Automation A\n      reaction React\n        when Done\n          produces Applied\n            for \"item\"\n            date = today + 14 days\n      event Applied\n        date Date\n")]
    [InlineData("    slice Automation A\n      reaction React\n        when Done\n          invokes C\n            id = \"item\"\n            dueDate = today + 14 days\n")]
    public void should_refuse_clock_mappings_in_other_scopes(string slice)
    {
        var source = Source("        produces Done\n          for id\n          id = id\n");
        var withEventKey = source.Replace("      event Done\n", "      event Done\n        id String\n", StringComparison.Ordinal);
        BindClock(withEventKey + slice).Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax);
    }

    [Fact]
    void should_not_allow_a_clock_as_a_projection_source() =>
        new ScreenplayCompiler().Compile(Source("        produces Done\n          for id\n") + "    slice StateView V\n      readmodel Summary\n        id String\n        date Date\n      projection Project => Summary\n        from Done key id\n          date = today + 14 days\n")
            .Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidExpression);

    [Fact]
    void should_not_allow_a_clock_as_a_production_route() =>
        new ScreenplayCompiler().Compile(Source("        produces Done\n          stream today + 14 days\n          for id\n"))
            .Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidCommandStream);

    [Theory]
    [InlineData("String")]
    [InlineData("DateTime")]
    [InlineData("Date[]")]
    public void should_report_a_type_mismatch_without_binding(string type) =>
        new ScreenplayCompiler().Compile(Mapping(type, "today + 14 days")).Diagnostics.ShouldContain(diagnostic => diagnostic.Code == "PLAY1181");

    static string Mapping(string type, string operand, string properties = "") =>
        Source($"{properties}        produces Done\n          for id\n          deadline = {operand}\n")
            .Replace("      event Done\n", $"      event Done\n        deadline {type}\n", StringComparison.Ordinal);
}
