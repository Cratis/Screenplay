// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Screenplay.CanonicalCorpus;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.CanonicalVectors.Specs.for_QueryTextSearchCorpus;

public class when_loading_v61_source : Specification
{
    SemanticCompilation[] _forms;

    void Because()
    {
        _forms = [.. QueryTextSearchCorpus.SourceForms.Select(Compile)];
        if (Environment.GetEnvironmentVariable("SCREENPLAY_REGENERATE_QUERY_TEXT_SEARCH_CORPUS") == "1")
        {
            var expected = Path.Combine(Root(), "Source/DotNET/Screenplay.CanonicalCorpus/Corpus/QueryTextSearch/v61/expected");
            Directory.CreateDirectory(expected);
            File.WriteAllBytes(Path.Combine(expected, "esm-v61.json"), SemanticModelSerializer.Serialize(_forms[0].Model));
            File.WriteAllText(Path.Combine(expected, "semantic-revision.txt"), $"{_forms[0].Model.Revision}\n");
            Assert.Fail("Query text search corpus regenerated; review, rebuild and rerun without SCREENPLAY_REGENERATE_QUERY_TEXT_SEARCH_CORPUS.");
        }
    }

    [Fact] void should_select_v61() => _forms.All(form => form.Model.LanguageVersion == LanguageVersion.V61 && form.Model.SemanticVersion == SemanticVersion.V61).ShouldBeTrue();

    [Fact]
    void should_pin_bytes_revision_and_strict_round_trip()
    {
        var vector = QueryTextSearchCorpus.V61;
        foreach (var form in _forms)
        {
            form.Model.Revision.ShouldEqual(vector.SemanticRevision);
            SemanticModelSerializer.Serialize(form.Model).SequenceEqual(vector.EsmBytes).ShouldBeTrue();
        }
        SemanticModelSerializer.Serialize(SemanticModelSerializer.Deserialize(vector.EsmBytes.AsSpan())).SequenceEqual(vector.EsmBytes).ShouldBeTrue();
    }

    [Fact]
    void should_execute_text_search_and_preserve_case_sensitive_equality()
    {
        foreach (var form in _forms)
        {
            var plan = SemanticExecutionPlan.Compile(form.Model).Plan!;
            foreach (var expectation in QueryTextSearchCorpus.V61.SpecificationExpectations)
            {
                var run = new SemanticSpecificationRunner().Run(plan, expectation.Specification);
                Assert.True(run.Passed, string.Join('\n', run.Failures));
                run.Execution.Kind.ShouldEqual(expectation.Outcome);
            }
        }
    }

    [Fact]
    void should_refuse_a_supplied_null_search()
    {
        var plan = SemanticExecutionPlan.Compile(_forms[0].Model).Plan!;
        var query = plan.Queries.Values.Single(query => query.Name == "SearchBooks");
        var fixture = plan.Specifications.Values.Single(specification => specification.Name == "TitleMatch");
        var world = SemanticWorld.Create([], [.. fixture.GivenReadModels.Select(row => new SemanticReadModelInstance(row.ReadModel, row.Key, row.Values))]);
        var request = new SemanticQueryRequest(query.Id, SemanticValue.Null) { Filters = [new(query.Filters.Single().Id, SemanticValue.Null)] };
        var result = new SemanticEvaluator().Execute(plan, world, new(default, [], [request], []) { IsReadOnly = true });
        Assert.IsType<SemanticRejected>(result).Category.ShouldEqual(SemanticRejectionCategory.Contract);
    }

    static SemanticCompilation Compile(CanonicalCorpusSourceForm form)
    {
        var catalog = SemanticIdentityCatalogSerializer.Deserialize(form.IdentityCatalogBytes.AsSpan());
        var documents = form.Documents.Select(document => SemanticSourceDocument.Create(catalog.ResolveDocument(document.StableKey), document.StableKey, document.DisplayPath, document.Text));
        var result = new SemanticModelCompiler().Compile("QueryTextSearch", SemanticDocumentSet.Create([.. documents], catalog));
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning).ShouldBeEmpty();

        return result.Value!;
    }

    static string Root([CallerFilePath] string path = "")
    {
        var directory = Directory.GetParent(path);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "Documentation"))) directory = directory.Parent;

        return directory!.FullName;
    }
}
