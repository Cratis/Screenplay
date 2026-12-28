// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Comparison;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Ui.for_ExecutableScreens;

public class when_admitting_constant_screen_data_filters
{
    const string Filters = "            filter budget = 10.50\n            filter archived = false\n";

    const string Source = """
        module Projects
          feature Tracking
            slice StateView ListProjects
              readmodel ProjectView
                projectId Uuid key
                archived Bool
                budget Decimal
              query ListProjects => observable ProjectView[]
                filter archived Bool optional
                filter budget Decimal optional
              screen Projects
                data ProjectView[] via query ListProjects
        """ + "\n";

    [Fact]
    void should_emit_identical_ui_data_after_an_executable_round_trip()
    {
        var workspace = ComparedModel.FromSources("Projects", new Dictionary<string, string> { ["projects.play"] = Source + Filters }).Workspace;
        var model = Admit(workspace);
        Assert.Equal(SemanticVersion.V66, model.SemanticVersion);
        var canonical = SemanticModelSerializer.Serialize(model);
        var roundTripped = SemanticModelSerializer.Deserialize(canonical);
        Assert.Equal(canonical, SemanticModelSerializer.Serialize(roundTripped));

        var authoring = DataJson(UiContractBuilder.For(workspace));
        var executableContract = UiContractBuilder.For(roundTripped);
        var bytes = UiContractJson.Write(executableContract);
        Assert.Equal(bytes, UiContractJson.Write(UiContractJson.Read(bytes)));
        var executable = DataJson(executableContract);
        Assert.Equal(authoring.GetRawText(), executable.GetRawText());
        var values = executable.GetProperty("filters").EnumerateArray().ToDictionary(filter => filter.GetProperty("argument").GetString()!, filter => filter.GetProperty("value"), StringComparer.Ordinal);
        Assert.Equal(2, values.Count);
        Assert.False(values["archived"].GetBoolean());
        Assert.Equal(10.50m, values["budget"].GetDecimal());
    }

    [Fact]
    void should_omit_filters_and_keep_the_prior_version_without_a_constant()
    {
        var workspace = ComparedModel.FromSources("Projects", new Dictionary<string, string> { ["projects.play"] = Source }).Workspace;
        var model = Admit(workspace);
        Assert.True(model.SemanticVersion.Major < SemanticVersion.V66.Major);
        Assert.False(DataJson(UiContractBuilder.For(model)).TryGetProperty("filters", out _));
    }

    [Theory]
    [InlineData("Time", "")]
    [InlineData("OpeningTime", "concept OpeningTime : Time\n")]
    void should_admit_a_short_time_of_day_in_its_canonical_spelling(string type, string concepts)
    {
        var source = concepts + Source.Replace("budget Decimal", $"budget {type}", StringComparison.Ordinal) + "            filter budget = \"08:30\"\n";
        var workspace = ComparedModel.FromSources("Projects", new Dictionary<string, string> { ["projects.play"] = source }).Workspace;

        var roundTripped = SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(Admit(workspace)));

        var executable = DataJson(UiContractBuilder.For(roundTripped));
        Assert.Equal(DataJson(UiContractBuilder.For(workspace)).GetRawText(), executable.GetRawText());
        Assert.Equal("08:30:00.0000000", executable.GetProperty("filters")[0].GetProperty("value").GetString());
    }

    static ExecutableSemanticModel Admit(Workspaces.ScreenplayWorkspace workspace)
    {
        var admitted = ExecutableScreens.Admit(workspace);
        Assert.True(admitted.Success, string.Join('\n', admitted.Refusals));
        return admitted.Compilation!.Model;
    }

    static JsonElement DataJson(UiContract contract)
    {
        using var document = JsonDocument.Parse(UiContractJson.Write(contract));
        return document.RootElement.GetProperty("screens")[0].GetProperty("data")[0].Clone();
    }
}
