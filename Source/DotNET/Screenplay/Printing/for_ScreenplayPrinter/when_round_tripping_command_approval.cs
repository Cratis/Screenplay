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
                    @approve String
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
        command.Properties.Single().Name.ShouldEqual("approve");
        command.Approve!.By.ShouldEqual(approver);
        command.Authorize!.Location.Line.ShouldBeLessThan(command.Approve.Location.Line);
    }
}
