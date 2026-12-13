// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RoleParser;

public class when_a_policy_requires_an_undeclared_role : Specification
{
    const string Source =
        """
        role Maintainer
          carries Steward
          carries cratis-identity:access-administrator

        policy Maintainers
          require role "Maintainer" or not role "Auditor"

        policy Administrators
          require role "cratis-identity:access-administrator"
        """;

    CompilationResult<ApplicationSyntax> _result;

    IEnumerable<Diagnostic> Undeclared => _result.Diagnostics.Where(_ => _.Code == DiagnosticCodes.UndeclaredRole);

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact] void should_warn_for_the_undeclared_carried_role_and_required_role() => Undeclared.Select(_ => _.Location.Line).ShouldEqual([2, 6]);
    [Fact] void should_warn_rather_than_fail() => Undeclared.All(_ => _.Severity == DiagnosticSeverity.Warning).ShouldBeTrue();
    [Fact] void should_name_the_undeclared_role() => Undeclared.Last().Message.ShouldContain("'Auditor'");
}
