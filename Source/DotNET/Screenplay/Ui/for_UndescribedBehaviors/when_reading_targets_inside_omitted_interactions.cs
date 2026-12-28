// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Ui.for_UndescribedBehaviors;

public class when_reading_targets_inside_omitted_interactions
{
    [Fact]
    void should_report_alternatives_fallback_and_continuations_of_a_binding()
    {
        const string source = """
            behavior Branch
              on click
                when item.status == "open"
                  execute Start
                    on success
                      navigate to Details
                    on failure
                      execute Retry
                otherwise
                  open dialog screen Confirmation
                  open dialog ConfirmationTemplate
                    on result
                      execute Finish
                      navigate to Details
            module Projects
              uses Branch
            """;
        var syntax = new ScreenplayCompiler().Parse(source).Value!;

        var entry = Assert.Single(UndescribedBehaviors.For(syntax));
        Assert.Equal<string>(["Start", "Retry", "Finish"], entry.Commands);
        Assert.Equal<string>(["Details", "Confirmation"], entry.Screens);
    }

    [Fact]
    void should_report_form_submit_navigation_but_not_a_refresh_only_attachment()
    {
        const string source = """
            behavior RefreshList
              on enter
                refresh ListProjects
            module Projects
              uses RefreshList
              form Editor for Save
                on submit navigate to ProjectDetails
            """;
        var syntax = new ScreenplayCompiler().Parse(source).Value!;

        var entry = Assert.Single(UndescribedBehaviors.For(syntax));
        Assert.Equal(("form", "Projects.Editor", "submit"), (entry.OwnerKind, entry.OwnerPath, entry.Trigger));
        Assert.Null(entry.Behavior);
        Assert.Empty(entry.Commands);
        Assert.Equal("ProjectDetails", Assert.Single(entry.Screens));
    }
}
