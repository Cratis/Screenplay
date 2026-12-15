// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_the_caller_user_name : Specification
{
    const string Fixture = """
        module M
          feature F
            slice StateView S
              specification Reading
                given caller
                  authenticated
                  id "caller-subject"
                  userName "alice"
        """;

    [Fact]
    void should_reparse_the_user_name_after_printing_the_syntax_document()
    {
        var compiler = new ScreenplayCompiler();
        var parsed = compiler.Parse(Fixture);
        parsed.Diagnostics.ShouldBeEmpty();
        var document = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(parsed.Value!));
        var rendered = new ScreenplayPrinter().Print(document);

        compiler.Parse(rendered).Value!.Modules.Single().Features.Single().Slices.Single().Specifications.Single().GivenCaller!
            .UserName.ShouldEqual("alice");
    }

    [Fact]
    void should_refuse_a_duplicate_user_name()
    {
        var result = new ScreenplayCompiler().Parse($"{Fixture}\n          userName \"bob\"\n");

        result.Diagnostics.Count(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidSpecificationCaller).ShouldEqual(1);
    }
}
