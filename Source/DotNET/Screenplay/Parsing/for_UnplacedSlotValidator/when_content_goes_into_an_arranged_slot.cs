// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.for_ScreenplayCompiler.given;

namespace Cratis.Screenplay.Parsing.for_UnplacedSlotValidator;

public class when_content_goes_into_an_arranged_slot : a_compiler
{
    const string Flow = "arrangement flow\n    row\n      nav width 220\n      main grow";
    const string FlowWithOverride = Flow + "\n    when width compact\n      column\n        content";
    const string Freeform = "arrangement freeform\n    variant width regular, height regular\n      place main at 0,0 size fill,fill";
    const string FreeformHidden = Freeform + "\n      place content hidden";

    [Theory]
    [InlineData(Flow, "content", 1)]
    [InlineData(Flow, "main", 0)]
    [InlineData(FlowWithOverride, "content", 0)]
    [InlineData(Freeform, "content", 1)]
    [InlineData(FreeformHidden, "content", 0)]
    [InlineData("", "content", 0)]
    void should_report_a_template_that_fits_a_slot_the_layout_never_places(string arrangement, string slot, int expected) =>
        Reported($"{Layout("ClubShell", arrangement)}\nmodule Lending\n  screen template FilteredList\n    category List\n    fits slot {slot}\n    body\n", $"fits slot {slot}")
            .Count.ShouldEqual(expected);

    [Fact]
    void should_not_report_a_template_that_another_layout_can_show() =>
        Reported($"{Layout("ClubShell", Flow)}\n{Layout("PortalShell", "arrangement flow\n    content")}\nmodule Lending\n  screen template FilteredList\n    category List\n    fits slot content\n    body\n", "fits slot content")
            .ShouldBeEmpty();

    [Theory]
    [InlineData("body", 0)]
    [InlineData("aside", 1)]
    void should_report_a_screen_that_fills_a_slot_its_template_never_places(string slot, int expected) =>
        Reported(
            $"module Lending\n  screen template FilteredList\n    category List\n    body\n    aside\n    arrangement flow\n      body grow\n  feature Loans\n    slice StateView Overview\n      screen Overview\n        template FilteredList\n          {slot}\n            title \"Loans\"\n",
            slot).Count.ShouldEqual(expected);

    static string Layout(string name, string arrangement) =>
        $"layout {name}\n  category Shell\n  nav pane\n  main page routed primary\n  content\n  {arrangement}\n";

    List<Diagnostic> Reported(string source, string at)
    {
        var result = _compiler.Compile(source);
        result.Success.ShouldBeTrue();
        var found = result.Diagnostics.Where(diagnostic => diagnostic.Code == DiagnosticCodes.SlotNeverPlaced).ToList();
        foreach (var diagnostic in found)
        {
            diagnostic.Severity.ShouldEqual(DiagnosticSeverity.Warning);
            source.Split('\n')[diagnostic.Location.Line - 1].Trim().ShouldEqual(at);
        }

        return found;
    }
}
