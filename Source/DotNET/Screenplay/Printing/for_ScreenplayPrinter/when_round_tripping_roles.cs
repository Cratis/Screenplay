// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_roles : Specification
{
    const string Source =
        """
        policy Maintainers
          require role "Maintainer"

        role Maintainer
          description "Runs the organization's workspace"
          carries Member
          carries cratis-identity:access-administrator
          operator only

        role Member
        """;

    string _printed;
    CompilationResult<ApplicationSyntax> _reparsed;

    void Because()
    {
        var compiler = new ScreenplayCompiler();
        var transported = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(compiler.Parse(Source).Value!));
        _printed = new ScreenplayPrinter().Print(transported);
        _reparsed = compiler.Compile(_printed);
    }

    [Fact] void should_print_the_role_in_canonical_form() => _printed.ShouldContain("role Maintainer\n  description \"Runs the organization's workspace\"\n  carries Member\n  carries cratis-identity:access-administrator\n  operator only\n");
    [Fact] void should_print_a_role_without_a_body() => _printed.ShouldContain("role Member\n");
    [Fact] void should_print_roles_before_the_policies_that_require_them() => _printed.IndexOf("role Member", StringComparison.Ordinal).ShouldBeLessThan(_printed.IndexOf("policy Maintainers", StringComparison.Ordinal));
    [Fact] void should_compile_what_it_prints() => _reparsed.Diagnostics.ShouldBeEmpty();
    [Fact] void should_keep_every_role() => _reparsed.Value!.Roles.Select(_ => _.Name).ShouldEqual(["Maintainer", "Member"]);
}
