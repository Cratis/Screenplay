// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Ui;

namespace Cratis.Screenplay.Tool.for_ExportCommand;

public class when_exporting_a_data_bound_title : Tool.given.a_renderable_model
{
    const string Details = """
              query GetProject => Projects optional
                by projectId ProjectId
              screen Project
                title "Project" from data Projects.name
                data Projects via query GetProject by projectId
          feature Archive
        """;

    void Establish() => Write(Root, Source.Replace("      query GetProjects => Projects[]\n  feature Archive", Details, StringComparison.Ordinal));

    [Fact]
    void should_identify_the_item_and_property_without_replacing_the_fallback()
    {
        ToolCommands.Run(["export", Root, "--format", "ui"], Output, Error).ShouldEqual(0);
        var screen = UiContractJson.Read(Encoding.UTF8.GetBytes(Output.ToString())).Screens.Single();
        screen.Title.ShouldEqual("Project");
        screen.TitleFrom.ShouldEqual(new UiScreenTitleBinding(screen.Data.Single().QueryId!, "name"));
    }
}
