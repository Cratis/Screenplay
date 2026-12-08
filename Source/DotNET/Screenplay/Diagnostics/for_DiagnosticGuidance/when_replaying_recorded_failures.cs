// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics.for_DiagnosticGuidance.given;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Diagnostics.for_DiagnosticGuidance;

public class when_replaying_recorded_failures : Specification
{
    [Theory]
    [InlineData("returned Bool", "returned Boolean", "PLAY0273", "Bool")]
    [InlineData("paid Bool", "paid Boolean", "PLAY0165", "Bool")]
    [InlineData("concept LoanId : Uuid", "concept Flag : Boolean\nconcept LoanId : Uuid", "PLAY0008", "Bool")]
    void should_repair_the_unknown_type(string fragment, string broken, string code, string replacement)
    {
        // Edit only the first occurrence: the other shapes still use the original type.
        var offset = lending.Source.IndexOf(fragment, StringComparison.Ordinal);
        var workspace = lending.Compile(lending.Source[..offset] + broken + lending.Source[(offset + fragment.Length)..]);
        var diagnostic = WorkspaceSyntaxIndex.Create(workspace).RepairableDiagnostics.First(value => value.Code == code);
        diagnostic.Message.ShouldContain($"; did you mean '{replacement}'?");
        if (code == "PLAY0165")
        {
            workspace.Compilation.Diagnostics.ShouldContain(value =>
                value.Code == "PLAY0273" && value.Message.Contains($"; did you mean '{replacement}'?", StringComparison.Ordinal));
        }

        var repair = WorkspaceDiagnosticRepairs.Find(workspace, workspace.Revision, diagnostic).Single();
        var result = WorkspaceDiagnosticRepairs.ProposeRepair(workspace, repair, new()
        {
            ExpectedRevision = workspace.Revision,
            ExpectedCatalogRevision = workspace.IdentityCatalog.Revision,
            Formatting = repair.RequiredFormatting,
            Validation = WorkspaceAuthoringValidation.Executable
        });

        result.Conflicts.Select(conflict => conflict.Message).Concat(result.ExecutableDiagnostics.Where(value => value.Severity == DiagnosticSeverity.Error).Select(value => value.Message)).ShouldBeEmpty();
        result.Accepted.ShouldBeTrue();
        result.Workspace!.Compilation.Success.ShouldBeTrue();
    }

    [Fact]
    void should_not_suggest_or_repair_a_type_name_between_two_declared_names()
    {
        var source = lending.Source.Replace("paid Bool", "paid LoaId", StringComparison.Ordinal);
        var workspace = lending.Compile("concept LoadId : Uuid\n" + source);
        var diagnostic = workspace.Compilation.Diagnostics.Single(value => value.Code == DiagnosticCodes.UnknownType);

        diagnostic.Message.ShouldNotContain("did you mean");
        WorkspaceDiagnosticRepairs.Find(workspace, workspace.Revision, diagnostic).ShouldBeEmpty();
    }

    [Fact]
    void should_not_offer_a_primitive_example_for_an_incompatible_mapping()
    {
        var result = lending.Compile(lending.Source.Replace("quantity = quantity\n      query", "quantity = name\n      query", StringComparison.Ordinal)).Compilation;
        result.Diagnostics.Single(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidSemanticBinding).Guidance.ShouldBeNull();
    }

    [Fact]
    void should_admit_the_occurrence_mapping_alternative_for_a_date_time_target()
    {
        const string source = """
            module Library
              feature Lending
                slice StateChange Lending
                  command LendBook
                    loanId Uuid identifier
                    produces BookLent
                      for loanId
                      occurredAt = $context.occurred
                  event BookLent
                    occurredAt DateTime
            """;
        lending.Compile(source).Compilation.Success.ShouldBeTrue();
    }

    [Theory]
    [InlineData("dueDate = dueDate", "dueDate = $context.occurred + 14 days", "PLAY0268", "Date arithmetic on $context.occurred")]
    [InlineData("dueDate = dueDate", "dueDate = book.dueDate", "PLAY0268", "command reads protected")]
    [InlineData("dueDate = dueDate", "dueDate = dueDate + 14", "PLAY0268", "command property")]
    [InlineData("quantity = quantity\n      query", "quantity = name\n      query", "PLAY0273", "'String' cannot fill a target of type 'Int'")]
    [InlineData("when append BookLent\n          for \"9c858901-8a57-4791-81fe-4c455b099bc9\"", "when append BookLent\n          for 42", "PLAY0273", "must be a single 'LoanId' value")]
    void should_report_the_alternative_or_incompatible_types(string fragment, string broken, string code, string message)
    {
        var result = lending.Compile(lending.Source.Replace(fragment, broken, StringComparison.Ordinal)).Compilation;
        result.Diagnostics.ShouldContain(value => value.Code == code && value.Message.Contains(message, StringComparison.Ordinal));
    }

    [Fact]
    void should_explain_that_the_specification_command_must_belong_to_its_slice()
    {
        var command = lending.Source.Split("      command LendBook\n", StringSplitOptions.None)[1]
            .Split("      event BookLent\n", StringSplitOptions.None)[0];
        var source = lending.Source.Replace("when LendBook", "when RenewLoan", StringComparison.Ordinal) +
            "\n    slice StateChange Renewing\n      command RenewLoan\n" + command;

        lending.Compile(source).Compilation.Diagnostics.ShouldContain(diagnostic =>
            diagnostic.Code == "PLAY0273" && diagnostic.Message.Contains("declare the command in this slice", StringComparison.Ordinal));
    }

    [Fact]
    void should_admit_the_clock_mapping_alternative() =>
        lending.Compile(lending.Source.Replace("dueDate = dueDate", "dueDate = today + 14 days", StringComparison.Ordinal)).Compilation.Success.ShouldBeTrue();
}
