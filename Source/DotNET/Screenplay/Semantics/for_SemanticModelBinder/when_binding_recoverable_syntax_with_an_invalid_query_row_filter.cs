// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_recoverable_syntax_with_an_invalid_query_row_filter : Specification
{
    [Theory]
    [InlineData("filter rank > {huge}")]
    [InlineData("filter missing < today")]
    [InlineData("filter dueOn < today\n        performer\n          ```csharp\n          return readModels;\n          ```")]
    void should_refuse_the_model_instead_of_dropping_the_filter(string body)
    {
        var source = $$"""
            module Work
              feature Tasks
                slice StateView Tasks
                  readmodel TaskView
                    dueOn Date
                    rank Int
                  query Pending => TaskView[]
                    filter rank >= 0
                    {{body.Replace("{huge}", new string('9', 400), StringComparison.Ordinal)}}
            """;
        var compiled = new ScreenplayCompiler().Compile(source);
        var syntax = Assert.IsType<ApplicationSyntax>(compiled.Value);
        Assert.Contains(compiled.Diagnostics, diagnostic => diagnostic.Code == DiagnosticCodes.InvalidQueryRowFilter);
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Work"));
        const string key = "tasks";
        var documents = SemanticDocumentSet.Create([SemanticSourceDocument.Create(catalog.ResolveDocument(key), key, "tasks.play", source)], catalog);

        var result = new SemanticModelBinder().Bind("Work", syntax, documents);

        Assert.False(result.Success);
        Assert.Null(result.Value);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == DiagnosticCodes.InvalidQueryRowFilter && diagnostic.Severity == DiagnosticSeverity.Error);
    }
}
