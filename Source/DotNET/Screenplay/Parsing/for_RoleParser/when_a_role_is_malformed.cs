// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RoleParser;

public class when_a_role_is_malformed : Specification
{
    const string Source =
        """
        role

        role Maintainer
          grants Everything
          carries
          operator only
          operator only
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact] void should_report_each_malformed_line() => _result.Diagnostics.Where(_ => _.Code == DiagnosticCodes.InvalidRoleDeclaration).Select(_ => _.Location.Line).ShouldEqual([1, 4, 5, 7]);
}
