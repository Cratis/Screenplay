// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_a_fixed_screen_filter : given.a_refactoring_workspace
{
    const string Source = """
        module Catalog
          feature Books
            slice StateView List
              readmodel Book
                title String
              query SearchBooks => Book[]
                filter search String optional matching title contains search
              screen Books
                data Book[] via query SearchBooks
                  filter search = "History"
        """;

    void Establish() => Workspace = ScreenplayWorkspace.Create(
        "Catalog", [Document("catalog", "catalog.play", Source)], SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Catalog")));

    [Theory]
    [InlineData(true, "FindBooks", "search")]
    [InlineData(false, "SearchBooks", "term")]
    void should_keep_the_fixed_value_linked_to_the_renamed_declaration(bool renameQuery, string query, string argument)
    {
        var request = renameQuery ? Rename<QuerySyntax>("SearchBooks", query) : Rename<QueryParameterSyntax>("search", argument);
        var result = Workspace.ProposeRename(request);
        Assert.True(result.Accepted, string.Join('\n', result.Conflicts.Select(conflict => conflict.Message)));
        var compiled = new ScreenplayCompiler().Compile(result.Workspace!.Documents.Single().Text);
        Assert.Empty(compiled.Diagnostics);
        var data = compiled.Value!.Modules.Single().Features.Single().Slices.Single().Screens.Single().Directives.OfType<ScreenDataSyntax>().Single();
        data.Query.ShouldEqual(query);
        var filter = data.Filters.Single();
        filter.Argument.ShouldEqual(argument);
        Assert.Equal("History", Assert.IsType<LiteralExpressionSyntax>(filter.Value).Value);
    }
}
