// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_an_every_mapping_is_refused_for_several_handlers : given.a_semantic_binder
{
    const string Source = """
        command reads protected
        module Organization
          feature People
            slice StateView Chart
              event Registered
                id Uuid
                nick String
              event Renamed
                id Uuid
                nick String
              graph Organization
                node Person
                  personId Uuid key
                  age Int optional
              projection Chart => graph Organization
                node Person
                  every
                    age = nick
                  from Registered key id
                  from Renamed key id
        """;

    [Theory]
    [InlineData("String", "nick", 1)]
    [InlineData("Bool", "nick", 2)]
    [InlineData("String", "missing", 2)]
    void should_report_each_distinct_error_once(string renamedNickType, string source, int errors)
    {
        var model = Source.Replace("nick String\n      graph", $"nick {renamedNickType}\n      graph", StringComparison.Ordinal)
            .Replace("age = nick", $"age = {source}", StringComparison.Ordinal);
        var result = Bind(model);
        var line = Array.FindIndex(Source.Split('\n'), text => text.Contains("age = nick", StringComparison.Ordinal)) + 1;
        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => (diagnostic.Code, diagnostic.Location.Line))
            .ShouldEqual(Enumerable.Repeat((DiagnosticCodes.InvalidSemanticBinding, line), errors));
    }
}
