// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Screenplay.for_Documentation.given;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.given;

namespace Cratis.Screenplay.for_Documentation;

public class when_running_the_clock_mapping_fixture : a_semantic_binder
{
    const string RectifiedDate = "2026-03-16";
    const string LateInstant = "2026-03-01T20:00:00Z";

    [Theory]
    [InlineData("", "", "2026-03-01T09:00:00Z", "2026-03-15", "2026-03-01T11:00:00Z")]
    [InlineData("time zone \"UTC\"\n", "        calendar \"Pacific/Auckland\"\n", LateInstant, RectifiedDate, "2026-03-01T22:00:00Z")]
    [InlineData("time zone \"Pacific/Auckland\"\n", "", LateInstant, RectifiedDate, "2026-03-01T22:00:00Z")]
    public void should_persist_the_mapped_clock_values_at_the_command_occurrence(string header, string calendar, string instant, string dueDate, string reminderAt)
    {
        var source = header + Source()
            .Replace("        produces BookBorrowed", calendar + "        produces BookBorrowed", StringComparison.Ordinal)
            .Replace("2026-03-01T09:00:00Z", instant, StringComparison.Ordinal)
            .Replace("2026-03-15", dueDate, StringComparison.Ordinal)
            .Replace("2026-03-01T11:00:00Z", reminderAt, StringComparison.Ordinal);
        var run = Run(source);
        Assert.True(run.Passed, run.Execution.ToString());
        Assert.Single(Assert.IsType<SemanticAccepted>(run.Execution).Facts).Occurred.ShouldEqual(DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture));
    }

    [Fact]
    void should_keep_rejecting_a_past_return_date_before_producing_the_event()
    {
        var source = Source()
            .Replace("        produces BookBorrowed", "        returnBy Date\n        validate\n          returnBy > today message \"A return date must be in the future\"\n        produces BookBorrowed", StringComparison.Ordinal)
            .Replace("        then BookBorrowed", "          returnBy = \"2026-02-28\"\n        then BookBorrowed", StringComparison.Ordinal);
        source = source[..source.IndexOf("        then BookBorrowed", StringComparison.Ordinal)] + "        then error \"A return date must be in the future\"\n";
        var run = Run(source);
        run.Passed.ShouldBeTrue();
        Assert.IsType<SemanticRejected>(run.Execution).Category.ShouldEqual(SemanticRejectionCategory.Validation);
    }

    [Fact]
    void should_refuse_a_deadline_outside_the_supported_date_range()
    {
        var run = Run(Source().Replace("given clock \"2026-03-01T09:00:00Z\"", "given clock \"9999-12-30T09:00:00Z\"", StringComparison.Ordinal));
        Assert.IsType<SemanticRejected>(run.Execution).Category.ShouldEqual(SemanticRejectionCategory.Contract);
    }

    [Fact]
    void should_refuse_to_choose_an_instant_when_the_scenario_has_no_clock()
    {
        var run = Run(Source().Replace("        given clock \"2026-03-01T09:00:00Z\"\n", "", StringComparison.Ordinal));
        Assert.IsType<SemanticRejected>(run.Execution).Category.ShouldEqual(SemanticRejectionCategory.Contract);
    }

    static string Source() => File.ReadAllText(Path.Combine(DocumentationExamples.Root(), "screenplay", "fixtures", "clock-mapping.play"));

    SemanticSpecificationRun Run(string source)
    {
        var bound = Bind(source);
        Assert.True(bound.Success, string.Join('\n', bound.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")));
        var plan = SemanticExecutionPlan.Compile(bound.Value!.Model).Plan!;
        return new SemanticSpecificationRunner().Run(plan, plan.Specifications.Values.Single().Id);
    }
}
