// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_GroupParser;

public class when_a_policy_requires_an_undeclared_group : Specification
{
    const string Source = "policy Finance\n  require group \"corp:Finance\" and (role \"Auditor\" or not group \"Finance\")\n";

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact]
    void should_reject_the_undeclared_local_group_with_a_fix_hint() => _result.Diagnostics.Single().ShouldMatch(_ =>
        _.Code == "PLAY1236" && _.Severity == DiagnosticSeverity.Error && _.Message.Contains("declare it with 'group Finance'", StringComparison.Ordinal));
}
