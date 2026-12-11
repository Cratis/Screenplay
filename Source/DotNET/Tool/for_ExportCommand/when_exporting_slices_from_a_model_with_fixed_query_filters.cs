// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Tool.for_ExportCommand;

public class when_exporting_slices_from_a_model_with_fixed_query_filters : Tool.given.a_renderable_model
{
    [Theory]
    [InlineData("Overdue", 71u)]
    [InlineData("AllTasks", 1u)]
    [InlineData("RankedTasks", 14u)]
    void should_export_a_slice_at_its_applicable_version(string slice, uint version)
    {
        const string source = """
            module Work
              feature Tasks
                slice StateView Overdue
                  readmodel OverdueTask
                    taskId String
                    dueOn Date
                  query GetOverdue => OverdueTask[]
                    filter dueOn < today
                slice StateView AllTasks
                  readmodel TaskView
                    taskId String
                    dueOn Date
                  query GetAll => TaskView[]
                slice StateView RankedTasks
                  readmodel RankedTask
                    taskId String
                    rank Int
                  query GetRanked => RankedTask[]
                    filter rank Int optional
            """;
        Write(Root, source);

        var exitCode = ToolCommands.Run(["export", Root, "--scope", $"Work.Tasks.{slice}"], Output, Error);

        Assert.True(exitCode == 0, Error.ToString());
        var exported = SemanticModelSerializer.Deserialize(Encoding.UTF8.GetBytes(Output.ToString()));
        Assert.Equal(new LanguageVersion(version, 0), exported.LanguageVersion);
        Assert.Equal(new SemanticVersion(version, 0), exported.SemanticVersion);
        Assert.Equal(slice, exported.Application.Modules.Single().Features.Single().Slices.Single().Name);
    }
}
