// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_a_query_with_a_fixed_filter : given.a_refactoring_workspace
{
    [Fact]
    void should_preserve_the_printed_predicate_and_caller_filter()
    {
        const string source = """
            module Billing
              feature Invoices
                slice StateView Invoices
                  readmodel Invoice
                    dueDate Date
                    customer String
                  query OverdueInvoices => Invoice[]
                    filter dueDate < today - 1 day
                    filter customer String optional
            """;
        Workspace = ScreenplayWorkspace.Create("Billing", [Document("billing", "billing.play", source)],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Billing")));

        var result = Workspace.ProposeRename(Rename<QuerySyntax>("OverdueInvoices", "LateInvoices"));

        Assert.True(result.Accepted, string.Join('\n', result.Conflicts.Select(conflict => conflict.Message)));
        var compiled = new ScreenplayCompiler().Compile(result.Workspace!.Documents.Single().Text);
        Assert.True(compiled.Success, string.Join('\n', compiled.Diagnostics.Select(diagnostic => diagnostic.Message)));
        var query = compiled.Value!.Modules.Single().Features.Single().Slices.Single().Queries.Single();
        var comparison = Assert.IsType<ComparisonConditionSyntax>(Assert.Single(query.RowFilters).Condition);
        Assert.Equal("LateInvoices", query.Name);
        Assert.Equal("dueDate", comparison.Left);
        Assert.Equal("today", Assert.IsType<ClockOffsetExpressionSyntax>(comparison.Right).Clock);
        Assert.Equal("customer", Assert.Single(query.Filters).Name);
    }
}
