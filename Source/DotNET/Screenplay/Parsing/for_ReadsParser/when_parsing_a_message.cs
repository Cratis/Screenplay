// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Printing;

namespace Cratis.Screenplay.Parsing.for_ReadsParser;

public class when_parsing_a_message : Specification
{
    readonly ScreenplayCompiler _compiler = new();
    const string Prefix = "command reads protected\nmodule M\n  feature F\n    slice StateChange S\n      command C\n        id String identifier\n";

    [Theory]
    [InlineData("reads View message \"No such view\"", "No such view")]
    [InlineData("reads View as row by id message \"Say \\\"no\\\"\"", "Say \"no\"")]
    [InlineData("reads View message $strings.views.missing", "$strings.views.missing")]
    void should_keep_the_authored_message_through_print_and_reparse(string line, string expected)
    {
        var result = _compiler.Parse(Prefix + "        " + line);
        result.Diagnostics.ShouldBeEmpty();
        result.Value!.Modules.Single().Features.Single().Slices.Single().Commands.Single().Reads!.Single().Message.ShouldEqual(expected);
        var printed = new ScreenplayPrinter().Print(result.Value!);
        printed.ShouldContain(line);
        _compiler.Parse(printed).Value!.Modules.Single().Features.Single().Slices.Single().Commands.Single().Reads!.Single().Message.ShouldEqual(expected);
    }

    [Fact]
    void should_leave_a_read_without_a_message_unchanged()
    {
        var result = _compiler.Parse(Prefix + "        reads View as row");
        result.Diagnostics.ShouldBeEmpty();
        result.Value!.Modules.Single().Features.Single().Slices.Single().Commands.Single().Reads!.Single().Message.ShouldBeNull();
        new ScreenplayPrinter().Print(result.Value!).ShouldContain("reads View as row\n");
    }

    [Theory]
    [InlineData("reads View message")]
    [InlineData("reads View message \"\"")]
    [InlineData("reads View message missing")]
    [InlineData("reads View message \"unterminated")]
    [InlineData("reads View message $strings.")]
    void should_refuse_a_message_that_is_not_text_or_a_strings_key(string line) =>
        _compiler.Parse(Prefix + "        " + line).Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.InvalidReadsMessage);

    [Fact]
    void should_refuse_a_message_on_a_reaction_read() =>
        _compiler.Parse("module M\n  feature F\n    slice Automation S\n      reaction R\n        when E\n          reads View message \"Gone\"").Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.ReadsMessageWithoutRefusal);
}
