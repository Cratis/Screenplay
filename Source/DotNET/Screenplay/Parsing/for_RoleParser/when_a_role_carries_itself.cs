// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RoleParser;

public class when_a_role_carries_itself : Specification
{
    const string Source =
        """
        role Owner
          carries Owner

        role Maintainer
          carries Member

        role Member
          carries Maintainer

        role Reader
          carries Member
        """;

    CompilationResult<ApplicationSyntax> _result;

    IEnumerable<Diagnostic> Cycles => _result.Diagnostics.Where(_ => _.Code == DiagnosticCodes.RoleCarriesItself);

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact] void should_report_every_role_in_a_cycle_and_no_other() => Cycles.Select(_ => _.Location.Line).ShouldEqual([1, 4, 7]);
    [Fact] void should_name_the_cycle() => Cycles.ElementAt(1).Message.ShouldContain("Maintainer -> Member -> Maintainer");
}
