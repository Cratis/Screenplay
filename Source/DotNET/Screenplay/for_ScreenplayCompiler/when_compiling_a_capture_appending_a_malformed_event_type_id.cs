// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax.Captures;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_compiling_a_capture_appending_a_malformed_event_type_id : given.a_compiler
{
    const string Source =
        """
        capture Malformed
          key id
          append vessel-
            when added
              name = $.name
          append -vessel
            when added
              name = $.name
          append vessel--registered
            when added
              name = $.name
          append vessel.registered
            when added
              name = $.name
        """;

    CompilationResult<CaptureSyntax> _result;

    void Because() => _result = _compiler.CompileCapture(Source);

    [Fact] void should_not_succeed() => _result.Success.ShouldBeFalse();
    [Fact] void should_report_each_malformed_append() => _result.Diagnostics.Count(_ => _.Code == DiagnosticCodes.InvalidAppendDeclaration).ShouldEqual(4);
}
