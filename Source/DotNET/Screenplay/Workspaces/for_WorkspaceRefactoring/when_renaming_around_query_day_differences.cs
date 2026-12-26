// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Ui;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_around_query_day_differences : given.a_refactoring_workspace
{
    const string Source = """
        module Billing
          feature Invoices
            slice StateView Invoices
              readmodel Invoice
                invoiceId String key
                dueDate Date
                issuedAt DateTime
              query OverdueInvoices => Invoice[]
                compute daysLate = days from dueDate to today
              query UpcomingInvoices => Invoice[]
                compute daysLate = days from today to dueDate
              screen Overdue
                data Invoice[] via query OverdueInvoices
                table Invoice
                  column daysLate label "Days late"
              screen Upcoming
                data Invoice[] via query UpcomingInvoices
                table Invoice
                  column daysLate
              screen Detail
                data Invoice[] via query OverdueInvoices
                summary Invoice
                  field daysLate label "Days late"
              specification ListsOverdueInvoices
                when query OverdueInvoices
                then result
                  invoiceId = "invoice-1"
                  daysLate = 2
              specification ListsUpcomingInvoices
                when query UpcomingInvoices
                then result
                  invoiceId = "invoice-1"
                  daysLate = 2
        """;

    void Establish() => Workspace = Billing(Source);

    [Fact]
    void should_start_from_a_workspace_that_compiles() => ShouldCompile(Workspace);

    [Fact]
    void should_rename_both_date_operands_and_keep_the_keyword_today()
    {
        var propertyHandle = WorkspaceSyntaxIndex.Create(Workspace).Entries.Single(entry => entry.Node is PropertySyntax property && string.Equals(property.Name, "dueDate", StringComparison.Ordinal)).Handle;
        var result = Workspace.ProposeProperty(new()
        {
            ExpectedRevision = Workspace.Revision,
            ExpectedCatalogRevision = Workspace.IdentityCatalog.Revision,
            Target = propertyHandle,
            ExpectedName = "dueDate",
            Action = "rename",
            NewName = "dueOn"
        });
        Assert.True(result.Accepted, string.Join('\n', result.Conflicts.Select(conflict => conflict.Message)));
        ShouldCompile(result.Workspace!);
        var text = result.Workspace!.Documents.Single().Text;
        Assert.Contains("compute daysLate = days from dueOn to today", text, StringComparison.Ordinal);
        Assert.Contains("compute daysLate = days from today to dueOn", text, StringComparison.Ordinal);
    }

    [Fact]
    void should_rename_a_computed_field_with_every_use_and_list_the_same_lines()
    {
        var request = Rename<QueryComputedFieldSyntax>("daysLate", "overdueDays");
        var report = Workspace.FindRenameOccurrences(new() { ExpectedRevision = Workspace.Revision, Target = request.Target });
        var result = Workspace.ProposeRename(request);

        Assert.True(report.Rename.Available, report.Rename.Reason);
        Assert.True(result.Accepted, string.Join('\n', result.Conflicts.Select(conflict => conflict.Message)));

        // The rename is owned by the query that declares the field, as a tone rename is: the other query's daysLate stays.
        Assert.Equal([9, 15, 23, 28], report.Occurrences.Select(occurrence => occurrence.Line).Order());
        ShouldCompile(result.Workspace!);
        var text = result.Workspace!.Documents.Single().Text;
        Assert.Contains("compute daysLate = days from today to dueDate", text, StringComparison.Ordinal);
        Assert.Equal(4, text.Split("overdueDays", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    void should_keep_the_renamed_columns_name_and_label_in_the_executable_ui_contract()
    {
        var result = Workspace.ProposeRename(Rename<QueryComputedFieldSyntax>("daysLate", "overdueDays"));
        Assert.True(result.Accepted, string.Join('\n', result.Conflicts.Select(conflict => conflict.Message)));
        var admitted = ExecutableScreens.Admit(result.Workspace!);
        Assert.NotNull(admitted.Compilation);
        var contract = UiContractBuilder.For(admitted.Compilation.Model);
        var column = contract.Screens.Single(screen => screen.Name == "Overdue").Data.Single().Fields.Single();
        column.ShouldEqual(new UiField("overdueDays", "Days late"));
    }

    static void ShouldCompile(ScreenplayWorkspace workspace) =>
        Assert.Empty(workspace.Compilation.Diagnostics.Where(diagnostic => diagnostic.Severity is DiagnosticSeverity.Warning or DiagnosticSeverity.Error));

    // Two queries feed the summary, so the query it reads cannot be proven.
    [Fact]
    void should_refuse_when_the_query_of_a_use_cannot_be_proven()
    {
        var ambiguous = Source.Replace(
            "    data Invoice[] via query OverdueInvoices\n        summary",
            "    data Invoice[] via query OverdueInvoices\n        data Invoice[] via query UpcomingInvoices\n        summary",
            StringComparison.Ordinal);
        Assert.NotEqual(Source, ambiguous);
        Assert.Contains("multiple data sources", Refusal(ambiguous, "overdueDays"), StringComparison.Ordinal);
    }

    // The reusable screen reads the field by name through the provision, so its own field would keep the old name.
    [Fact]
    void should_refuse_a_computed_field_a_reusable_screen_reads_by_name()
    {
        const string reusable = """
            screen Shared
              data Invoice[]
              table Invoice
                column daysLate
            """;
        var source = $"{reusable}\n{Source}\n      uses screen Shared\n        data Invoice via query OverdueInvoices";
        Assert.Contains("may read it", Refusal(source, "overdueDays"), StringComparison.Ordinal);
    }

    // The alias names the need, so the shape behind it decides which fields the provision supplies.
    [Fact]
    void should_refuse_a_computed_field_the_shape_of_an_aliased_need_holds()
    {
        const string reusable = """
            shape Reminder
              daysLate Int32
              dueDate Date
            screen Shared
              data Reminder[] as overdue
              table overdue
                column dueDate
            """;
        var source = $"{reusable}\n{Source}\n      uses screen Shared\n        data overdue via query OverdueInvoices";
        Assert.Contains("may read it", Refusal(source, "overdueDays"), StringComparison.Ordinal);
    }

    // These uses hold the field as text rather than as a rewritable reference.
    [Theory]
    [InlineData("          on row-click navigate to Detail by daysLate")]
    [InlineData("        action \"Remind\"\n          when item.daysLate > 7 execute SendReminder\n            with daysLate from item.dueDate\n          otherwise hidden")]
    [InlineData("        action \"Remind\"\n          when item.status == \"open\" execute SendReminder\n            with daysLate from item.daysLate\n          otherwise hidden")]
    [InlineData("        ```html\n        <b>{{ row.DaysLate }}</b>\n        ```")]
    void should_refuse_a_computed_field_a_screen_reads_as_text(string use)
    {
        Assert.Contains("may read it", Refusal(WithReminder(use), "overdueDays"), StringComparison.Ordinal);
    }

    // A feature's outlet is outside every screen.
    [Fact]
    void should_refuse_a_computed_field_a_stat_reads()
    {
        const string source = """
            layout Shell
              category "Shell"
              outlet stats of stats
            module Billing
              feature Invoices
                outlet stats extends
                  stat late title "Days late" value from GetInvoice.daysLate
                slice StateView Invoices
                  readmodel Invoice
                    invoiceId String key
                    dueDate Date
                  query GetInvoice => Invoice optional
                    by invoiceId String
                    compute daysLate = days from dueDate to today
            """;
        Assert.Contains("may read it", Refusal(source, "overdueDays"), StringComparison.Ordinal);
    }

    // The argument is an input of the command that happens to share the name.
    [Fact]
    void should_keep_a_command_argument_with_the_same_name()
    {
        var workspace = Billing(WithReminder("        action \"Remind\"\n          when item.status == \"open\" execute SendReminder\n            with daysLate from item.dueDate\n          otherwise hidden"));
        var result = workspace.ProposeRename(RenameDaysLate(workspace, "overdueDays"));
        Assert.True(result.Accepted, string.Join('\n', result.Conflicts.Select(conflict => conflict.Message)));
        Assert.Contains("with daysLate from item.dueDate", result.Workspace!.Documents.Single().Text, StringComparison.Ordinal);
    }

    // A mapping names the query field explicitly, so the reusable screen keeps its own name for it.
    [Fact]
    void should_rename_the_field_a_provision_maps_from()
    {
        const string reusable = """
            screen Shared
              data Invoice[]
              table Invoice
                column late
            """;
        var workspace = Billing($"{reusable}\n{Source}\n      uses screen Shared\n        data Invoice via query OverdueInvoices\n          late from daysLate");
        var result = workspace.ProposeRename(RenameDaysLate(workspace, "overdueDays"));
        Assert.True(result.Accepted, string.Join('\n', result.Conflicts.Select(conflict => conflict.Message)));
        Assert.Contains("late from overdueDays", result.Workspace!.Documents.Single().Text, StringComparison.Ordinal);
    }

    [Fact]
    void should_refuse_a_computed_field_named_like_a_read_model_field() =>
        Assert.Contains("is already a read model field", Refusal(Source, "dueDate"), StringComparison.Ordinal);

    // The overdue screen with one more use, and the command a reminder action executes.
    static string WithReminder(string use)
    {
        const string column = "          column daysLate label \"Days late\"\n      screen Upcoming";
        Assert.Contains(column, Source, StringComparison.Ordinal);
        var screens = Source
            .Replace("        dueDate Date\n", "        dueDate Date\n        status String\n", StringComparison.Ordinal)
            .Replace(column, $"          column daysLate label \"Days late\"\n{use}\n      screen Upcoming", StringComparison.Ordinal);
        return $"{screens}\n    slice StateChange Reminding\n      command SendReminder\n        daysLate Date";
    }

    static string Refusal(string source, string newName)
    {
        var workspace = Billing(source);
        var result = workspace.ProposeRename(RenameDaysLate(workspace, newName));
        Assert.False(result.Accepted);
        return result.Conflicts.Single().Message;
    }

    static WorkspaceRenameRequest RenameDaysLate(ScreenplayWorkspace workspace, string newName) => new()
    {
        ExpectedRevision = workspace.Revision,
        ExpectedCatalogRevision = workspace.IdentityCatalog.Revision,
        Target = WorkspaceSyntaxIndex.Create(workspace).Entries.First(entry => entry.Node is QueryComputedFieldSyntax).Handle,
        ExpectedName = "daysLate",
        NewName = newName
    };

    static ScreenplayWorkspace Billing(string source) =>
        ScreenplayWorkspace.Create("Billing", [Document("billing", "billing.play", source)], SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Billing")));
}
