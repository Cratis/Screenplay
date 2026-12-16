// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_a_specification_audit_identity : Specification
{
    [Fact]
    void should_print_the_identity_after_the_caller_and_reparse_its_literals()
    {
        const string source = """
            module M
              feature F
                slice StateChange S
                  specification Checking
                    given identity
                      userName ""
                      name "Ada \"Audit\" Clerk"
                      subject "clerk-1"
                    given caller as Clerk
            """;
        var compiler = new ScreenplayCompiler();
        var syntax = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(compiler.Parse(source).Value!));
        var printed = new ScreenplayPrinter().Print(syntax);
        var reparsed = compiler.Parse(printed);
        reparsed.Diagnostics.ShouldBeEmpty();
        var specification = reparsed.Value!.Modules.Single().Features.Single().Slices.Single().Specifications.Single();
        specification.GivenCallerPersona!.Location.Line.ShouldBeLessThan(specification.GivenIdentity!.Location.Line);
        specification.GivenIdentity.Subject.ShouldEqual("clerk-1");
        specification.GivenIdentity.Name.ShouldEqual("Ada \"Audit\" Clerk");
        specification.GivenIdentity.UserName.ShouldEqual(string.Empty);
    }
}
