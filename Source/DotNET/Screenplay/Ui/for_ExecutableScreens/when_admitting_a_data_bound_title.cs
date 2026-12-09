// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Comparison;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Ui.for_UiContractBuilder.given;

namespace Cratis.Screenplay.Ui.for_ExecutableScreens;

public class when_admitting_a_data_bound_title
{
    [Theory]
    [InlineData("title \"Book\" from data CatalogEntry.title")]
    [InlineData("section heading\n          title $strings.book from data CatalogEntry.title")]
    void should_identify_the_same_item_in_each_rendering_contract(string title)
    {
        var source = a_lending_model_with_screens.Source.Replace("title \"Book\"", title, StringComparison.Ordinal);
        var workspace = ComparedModel.FromSources("Lending", new Dictionary<string, string> { ["application.play"] = source }).Workspace;
        var admitted = ExecutableScreens.Admit(workspace);
        Assert.True(admitted.Success, string.Join('\n', admitted.Refusals));
        var model = admitted.Compilation!.Model;
        Assert.Equal(SemanticVersion.V65, model.SemanticVersion);
        var sourceContract = UiContractBuilder.For(workspace);
        var executableContract = UiContractBuilder.For(model);
        var fromSource = UiContractJson.Read(UiContractJson.Write(sourceContract)).Screens.Single(screen => screen.Name == "BookDetails");
        var fromModel = executableContract.Screens.Single(screen => screen.Name == "BookDetails");
        Assert.Equal(title.Contains("$strings", StringComparison.Ordinal) ? "$strings.book" : "Book", fromSource.Title);
        Assert.Equal(fromSource.Title, fromModel.Title);
        Assert.Equal(new UiScreenTitleBinding(fromSource.Data.Single().QueryId!, "title"), fromSource.TitleFrom);
        Assert.Equal(fromSource.TitleFrom, fromModel.TitleFrom);
        Assert.Null(executableContract.Screens.Single(screen => screen.Name == "BookCatalog").TitleFrom);
    }
}
