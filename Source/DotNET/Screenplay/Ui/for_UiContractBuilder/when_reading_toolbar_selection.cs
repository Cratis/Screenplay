// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Serialization;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Ui.for_UiContractBuilder;

public class when_reading_toolbar_selection : Specification
{
    const string Source = """
        module Catalog
          feature Browsing
            slice StateView Browse
              readmodel Book
                bookId String key
              query ListBooks => Book[]
              screen Books
                data Book[] via query ListBooks
                toolbar
                  item details navigate to BookDetails[subject]
                    parameter bookId from item.bookId
              screen BookDetails
        """;

    static ScreenplayWorkspace Workspace(string source) => ScreenplayWorkspace.Create(
        "Catalog",
        [WorkspaceDocument.Create("catalog", PortablePlayPath.Parse("catalog.play"), Encoding.UTF8.GetBytes(source))],
        SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Catalog")));

    [Fact]
    void should_refuse_executable_export_for_a_dialog_screen_that_requires_selection()
    {
        var source = Source
            .Replace("navigate to BookDetails[subject]", "dialog screen BookDetails for item", StringComparison.Ordinal)
            .Replace("    parameter bookId from item.bookId", string.Empty, StringComparison.Ordinal);
        var admission = ExecutableScreens.Admit(Workspace(source));
        admission.Success.ShouldBeFalse();
        Assert.Contains("for item", Assert.Single(admission.Refusals), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(" for item", "item")]
    [InlineData("", null)]
    void should_retain_explicit_parameters_and_refuse_executable_export_only_for_selection(string clause, string? subject)
    {
        var workspace = Workspace(Source.Replace("[subject]", clause, StringComparison.Ordinal));
        var bytes = UiContractJson.Write(UiContractBuilder.For(workspace));
        var navigation = UiContractJson.Read(bytes).Screens.Single(screen => screen.Name == "Books").Navigation.Single();
        (navigation.Screen, navigation.Subject, navigation.Parameters!.Single()).ShouldEqual(("BookDetails", subject, new("bookId", "item.bookId")));
        var admission = ExecutableScreens.Admit(workspace);
        if (subject is not null)
        {
            admission.Success.ShouldBeFalse();
            var refusal = Assert.Single(admission.Refusals);
            Assert.Contains("Books", refusal, StringComparison.Ordinal);
            Assert.Contains("BookDetails", refusal, StringComparison.Ordinal);
            Assert.Contains("for item", refusal, StringComparison.Ordinal);
            return;
        }

        admission.Success.ShouldBeTrue();
        Assert.DoesNotContain("\"subject\"", Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
        var withoutParameter = Workspace(Source.Replace("[subject]", string.Empty, StringComparison.Ordinal)
            .Replace("    parameter bookId from item.bookId", string.Empty, StringComparison.Ordinal));
        var baseline = ExecutableScreens.Admit(withoutParameter);
        baseline.Success.ShouldBeTrue();
        Assert.Equal(SemanticModelSerializer.Serialize(baseline.Compilation!.Model), SemanticModelSerializer.Serialize(admission.Compilation!.Model));
    }
}
