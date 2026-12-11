// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_a_query_calendar : given.a_semantic_binder
{
    [Theory]
    [InlineData("calendar from $context.unknown", DiagnosticCodes.InvalidCalendarContextMember)]
    [InlineData("calendar \"Not/AZone\"", DiagnosticCodes.UnknownTimeZone)]
    void should_refuse_an_invalid_zone_source(string declaration, string code)
    {
        var result = Bind(Source(declaration, "filter dueOn < today"));

        result.Success.ShouldBeFalse();
        result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == code && diagnostic.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("filter name == \"boundary\"")]
    [InlineData("performer\n          file Work.cs")]
    void should_warn_without_selecting_v72_when_the_query_has_no_clock(string body)
    {
        var result = Bind(Source("calendar \"UTC\"", body));

        result.Success.ShouldBeTrue();
        result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidQueryCalendar && diagnostic.Severity == DiagnosticSeverity.Warning);
        result.Value!.Model.SemanticVersion.ShouldNotEqual(SemanticVersion.V72);
    }

    static string Source(string declaration, string body) => $$"""
        module Work
          feature Tasks
            slice StateView Browse
              readmodel Task
                name String key
                dueOn Date
              query Overdue => Task[]
                {{declaration}}
                {{body}}
        """;
}
