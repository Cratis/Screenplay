// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_clock_operands.given;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_clock_operands;

public class with_value_offsets : a_clock_binder
{
    [Theory]
    [InlineData("notice Int", "startsAt >= now - notice minutes", true)]
    [InlineData("notice Decimal", "startsAt >= now + notice hours", true)]
    [InlineData("notice Int optional", "startsAt >= now + notice minutes", false)]
    [InlineData("notice Int[]", "startsAt >= now + notice minutes", false)]
    [InlineData("notice String", "startsAt >= now + notice minutes", false)]
    [InlineData("notice Int", "startsAt >= today + notice hours", false)]
    public void should_require_a_numeric_scalar_and_a_compatible_unit(string property, string comparison, bool expected)
    {
        var result = BindClock($$"""
            module Scheduling
              feature Notice
                slice StateChange Schedule
                  event Scheduled
                  command Schedule
                    id String identifier
                    startsAt {{(comparison.Contains("today", StringComparison.Ordinal) ? "Date" : "DateTime")}}
                    {{property}}
                    validate
                      require {{comparison}}
                    produces Scheduled
                      for id
            """);

        result.Success.ShouldEqual(expected);
        if (expected) result.Value!.SemanticVersion.ShouldEqual(SemanticVersion.V69);
        else result.Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax).ShouldBeTrue();
    }
}
