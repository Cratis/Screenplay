// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_aligning_columns
{
    [Theory]
    [InlineData("\n")]
    [InlineData("  // Next group\n")]
    void should_align_each_group_independently(string separator)
    {
        var source = "type Record\n  a String\n  longer String\n" + separator + "  b String\n  longestName String\n";
        var compiler = new ScreenplayCompiler();
        var printer = new ScreenplayPrinter();
        var parsed = compiler.Parse(source);

        var printed = printer.Print(parsed.Value!);
        var reparsed = compiler.Parse(printed);

        printed.ShouldEqual("type Record\n  a      String\n  longer String\n" + separator + "  b           String\n  longestName String\n");
        reparsed.Success.ShouldBeTrue();
        SyntaxJson.StructurallyEqual(parsed.Value!, reparsed.Value!).ShouldBeTrue();
        printer.Print(reparsed.Value!).ShouldEqual(printed);
    }

    [Fact]
    void should_align_only_the_name_in_a_specification_field()
    {
        const string source = """
            specification Echoes
              when Echo
                a = "name   =  value"
                longest = "other  = value"
            """;
        var compiler = new ScreenplayCompiler();
        var parsed = compiler.CompileSpecification(source);

        var printed = new ScreenplayPrinter().Print(parsed.Value!);

        printed.ShouldContain("    a       = \"name   =  value\"\n    longest = \"other  = value\"");
    }

    [Fact]
    void should_not_align_lines_in_a_fence()
    {
        const string source = """
            policy Example
              ```csharp
              a = "value";
              longer  = "another value";
              return true;
              ```
            """;
        var compiler = new ScreenplayCompiler();
        var parsed = compiler.Parse(source);

        var printed = new ScreenplayPrinter().Print(parsed.Value!);

        printed.ShouldContain("  a = \"value\";\n  longer  = \"another value\";");
    }
}
