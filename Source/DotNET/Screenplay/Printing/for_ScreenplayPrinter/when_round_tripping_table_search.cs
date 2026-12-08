// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;
using Cratis.Screenplay.Ui;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_table_search : Specification
{
    const string Source = """
        module Catalog
          feature Browsing
            slice StateView Browse
              readmodel Book
                bookId String key
                title String
                author String
              query SearchBooks => Book[]
                filter search String optional matching title contains search or author starts with search
              screen Books
                data Book[] via query Catalog.Browsing.Browse.SearchBooks
                table Book
                  search sets Catalog.Browsing.Browse.SearchBooks.search label $strings.books.search
                  column title
        """;

    [Fact]
    void should_preserve_the_search_binding_and_matched_fields()
    {
        var syntax = new ScreenplayCompiler().Compile(Source).Value!;
        var printed = new ScreenplayPrinter().Print((ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(syntax)));
        var workspace = ScreenplayWorkspace.Create(
            "Catalog",
            [WorkspaceDocument.Create("catalog", PortablePlayPath.Parse("catalog.play"), Encoding.UTF8.GetBytes(printed))],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Catalog")));
        Assert.True(workspace.Compilation.Success, string.Join('\n', workspace.Compilation.Diagnostics.Select(diagnostic => diagnostic.Message)));
        var contract = UiContractJson.Read(UiContractJson.Write(UiContractBuilder.For(workspace)));
        var screen = contract.Screens.Single();
        var search = Assert.Single(screen.Layout.Regions.Where(region => region.Kind == "list")).Search!;
        search.Query.ShouldEqual(screen.Data.Single().Query);
        search.Query.ShouldEqual("SearchBooks");
        search.Argument.ShouldEqual("search");
        Assert.Equal(new[] { "title", "author" }, search.Fields);
        search.Label.ShouldEqual("$strings.books.search");
    }
}
