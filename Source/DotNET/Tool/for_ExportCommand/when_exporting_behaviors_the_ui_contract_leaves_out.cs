// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Tool.for_ExportCommand;

[PerFactSpecificationLifecycle]
public class when_exporting_behaviors_the_ui_contract_leaves_out : given.a_renderable_model
{
    const string Behaviors = """
        behavior RunCommand
          parameter command
          on click
            execute command
        behavior RefreshOnEnter
          parameter query
          on enter
            refresh query
        """;

    const string Module = """
        module Projects
          on enter
            navigate to Projects
        """;

    const string QueryWithScreens = """
        query GetProjects => Projects[]
              screen Projects
                data Projects[] via query GetProjects
                uses RunCommand
                  command RegisterProject
                uses RefreshOnEnter
                  query GetProjects
                on click
                  navigate to ProjectDetails
              screen ProjectDetails
                title "Project details"
        """;

    void Establish() => Write(Root, $"{Behaviors}\n{Source.Replace("module Projects", Module, StringComparison.Ordinal).Replace("query GetProjects => Projects[]", QueryWithScreens, StringComparison.Ordinal)}");

    [Theory]
    [InlineData("ui")]
    [InlineData("screens")]
    void should_report_only_the_omitted_command_and_navigation_on_stderr(string format)
    {
        var arguments = format == "ui" ? new[] { "export", Root, "--format", "ui" } : ["export", Root, "--screens"];
        ToolCommands.Run(arguments, Output, Error).ShouldEqual(0);

        using var document = JsonDocument.Parse(Output.ToString());
        document.RootElement.ValueKind.ShouldEqual(JsonValueKind.Object);
        Output.ToString().ShouldNotContain("warning:");
        Error.ToString().ShouldEqual(
            $"warning: module 'Projects' on enter, which navigates to Projects; the exported screens do not describe it.{Environment.NewLine}" +
            $"warning: screen 'Projects.Registration.List.Projects' uses 'RunCommand', which runs RegisterProject; the exported screens do not describe it.{Environment.NewLine}");
    }
}
