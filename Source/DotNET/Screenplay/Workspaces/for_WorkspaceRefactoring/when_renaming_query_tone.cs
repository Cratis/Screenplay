// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_query_tone : given.a_refactoring_workspace
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_update_the_columns_of_the_query_without_changing_another_query(bool withQualifiedProjection)
    {
        const string source = """
            module Billing
              feature Invoices
                slice StateView Invoices
                  readmodel Invoice
                    dueDate Date
                  query OverdueInvoices => Invoice[]
                    tone status
                      danger "Overdue" when dueDate < today
                  query UpcomingInvoices => Invoice[]
                    tone status
                      warning "Due" when dueDate == today
                  screen Overdue
                    data Invoice[] via query OverdueInvoices
                    table Invoice
                      column status
                  screen Upcoming
                    data Invoice[] via query UpcomingInvoices
                    table Invoice
                      column status
            """;
        const string projection = """
                  event InvoiceRecorded
                    dueDate Date
                  projection RecordedInvoice => Billing.Invoices.Invoices.Invoice
                    from InvoiceRecorded
                      dueDate = dueDate
            """;
        Workspace = ScreenplayWorkspace.Create("Billing", [Document("billing", "billing.play", withQualifiedProjection ? $"{source}\n{projection}" : source)],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Billing")));
        var result = Workspace.ProposeRename(Rename<QueryToneSyntax>("status", "dueState"));
        Assert.True(result.Accepted, string.Join('\n', result.Conflicts.Select(conflict => conflict.Message)));
        var compiled = new ScreenplayCompiler().Compile(result.Workspace!.Documents.Single().Text);
        Assert.True(compiled.Success);
        var slice = compiled.Value!.Modules.Single().Features.Single().Slices.Single();
        Assert.Equal(new[] { "dueState", "status" }, slice.Queries.SelectMany(query => query.Tones).Select(tone => tone.Field));
        Assert.Equal(new[] { "dueState", "status" }, slice.Screens.SelectMany(screen => screen.Directives.OfType<ScreenTableSyntax>()).SelectMany(table => table.Columns).Select(column => column.Property));
    }
}
