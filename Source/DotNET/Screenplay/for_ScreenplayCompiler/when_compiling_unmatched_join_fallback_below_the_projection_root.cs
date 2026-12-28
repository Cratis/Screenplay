// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_compiling_unmatched_join_fallback_below_the_projection_root : given.a_compiler
{
    [Theory]
    [InlineData("children entries identified by id")]
    [InlineData("nested detail")]
    void should_refuse_the_directive(string scope)
    {
        var result = _compiler.CompileProjection($"""
            projection Audit => AuditModel
              {scope}
                all
                  count eventCount
                  include unmatched joins
                from SomeEvent
                  amount = value
            """);

        result.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Severity, diagnostic.Location.Line))
            .ShouldEqual([(DiagnosticCodes.InvalidIncludeUnmatchedJoins, DiagnosticSeverity.Error, 5)]);
    }
}
