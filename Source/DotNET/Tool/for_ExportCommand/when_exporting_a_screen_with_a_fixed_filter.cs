// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Ui;

namespace Cratis.Screenplay.Tool.for_ExportCommand;

public class when_exporting_a_screen_with_a_fixed_filter : Tool.given.a_renderable_model
{
    const string Details = """
              query GetProjects => Projects[]
                filter archived Bool optional
              screen Projects
                data Projects[] via query GetProjects
                  filter archived = false
          feature Archive
        """;

    void Establish() => Write(Root, Source.Replace("      query GetProjects => Projects[]\n  feature Archive", Details, StringComparison.Ordinal));

    [Fact]
    void should_export_the_caller_supplied_argument_as_a_scalar()
    {
        ToolCommands.Run(["export", Root, "--format", "ui"], Output, Error).ShouldEqual(0);
        var screen = UiContractJson.Read(Encoding.UTF8.GetBytes(Output.ToString())).Screens.Single();
        var filter = screen.Data.Single().Filters!.Single();
        filter.Argument.ShouldEqual("archived");
        filter.Value.GetBoolean().ShouldBeFalse();
    }
}
