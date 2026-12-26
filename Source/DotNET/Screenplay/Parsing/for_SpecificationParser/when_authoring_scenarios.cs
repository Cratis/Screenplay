// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Parsing.for_SpecificationParser;

public class when_authoring_scenarios
{
    const string Source = """
        module Orders
          feature Fulfillment
            scenario PlaceAndPay
              step Place
                when PlaceOrder step = "first"
                then Placed
              step Pay
                when PayOrder scenario = "first"
                then Paid
            slice StateChange Placing
              command PlaceOrder
                step String
                produces Placed
              event Placed
            slice StateChange Paying
              command PayOrder
                scenario String
                produces Paid
              event Paid
        """;

    [Fact]
    void should_round_trip_an_ordered_scenario_without_creating_slice_specifications()
    {
        var compiler = new ScreenplayCompiler();
        var printer = new ScreenplayPrinter();
        var application = compiler.Compile(Source).Value!;
        var feature = application.Modules.Single().Features.Single();
        feature.Scenarios.Single().Steps.Select(step => step.Name).ShouldEqual(["Place", "Pay"]);
        feature.Slices.SelectMany(slice => slice.Specifications).ShouldBeEmpty();
        var restored = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(application));
        var printed = printer.Print(restored);
        printer.Print(compiler.Compile(printed).Value!).ShouldEqual(printed);
    }

    [Theory]
    [InlineData("scenario", DiagnosticCodes.InvalidScenarioDeclaration, 3)]
    [InlineData("scenario Delivery", DiagnosticCodes.ScenarioNeedsStep, 3)]
    [InlineData("scenario Delivery\n      step Start", DiagnosticCodes.ScenarioStepNeedsOneAction, 4)]
    [InlineData("scenario Delivery\n      step Start\n        when Place\n        when Pay", DiagnosticCodes.ScenarioStepNeedsOneAction, 6)]
    [InlineData("scenario Delivery\n      step Start\n        given clock \"2026-10-05T08:00:00Z\"", DiagnosticCodes.InvalidScenarioDeclaration, 5)]
    [InlineData("scenario Delivery\n      step Start\n        when Place\n      step Start\n        when Pay", DiagnosticCodes.DuplicateScenarioName, 6)]
    void should_report_the_invalid_form_at_its_source(string body, string code, int line)
    {
        var parsed = new ScreenplayCompiler().Parse($"module Orders\n  feature Fulfillment\n    {body}");
        var diagnostic = Assert.Single(parsed.Diagnostics);
        diagnostic.Code.ShouldEqual(code);
        diagnostic.Severity.ShouldEqual(DiagnosticSeverity.Error);
        diagnostic.Location.Line.ShouldEqual(line);
    }

    [Theory]
    [InlineData("when PayOrder", "when PayAnotherOrder")]
    [InlineData("then Paid", "then UnknownEvent")]
    [InlineData("PayOrder scenario =", "PayOrder unknown =")]
    void should_check_references_against_declarations_in_other_slices(string authored, string unresolved)
    {
        var compiler = new ScreenplayCompiler();
        compiler.Compile(Source).Diagnostics.ShouldBeEmpty();
        var broken = compiler.Compile(Source.Replace(authored, unresolved, StringComparison.Ordinal));
        Assert.Contains(broken.Diagnostics, diagnostic => diagnostic.Code == DiagnosticCodes.InvalidSemanticBinding);
    }

    [Theory]
    [InlineData("when query Missing", DiagnosticCodes.InvalidSemanticBinding)]
    [InlineData("when PlaceOrder step = \"first\"\n        then query Missing", DiagnosticCodes.InvalidSemanticBinding)]
    [InlineData("when trigger Missing", DiagnosticCodes.UnknownSpecificationTrigger)]
    [InlineData("when capture Missing", DiagnosticCodes.UnknownSpecificationCapture)]
    void should_report_an_unknown_name_in_a_step(string step, string code)
    {
        var result = new ScreenplayCompiler().Compile(Source.Replace("when PlaceOrder step = \"first\"\n        then Placed", step, StringComparison.Ordinal));
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == code);
    }
}
