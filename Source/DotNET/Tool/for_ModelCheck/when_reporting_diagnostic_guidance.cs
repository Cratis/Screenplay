// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Tool.for_ModelCheck.given;

namespace Cratis.Screenplay.Tool.for_ModelCheck;

[PerFactSpecificationLifecycle]
public class when_reporting_diagnostic_guidance : a_model
{
    const string Example = "require quantity > 0\n  message \"Quantity must be positive\"";

    void Establish() => File.WriteAllText(Path.Combine(Root, "application.play"), """
        module Library
          feature Lending
            slice StateChange Loans
              command LendBook
                quantity Int
                validate
                  require quantity > 0 message "Quantity must be positive"
                  require quantity < 5 message "Limit reached"
        """);

    [Fact]
    void should_offer_the_authored_type_name_in_text_and_json()
    {
        File.WriteAllText(Path.Combine(Root, "application.play"), """
            module Library
              feature Lending
                slice StateView Viewing
                  readmodel LoanView
                    returned Boolean
                slice StateView Flags
                  readmodel Boolean
                    flag Bool
            """);
        using var text = new StringWriter();
        using var json = new StringWriter();
        ModelCheck.Run([Root], text, Error).ShouldEqual(1);
        ModelCheck.Run([Root, "--format", "json"], json, Error).ShouldEqual(1);

        text.ToString().ShouldContain("; did you mean 'Bool'?");
        using var document = JsonDocument.Parse(json.ToString());
        var diagnostic = document.RootElement.GetProperty("diagnostics").EnumerateArray().Single(diagnostic => diagnostic.GetProperty("code").GetString() == "PLAY0273");
        diagnostic.GetProperty("guidance").GetProperty("example").GetString().ShouldEqual("returned Bool");
    }

    [Fact]
    void should_print_the_example_only_after_the_first_occurrence()
    {
        using var output = new StringWriter();
        ModelCheck.Run([Root], output, Error).ShouldEqual(1);
        var text = output.ToString();
        text.Split("error PLAY0158", StringSplitOptions.None).Length.ShouldEqual(3);
        text.Split("= example: require quantity > 0", StringSplitOptions.None).Length.ShouldEqual(2);
        text.ShouldContain("  message \"Quantity must be positive\"");
    }

    [Fact]
    void should_return_the_example_with_each_json_diagnostic()
    {
        using var output = new StringWriter();
        ModelCheck.Run([Root, "--format", "json"], output, Error).ShouldEqual(1);
        using var document = JsonDocument.Parse(output.ToString());
        var diagnostics = document.RootElement.GetProperty("diagnostics").EnumerateArray()
            .Where(diagnostic => diagnostic.GetProperty("code").GetString() == "PLAY0158").ToArray();
        diagnostics.Length.ShouldEqual(2);
        diagnostics.Select(diagnostic => diagnostic.GetProperty("guidance").GetProperty("example").GetString()).ShouldContainOnly(Example, Example);
    }
}
