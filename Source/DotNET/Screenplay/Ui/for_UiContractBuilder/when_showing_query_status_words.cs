// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Comparison;

namespace Cratis.Screenplay.Ui.for_UiContractBuilder;

public class when_showing_query_status_words
{
    [Fact]
    void should_use_the_query_tone_field_and_render_words_as_a_status_column()
    {
        const string source = """
            module Billing
              feature Invoices
                slice StateView OpenInvoices
                  readmodel InvoiceSummary
                    dueDate Date
                  query ListOpenInvoices => InvoiceSummary[]
                    tone dueState
                      danger "Overdue" when dueDate < today
                      otherwise success "Not due"
                  screen Invoices
                    data InvoiceSummary[] via query ListOpenInvoices
                    table InvoiceSummary
                      column dueDate
                      column dueState label "Due"
            """;
        var compilation = new ScreenplayCompiler().Compile(source);
        Assert.True(compilation.Success);
        var contract = UiContractJson.Read(UiContractJson.Write(UiContractBuilder.For(compilation.Value!, null, "Billing")));
        var screen = Assert.Single(contract.Screens);
        Assert.Equal("dueStateTone", Assert.Single(screen.Layout.Regions).ToneField);
        var fields = Assert.Single(screen.Data).Fields;
        var status = Assert.Single(fields, field => field.Kind == "status");
        Assert.Equal("dueState", status.Property);
        Assert.Equal("danger", status.Tones!["Overdue"]);
        Assert.Equal("success", status.Tones["Not due"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_not_borrow_a_tone_from_another_query_over_the_same_read_model(bool executable)
    {
        const string source = """
            module Billing
              feature Invoices
                slice StateView OpenInvoices
                  readmodel InvoiceSummary
                    invoiceId String key
                    dueDate Date
                  query ListOpenInvoices => InvoiceSummary[]
                    tone dueState
                      danger "Overdue" when dueDate < today
                  query ListInvoices => InvoiceSummary[]
                  screen MixedLists
                    data InvoiceSummary[] via query ListOpenInvoices
                    data InvoiceSummary[] via query ListInvoices
                    table InvoiceSummary
                      column dueDate
                      column dueState
            """;
        var workspace = ComparedModel.FromSources("Billing", new Dictionary<string, string> { ["billing.play"] = source }).Workspace;
        Assert.True(workspace.Compilation.Success, string.Join('\n', workspace.Compilation.Diagnostics));
        var admitted = ExecutableScreens.Admit(workspace);
        Assert.True(admitted.Success, string.Join('\n', admitted.Refusals));
        var contract = executable ? UiContractBuilder.For(admitted.Compilation!.Model) : UiContractBuilder.For(workspace);
        var screen = Assert.Single(contract.Screens);
        Assert.Equal(2, screen.Data.Count);
        Assert.Null(Assert.Single(screen.Layout.Regions).ToneField);
    }
}
