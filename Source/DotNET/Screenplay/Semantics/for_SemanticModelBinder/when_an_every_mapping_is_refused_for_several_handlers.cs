// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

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
    [InlineData("String", "age = nick", 1)]
    [InlineData("Bool", "age = nick", 2)]
    [InlineData("String optional", "age = nick", 2)]
    [InlineData("String", "age = missing", 2)]
    [InlineData("String", "add age by nick", 1)]
    [InlineData("Bool", "add age by nick", 2)]
    void should_report_each_distinct_error_once(string renamedNickType, string mapping, int errors)
    {
        var model = Source.Replace("nick String\n      graph", $"nick {renamedNickType}\n      graph", StringComparison.Ordinal)
            .Replace("age = nick", mapping, StringComparison.Ordinal);
        var result = Bind(model);
        var line = Array.FindIndex(Source.Split('\n'), text => text.Contains("age = nick", StringComparison.Ordinal)) + 1;
        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => (diagnostic.Code, diagnostic.Location.Line))
            .ShouldEqual(Enumerable.Repeat((DiagnosticCodes.InvalidSemanticBinding, line), errors));
    }

    [Fact]
    void should_report_both_authored_mappings_after_round_tripping_syntax()
    {
        var source = Source.Replace("age Int optional", "age Int optional\n          score Int optional", StringComparison.Ordinal)
            .Replace("age = nick", "age = nick\n            score = nick", StringComparison.Ordinal);
        var parsed = new ScreenplayCompiler().Parse(source).Value!;
        var syntax = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(parsed));
        var catalog = SemanticIdentityCatalog.Empty(_applicationIdentity);
        const string StableKey = "application-document";
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument(StableKey), StableKey, "application.play", source);

        var result = _binder.Bind("Projects", syntax, SemanticDocumentSet.Create([document], catalog));

        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => diagnostic.Code).ShouldEqual(DiagnosticCodes.InvalidSemanticBinding, DiagnosticCodes.InvalidSemanticBinding);
    }
}
