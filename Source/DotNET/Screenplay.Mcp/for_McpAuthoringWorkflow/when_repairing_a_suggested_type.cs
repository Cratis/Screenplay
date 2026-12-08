// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow.given;

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow;

public class when_repairing_a_suggested_type : an_authoring_connection
{
    const string Source = """
        module Library
          feature Lending
            slice StateChange Lending
              command LendBook
                loanId Uuid identifier
                produces BookLent
                  for loanId
              event BookLent
            slice StateView Loans
              readmodel LoanView
                loanId Uuid
                returned Boolean
              projection LoanViews => LoanView
                from BookLent
                  loanId = $eventSourceId
                  returned = false
              query ListLoans => LoanView[]
        """;

    [Fact]
    void should_name_a_valid_clock_form_in_the_executable_diagnostics_view()
    {
        var source = Source.Replace("returned Boolean", "returned Bool", StringComparison.Ordinal)
            .Replace("          for loanId", "          for loanId\n          dueDate = dueDate + 14", StringComparison.Ordinal)
            .Replace("        loanId Uuid identifier", "        loanId Uuid identifier\n        dueDate Date", StringComparison.Ordinal)
            .Replace("      event BookLent", "      event BookLent\n        dueDate Date", StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(RootPath, "application.play"), source);
        Initialize();
        var revision = Open().GetProperty("revision").GetString()!;
        var diagnostic = Page("executable-diagnostics", revision).EnumerateArray().Single(item => item.GetProperty("code").GetString() == "PLAY0268");
        diagnostic.GetProperty("message").GetString()!.ShouldContain("dueDate = today + 14 days");
        diagnostic.GetProperty("guidance").GetProperty("hint").GetString()!.ShouldContain("command property");
    }

    [Fact]
    void should_explain_and_propose_the_type_replacement_without_writing_the_source()
    {
        const string source = Source + "\n    slice StateView Flags\n      readmodel Boolean\n        flagId Uuid\n      query ListFlags => Boolean[]\n";
        var file = Path.Combine(RootPath, "application.play");
        File.WriteAllText(file, source);
        Initialize();
        var opened = Open();
        var revision = opened.GetProperty("revision").GetString()!;
        var diagnostic = Page("diagnostics", revision).EnumerateArray().Single(item => item.GetProperty("code").GetString() == "PLAY0273");
        diagnostic.GetProperty("message").GetString()!.ShouldContain("; did you mean 'Bool'?");
        diagnostic.GetProperty("guidance").GetProperty("example").GetString().ShouldEqual("returned Bool");
        var repair = Page("repairs", revision).EnumerateArray().Single(item => item.GetProperty("diagnosticCode").GetString() == "PLAY0273");
        var proposal = Result("propose-repair", new
        {
            expectedRevision = revision,
            expectedCatalogRevision = opened.GetProperty("catalogRevision").GetString(),
            diagnosticCode = "PLAY0273",
            subject = repair.GetProperty("subject"),
            formatting = "CanonicalizeTouchedDocuments"
        });

        var candidate = Candidate(proposal).Compilation;
        candidate.Diagnostics.Where(diagnostic => diagnostic.Severity == Diagnostics.DiagnosticSeverity.Error).Select(diagnostic => diagnostic.Message).ShouldBeEmpty();
        candidate.Success.ShouldBeTrue();
        File.ReadAllText(file).ShouldEqual(source);
    }
}
