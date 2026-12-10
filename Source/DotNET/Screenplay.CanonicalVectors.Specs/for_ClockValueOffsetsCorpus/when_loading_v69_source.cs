// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.CanonicalCorpus;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.CanonicalVectors.Specs.for_ClockValueOffsetsCorpus;

public class when_loading_v69_source : Specification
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
    void should_execute_clock_value_offsets_after_a_strict_round_trip()
    {
        var serialized = SemanticModelSerializer.Serialize(_model);
        if (Environment.GetEnvironmentVariable("SCREENPLAY_REGENERATE_CLOCK_VALUE_OFFSETS_CORPUS") == "1")
        {
            var expected = Path.Combine(Root(), "Source/DotNET/Screenplay.CanonicalCorpus/Corpus/ClockValueOffsets/v69/expected");
            Directory.CreateDirectory(expected);
            File.WriteAllBytes(Path.Combine(expected, "esm-v69.json"), serialized);
            File.WriteAllText(Path.Combine(expected, "semantic-revision.txt"), $"{_model.Revision}\n");
            Assert.Fail("Clock value offsets corpus regenerated; rebuild and rerun without SCREENPLAY_REGENERATE_CLOCK_VALUE_OFFSETS_CORPUS.");
        }

        var vector = ClockValueOffsetsCorpus.V69;
        _model.SemanticVersion.ShouldEqual(SemanticVersion.V69);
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
    void should_refuse_the_new_major_in_a_v68_reader()
    {
        var serialized = SemanticModelSerializer.Serialize(_model);
        Assert.Throws<InvalidSemanticContract>(() => UnknownPreservingSemanticModelReader.Read(serialized, new(68, 0, uint.MaxValue)));
    }

    [Fact]
    void should_refuse_value_offsets_shipped_under_the_old_version()
    {
        var document = Encoding.UTF8.GetString(SemanticModelSerializer.Serialize(_model))
            .Replace("\"schemaVersion\":69", "\"schemaVersion\":68", StringComparison.Ordinal)
            .Replace("\"69.0\"", "\"68.0\"", StringComparison.Ordinal);

        Assert.Throws<InvalidSemanticContract>(() => StrictSemanticDocument.Read(Encoding.UTF8.GetBytes(document)));
    }

    [Theory]
    [InlineData("          startsAt >= now + NoticeById.minutes minutes message \"The appointment is before the required notice period.\"")]
    [InlineData("        produces when startsAt >= now + NoticeById.minutes minutes\n          Scheduled\n            for id")]
    void should_refuse_a_protected_read_offset_outside_require(string replacement)
    {
        const string requireAndProduce = "          require startsAt >= now + NoticeById.minutes minutes\n            message \"The appointment is before the required notice period.\"\n        produces Scheduled\n          for id";
        if (replacement.StartsWith("          ", StringComparison.Ordinal)) replacement += "\n        produces Scheduled\n          for id";
        var result = Compile(source => source.Replace(requireAndProduce, replacement, StringComparison.Ordinal));

        result.Success.ShouldBeFalse();
        result.Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax).ShouldBeTrue();
    }

    static CompilationResult<SemanticCompilation> Compile(Func<string, string> transform)
    {
        var form = ClockValueOffsetsCorpus.Source;
        var catalog = SemanticIdentityCatalogSerializer.Deserialize(form.IdentityCatalogBytes.AsSpan());
        var documents = form.Documents.Select(document => SemanticSourceDocument.Create(catalog.ResolveDocument(document.StableKey), document.StableKey, document.DisplayPath, transform(document.Text)));
        return new SemanticModelCompiler().Compile("ClockValueOffsets", SemanticDocumentSet.Create([.. documents], catalog));
    }

    static string Root([CallerFilePath] string path = "")
    {
        var directory = Directory.GetParent(path);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "Documentation"))) directory = directory.Parent;
        return directory!.FullName;
    }
}
