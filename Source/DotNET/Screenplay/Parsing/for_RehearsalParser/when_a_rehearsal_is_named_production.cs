// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RehearsalParser;

public class when_a_rehearsal_is_named_production : Specification
{
    const string Source =
        """
        rehearsal Production

        rehearsal main
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact] void should_refuse_both_reserved_names() => _result.Diagnostics.Count(_ => _.Code == DiagnosticCodes.ReservedRehearsalName).ShouldEqual(2);
}
