// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_command_approval
{
    [Theory]
    [InlineData("Reviewers")]
    [InlineData("Clerk")]
    void should_keep_both_command_gates_after_round_tripping(string approver)
    {
        var source = $$"""
            concept by : String
            policy SignedIn
              require authenticated
            policy Reviewers
              require role "reviewer"
            persona Clerk
              policy Reviewers
            module Ledger
              feature Settlements
                slice StateChange Releases
                  command Release
                    @approve by identifier
                    approve by {{approver}}
                    authorize SignedIn
                    produces event Released
            """;
        var compiler = new ScreenplayCompiler();
        var parsed = compiler.Compile(source);
        parsed.Success.ShouldBeTrue();
        var syntax = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(parsed.Value!));
        var printed = new ScreenplayPrinter().Print(syntax);
        var reparsed = compiler.Compile(printed);
        reparsed.Success.ShouldBeTrue();
        var command = reparsed.Value!.Modules.Single().Features.Single().Slices.Single().Commands.Single();
        var property = command.Properties.Single();
        property.Name.ShouldEqual("approve");
        property.Type.Name.ShouldEqual("by");
        property.IsIdentifier.ShouldBeTrue();
        command.Approve!.By.ShouldEqual(approver);
        command.Authorize!.Location.Line.ShouldBeLessThan(command.Approve.Location.Line);
    }

    [Fact]
    void should_keep_an_optional_property_with_a_declared_by_type()
    {
        const string source = """
            module M
              feature F
                slice StateChange S
                  command Release
                    approve by optional
            concept by : String
            """;
        var compiler = new ScreenplayCompiler();
        var parsed = compiler.Parse(source);
        parsed.Success.ShouldBeTrue();
        var command = parsed.Value!.Modules.Single().Features.Single().Slices.Single().Commands.Single();
        command.Approve.ShouldBeNull();
        var property = command.Properties.Single();
        property.Name.ShouldEqual("approve");
        property.Type.Name.ShouldEqual("by");
        property.Type.IsOptional.ShouldBeTrue();

        var printed = new ScreenplayPrinter().Print(parsed.Value!);
        var reparsed = compiler.Parse(printed);
        reparsed.Success.ShouldBeTrue();
        var roundTripped = reparsed.Value!.Modules.Single().Features.Single().Slices.Single().Commands.Single();
        roundTripped.Approve.ShouldBeNull();
        roundTripped.Properties.Single().Type.IsOptional.ShouldBeTrue();
    }

    [Theory]
    [InlineData("", "optional")]
    [InlineData("concept by : String\n", "Approver")]
    void should_keep_approval_when_the_line_cannot_declare_a_property(string types, string approver)
    {
        var source = types + $$"""
            policy {{approver}}
              require role "reviewer"
            module M
              feature F
                slice StateChange S
                  command Release
                    approve by {{approver}}
            """;
        var result = new ScreenplayCompiler().Compile(source);
        result.Success.ShouldBeTrue();
        var command = result.Value!.Modules.Single().Features.Single().Slices.Single().Commands.Single();
        command.Approve!.By.ShouldEqual(approver);
        command.Properties.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("\u0085")]
    void should_keep_the_legacy_approve_property_and_its_wire_bytes(string separator)
    {
        var source = $$"""
            module M
              feature F
                slice StateChange S
                  command Release
                    approve{{separator}}String
            """;
        const string expected = """
            {"kind":"CommandSyntax","authorize":null,"concurrency":null,"description":null,"handler":null,"name":"Release","produces":[],"properties":[{"kind":"PropertySyntax","isGenerated":false,"isIdentifier":false,"name":"approve","type":{"kind":"TypeRefSyntax","isCollection":false,"isOptional":false,"name":"String"}}],"reads":[],"response":null,"stream":null,"streamCandidates":[],"validations":[]}
            """;
        var compiler = new ScreenplayCompiler();
        var parsed = compiler.Parse(source);
        parsed.Success.ShouldBeTrue();
        var syntax = parsed.Value!;
        var command = syntax.Modules.Single().Features.Single().Slices.Single().Commands.Single();
        SyntaxJson.Serialize(command).GetRawText().ShouldEqual(expected);
        new ScreenplayPrinter().Print(syntax).ShouldNotContain("@approve");
    }
}
