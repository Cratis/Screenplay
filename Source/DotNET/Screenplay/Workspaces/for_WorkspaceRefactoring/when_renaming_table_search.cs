// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_table_search : given.a_refactoring_workspace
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
                data Book[] via query SearchBooks
                table Book
                  search sets SearchBooks.search
        """;

    void Establish() => Workspace = ScreenplayWorkspace.Create(
        "Catalog",
        [Document("catalog", "catalog.play", Source)],
        SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Catalog")));

    [Theory]
    [InlineData(false, "SearchBooks", "term")]
    [InlineData(true, "FindBooks", "search")]
    void should_preserve_the_link_to_the_query_and_filter(bool renameQuery, string query, string argument)
    {
        var request = renameQuery ? Rename<QuerySyntax>("SearchBooks", query) : Rename<QueryParameterSyntax>("search", argument);
        var result = Workspace.ProposeRename(request);
        Assert.True(result.Accepted, string.Join('\n', result.Conflicts.Select(conflict => conflict.Message)));
        var slice = new ScreenplayCompiler().Compile(result.Workspace!.Documents.Single().Text).Value!.Modules.Single().Features.Single().Slices.Single();
        var search = slice.Screens.Single().Directives.OfType<ScreenTableSyntax>().Single().Search!;
        var declaration = slice.Queries.Single();
        var filter = declaration.Filters.Single();
        search.Query.ShouldEqual(declaration.Name);
        search.Query.ShouldEqual(query);
        search.Parameter.ShouldEqual(filter.Name);
        search.Parameter.ShouldEqual(argument);
        var match = Assert.IsType<LogicalConditionSyntax>(filter.Matching);
        foreach (var comparison in new[] { match.Left, match.Right }.Cast<ComparisonConditionSyntax>())
            ((PathExpressionSyntax)comparison.Right).Path.ShouldEqual(argument);
    }
}
