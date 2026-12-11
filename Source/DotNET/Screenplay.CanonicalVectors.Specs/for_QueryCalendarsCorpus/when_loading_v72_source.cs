// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using Cratis.Screenplay.CanonicalCorpus;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.CanonicalVectors.Specs.for_QueryCalendarsCorpus;

public class when_loading_v72_source : Specification
{
    ExecutableSemanticModel _model;

    void Because()
    {
        var result = Compile(document => document);
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        result.Diagnostics.ShouldBeEmpty();
        _model = result.Value!.Model;
    }

    [Fact]
    void should_execute_queries_in_their_calendars_after_a_strict_round_trip()
    {
        var serialized = SemanticModelSerializer.Serialize(_model);
        if (Environment.GetEnvironmentVariable("SCREENPLAY_REGENERATE_QUERY_CALENDARS_CORPUS") == "1")
        {
            var expected = Path.Combine(Root(), "Source/DotNET/Screenplay.CanonicalCorpus/Corpus/QueryCalendars/v72/expected");
            Directory.CreateDirectory(expected);
            File.WriteAllBytes(Path.Combine(expected, "esm-v72.json"), serialized);
            File.WriteAllText(Path.Combine(expected, "semantic-revision.txt"), $"{_model.Revision}\n");
            Assert.Fail("Query calendars corpus regenerated; rebuild and rerun without SCREENPLAY_REGENERATE_QUERY_CALENDARS_CORPUS.");
        }

        var vector = QueryCalendarsCorpus.V72;
        _model.SemanticVersion.ShouldEqual(SemanticVersion.V72);
        _model.Revision.ShouldEqual(vector.SemanticRevision);
        serialized.SequenceEqual(vector.EsmBytes).ShouldBeTrue();

        var roundTripped = SemanticModelSerializer.Deserialize(vector.EsmBytes.AsSpan());
        SemanticModelSerializer.Serialize(roundTripped).SequenceEqual(vector.EsmBytes).ShouldBeTrue();
        var plan = SemanticExecutionPlan.Compile(roundTripped).Plan!;
        foreach (var expectation in vector.SpecificationExpectations)
        {
            var run = new SemanticSpecificationRunner().Run(plan, expectation.Specification);
            Assert.True(run.Passed, $"{expectation.Specification}: {run.Execution}\n{string.Join('\n', run.Failures)}");
            run.Execution.Kind.ShouldEqual(expectation.Outcome);
            Assert.Equal(expectation.WorldFactCount, run.Execution.World.Facts.Length);
        }
    }

    [Fact]
    void should_refuse_the_new_major_in_a_v71_reader()
    {
        var serialized = SemanticModelSerializer.Serialize(_model);
        Assert.Throws<InvalidSemanticContract>(() => UnknownPreservingSemanticModelReader.Read(serialized, new(71, 0, uint.MaxValue)));
    }

    [Fact]
    void should_refuse_query_calendars_shipped_under_the_old_version()
    {
        var document = Encoding.UTF8.GetString(SemanticModelSerializer.Serialize(_model))
            .Replace("\"schemaVersion\":72", "\"schemaVersion\":71", StringComparison.Ordinal)
            .Replace("\"72.0\"", "\"71.0\"", StringComparison.Ordinal);

        Assert.Throws<InvalidSemanticContract>(() => StrictSemanticDocument.Read(Encoding.UTF8.GetBytes(document)));
    }

    [Theory]
    [InlineData("ClockViews", 72u)]
    [InlineData("ByApplicationDate", 71u)]
    void should_round_trip_the_scoped_model_at_its_applicable_version(string slice, uint major)
    {
        var scoped = ExecutableSemanticModelScope.Select(_model, $"Work.Tasks.{slice}");
        var reloaded = SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(scoped));
        reloaded.SemanticVersion.ShouldEqual(new SemanticVersion(major, 0));
        reloaded.Application.Modules.Single().Features.Single().Slices.Single().Name.ShouldEqual(slice);
    }

    static CompilationResult<SemanticCompilation> Compile(Func<string, string> transform)
    {
        var form = QueryCalendarsCorpus.Source;
        var catalog = SemanticIdentityCatalogSerializer.Deserialize(form.IdentityCatalogBytes.AsSpan());
        var documents = form.Documents.Select(document => SemanticSourceDocument.Create(catalog.ResolveDocument(document.StableKey), document.StableKey, document.DisplayPath, transform(document.Text)));
        return new SemanticModelCompiler().Compile("QueryCalendars", SemanticDocumentSet.Create([.. documents], catalog));
    }

    static string Root([CallerFilePath] string path = "")
    {
        var directory = Directory.GetParent(path);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "Documentation"))) directory = directory.Parent;
        return directory!.FullName;
    }
}
