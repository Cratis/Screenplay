// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.for_Documentation.given;
using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.for_Samples;

public class when_binding_library_today : Semantics.for_SemanticModelBinder.given.a_semantic_binder
{
    CompilationResult<SemanticCompilation> _result;
    CompilationResult<SemanticCompilation> _overdueLoans;

    void Because()
    {
        var root = Directory.GetParent(DocumentationExamples.Root())!.FullName;
        var source = File.ReadAllText(Path.Combine(root, "Samples/Library/library.play"));
        _result = Bind(source);
        _overdueLoans = Bind(OverdueLoans(source));
    }

    [Fact] void should_admit_today_with_date_ordering() => _result.Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax && diagnostic.Message.Contains("'dueDate'", StringComparison.Ordinal)).ShouldBeFalse();

    [Fact]
    void should_bind_the_overdue_loan_count_without_the_identity_scoped_query()
    {
        Assert.True(_overdueLoans.Success, string.Join('\n', _overdueLoans.Diagnostics.Select(diagnostic => diagnostic.Message)));
        var model = _overdueLoans.Value!.Model;
        model.SemanticVersion.ShouldEqual(SemanticVersion.V91);
        var slice = model.Application.Modules.Single().Features.Single().Slices.Single();
        var loan = slice.ReadModels.Single();
        var field = slice.Queries.Single(query => query.Name == "OverdueLoans").ComputedFields.Single();
        field.ShouldEqual(new SemanticQueryComputedField("daysLate", new(loan.Properties.Single(property => property.Name == "dueDate").Id), new(null)));
    }

    // Keep the types, policy and key query from the sample, but not its unsupported scoped query or unrelated behavior.
    static string OverdueLoans(string source)
    {
        var lines = source.Split('\n');
        var loan = lines.SkipWhile(line => line.Trim() != "readmodel Loan").TakeWhile(line => line.Trim() != "query MyLoans => observable Loan[]");
        var overdue = lines.SkipWhile(line => line.Trim() != "query OverdueLoans => observable Loan[]").TakeWhile(line => line.Trim() != "projection Loans => Loan");
        return string.Join('\n', lines.Where(line => line.StartsWith("time zone ", StringComparison.Ordinal) ||
                line.StartsWith("concept BookId ", StringComparison.Ordinal) || line.StartsWith("concept MemberId ", StringComparison.Ordinal))
            .Concat(lines.SkipWhile(line => line != "concept LoanStatus : Enum").Take(3))
            .Concat(lines.SkipWhile(line => line != "policy IsLibrarian").Take(5))
            .Concat(["module Lending", "  feature Loans", "    slice StateView MyLoans"])
            .Concat(loan).Concat(overdue));
    }
}
