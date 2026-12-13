// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RoleParser;

public class when_a_role_is_declared_twice : Specification
{
    const string Source =
        """
        role Maintainer

        role maintainer

        role Maintainer
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact] void should_report_only_the_exact_duplicate() => _result.Diagnostics.Single(_ => _.Code == DiagnosticCodes.DuplicateRole).Location.Line.ShouldEqual(5);
}
