// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics.for_DiagnosticGuidance.given;
using Cratis.Screenplay.for_Documentation.given;
using Cratis.Screenplay.Parsing.for_InteractionParser;

namespace Cratis.Screenplay.Diagnostics.for_DiagnosticCodes;

public class when_compiling_the_guidance_examples : Specification
{
    public static TheoryData<string, string, string, int> Examples => new()
    {
        { "PLAY0101", "          name = \"Ada Lovelace\"\n          quantity = 3", "          with generated loanId = \"value\"", 10 },
        { "PLAY0104", "        data LoanView[] via query ListLoans", "        data LoanView[] via query ListLoans filter memberId", 8 },
        { "PLAY0141", "        produces BookLent", "        validate\n          message \"Name is required\"\n        produces BookLent", 10 },
        { "PLAY0158", "        produces BookLent", "        validate\n          require quantity > 0 message \"Quantity must be positive\"\n        produces BookLent", 10 },
        { "PLAY0273", "        returned Bool", "        returned Boolean", 8 },
        { "PLAY0351", "        then readmodel LoanView\n          loanId = \"9c858901-8a57-4791-81fe-4c455b099bc9\"", "        then readmodel LoanView\n          quantity = 3", 8 },
        { "PLAY0483", "        loanId LoanId identifier", "        dueDate Date generated", 8 },
        { "PLAY0523", "      specification ABookIsLent", "      example AdaLoan : LendBook\n        removed = 3\n      specification ABookIsLent", 6 },
        { "PLAY1245", "          open dialog screen InvoiceDetails\n            with invoiceId from item.invoiceId", "          open dialog screen InvoiceDetails", 10 }
    };

    [Theory]
    [MemberData(nameof(Examples))]
    void should_compile_the_example_and_report_guidance_for_the_broken_form(string code, string fragment, string broken, int indent)
    {
        var original = code == "PLAY1245" ? when_opening_a_screen_as_a_dialog.Document : lending.Source;
        var result = lending.Compile(original.Replace(fragment, broken, StringComparison.Ordinal)).Compilation;
        var diagnostic = result.Diagnostics.First(value => value.Code == code);
        var example = diagnostic.Guidance!.Example!;
        var insertion = string.Join('\n', example.Split('\n').Select(line => new string(' ', indent) + line));
        var valid = code switch
        {
            "PLAY0141" or "PLAY0158" => $"        validate\n{insertion}\n{fragment}",
            "PLAY0523" => $"{insertion}\n{fragment}",
            _ => insertion
        };
        var source = original.Replace(fragment, valid, StringComparison.Ordinal);
        if (code == "PLAY0483") source = source.Replace($"          loanId = \"{lending.Id}\"\n", string.Empty, StringComparison.Ordinal);
        AssertCompiles(source);
        if (code == "PLAY0483")
        {
            diagnostic.Guidance!.Hint!.ShouldContain("Uuid concept");
            diagnostic.Guidance.Hint.ShouldContain("command properties");
        }
    }

    [Fact]
    void should_document_each_published_example()
    {
        var page = File.ReadAllText(Path.Combine(DocumentationExamples.Root(), "screenplay", "diagnostics.md")).ReplaceLineEndings("\n");
        var section = page.Split("## Valid forms\n", StringSplitOptions.None)[1].Split("\n## ", StringSplitOptions.None)[0];
        var documented = System.Text.RegularExpressions.Regex.Matches(section, @"### (PLAY\d+)\n\n(?:[^\n`][^\n]*\n\n)?```play\n([\s\S]+?)\n```")
            .Select(match => (Code: match.Groups[1].Value, Example: (string?)match.Groups[2].Value)).ToArray();
        var published = CompilerContractCatalog.Diagnostics.Where(fact => fact.Example is not null).Select(fact => (fact.Code, fact.Example)).ToArray();
        documented.Where(form => form.Code != "PLAY0158" && form.Code != "PLAY0273").ShouldEqual(published);
        Examples.Select(test => test.Data.Item1).SequenceEqual(documented.Select(form => form.Code)).ShouldBeTrue();
    }

    [Fact]
    void should_compile_the_scalar_screen_data_form() => AssertCompiles(lending.Source.Replace(
        "data LoanView[] via query ListLoans", DiagnosticGuidance.For(DiagnosticCodes.InvalidDataDirective)!.Example!.Split('\n')[1], StringComparison.Ordinal));

    static void AssertCompiles(string source)
    {
        var result = lending.Compile(source).Compilation;
        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}").ShouldBeEmpty();
        result.Success.ShouldBeTrue();
    }
}
