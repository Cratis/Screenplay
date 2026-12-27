// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_ExportCommand;

[PerFactSpecificationLifecycle]
public class when_exporting_a_scope_whose_screens_share_behaviors : given.a_renderable_model
{
    const string Shared = """
        behavior RunCommand
          parameter command
          on click
            execute command
        screen Inbox
          title "Inbox"
          uses RunCommand
            command RegisterProject
        screen Settings
          title "Settings"
          uses RunCommand
            command RegisterProject
        """;

    const string Module = """
        module Projects
          form Editor for RegisterProject
            on submit navigate to Projects
        """;

    const string List = """
        query GetProjects => Projects[]
              uses screen Inbox
              screen Projects
                data Projects[] via query GetProjects
        """;

    const string Preferences = """
        slice StateView Preferences
              uses screen Settings
        """;

    void Establish() => Write(Root, $"{Shared}\n{Source
        .Replace("module Projects", Module, StringComparison.Ordinal)
        .Replace("query GetProjects => Projects[]", List, StringComparison.Ordinal)
        .Replace("slice StateView Preferences", Preferences, StringComparison.Ordinal)}");

    [Fact]
    void should_warn_about_the_adopted_screen_and_the_form_with_the_ui_contract()
    {
        ToolCommands.Run(["export", Root, "--format", "ui", "--scope", "Projects.Registration.List"], Output, Error).ShouldEqual(0);
        Error.ToString().ShouldEqual(Warnings("screen 'Inbox' uses 'RunCommand', which runs RegisterProject", "form 'Projects.Editor' on submit navigates to Projects"));
    }

    [Fact]
    void should_also_warn_about_the_screen_another_slice_adopts_with_the_executable_model()
    {
        ToolCommands.Run(["export", Root, "--screens", "--scope", "Projects.Registration.List"], Output, Error).ShouldEqual(0);
        Error.ToString().ShouldEqual(Warnings(
            "screen 'Inbox' uses 'RunCommand', which runs RegisterProject",
            "screen 'Settings' uses 'RunCommand', which runs RegisterProject",
            "form 'Projects.Editor' on submit navigates to Projects"));
    }

    static string Warnings(params string[] omissions) =>
        string.Concat(omissions.Select(omission => $"warning: {omission}; the exported screens do not describe it.{Environment.NewLine}"));
}
