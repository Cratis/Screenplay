// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RehearsalParser;

public class when_a_rehearsal_is_malformed : Specification
{
    const string Source =
        """
        rehearsal Staging
          grants
          suspends Payments/
          owner Someone
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact] void should_report_each_malformed_line() => _result.Diagnostics.Count(_ => _.Code == DiagnosticCodes.InvalidRehearsalDeclaration).ShouldEqual(3);
}
