// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RehearsalParser;

public class when_a_rehearsal_is_declared_twice : Specification
{
    const string Source =
        """
        rehearsal Staging

        rehearsal staging
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact] void should_report_the_duplicate_ignoring_case() => _result.Diagnostics.Single(_ => _.Code == DiagnosticCodes.DuplicateRehearsal).Location.Line.ShouldEqual(3);
}
