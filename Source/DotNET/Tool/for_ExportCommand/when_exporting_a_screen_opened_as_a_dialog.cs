// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Tool.for_ExportCommand;

public class when_exporting_a_screen_opened_as_a_dialog : given.a_renderable_model
{
    const string WithDialog = """
        module Projects
          feature Registration
            slice StateView List
              readmodel Project
                projectId String
              query GetProjects => Project[]
              screen Projects
                title "Projects"
                data Project[] via query GetProjects
                on click
                  open dialog screen ProjectDetails
              screen ProjectDetails
                title "Project Details"
                fits dialog
        """;

    int _exitCode;

    void Establish() => Write(Root, WithDialog);

    void Because() => _exitCode = ToolCommands.Run(["export", Root, "--screens"], Output, Error);

    [Fact] void should_export_successfully() => _exitCode.ShouldEqual(0);

    [Fact]
    void should_carry_the_dialog_navigation()
    {
        var model = SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(Output.ToString()));
        var opening = model.Application.Modules.Single().Features.Single().Slices.Single().Screens.Single(screen => screen.Name == "Projects").Navigation.Single();
        (model.SemanticVersion, opening.Opens).ShouldEqual((SemanticVersion.V84, "screen-dialog"));
    }
}
