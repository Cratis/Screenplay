// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RehearsalParser;

public class when_a_rehearsal_has_an_invalid_name : Specification
{
    const string Source =
        """
        rehearsal Load_Test

        rehearsal 2026

        rehearsal Load-Test-With-A-Name-Far-Longer-Than-Allowed
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact] void should_report_every_invalid_name() => _result.Diagnostics.Count(_ => _.Code == DiagnosticCodes.InvalidRehearsalName).ShouldEqual(3);
}
