// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Screenplay.CanonicalCorpus;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.CanonicalVectors.Specs.for_QueryMembershipFilterCorpus;

public class when_loading_v67_source : Specification
{
    ExecutableSemanticModel _model;

    void Because()
    {
        var form = QueryMembershipFilterCorpus.Source;
        var catalog = SemanticIdentityCatalogSerializer.Deserialize(form.IdentityCatalogBytes.AsSpan());
        var documents = form.Documents.Select(document => SemanticSourceDocument.Create(catalog.ResolveDocument(document.StableKey), document.StableKey, document.DisplayPath, document.Text));
        var result = new SemanticModelCompiler().Compile("QueryMembershipFilter", SemanticDocumentSet.Create([.. documents], catalog));
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        result.Diagnostics.ShouldBeEmpty();
        _model = result.Value!.Model;
    }

    [Fact]
    void should_preserve_membership_and_its_results_after_strict_round_trip()
    {
        var serialized = SemanticModelSerializer.Serialize(_model);
        if (Environment.GetEnvironmentVariable("SCREENPLAY_REGENERATE_QUERY_MEMBERSHIP_CORPUS") == "1")
        {
            var expected = Path.Combine(Root(), "Source/DotNET/Screenplay.CanonicalCorpus/Corpus/QueryMembershipFilter/v67/expected");
            Directory.CreateDirectory(expected);
            File.WriteAllBytes(Path.Combine(expected, "esm-v67.json"), serialized);
            File.WriteAllText(Path.Combine(expected, "semantic-revision.txt"), $"{_model.Revision}\n");
            Assert.Fail("Membership corpus regenerated; rebuild and rerun without SCREENPLAY_REGENERATE_QUERY_MEMBERSHIP_CORPUS.");
        }

        var vector = QueryMembershipFilterCorpus.V67;
        _model.SemanticVersion.ShouldEqual(SemanticVersion.V67);
        _model.Revision.ShouldEqual(vector.SemanticRevision);
        serialized.SequenceEqual(vector.EsmBytes).ShouldBeTrue();

        var roundTripped = SemanticModelSerializer.Deserialize(vector.EsmBytes.AsSpan());
        SemanticModelSerializer.Serialize(roundTripped).SequenceEqual(vector.EsmBytes).ShouldBeTrue();
        var plan = SemanticExecutionPlan.Compile(roundTripped).Plan!;
        foreach (var expectation in vector.SpecificationExpectations)
        {
            var run = new SemanticSpecificationRunner().Run(plan, expectation.Specification);
            Assert.True(run.Passed, string.Join('\n', run.Failures));
            run.Execution.Kind.ShouldEqual(expectation.Outcome);
        }
    }

    static string Root([CallerFilePath] string path = "")
    {
        var directory = Directory.GetParent(path);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "Documentation"))) directory = directory.Parent;
        return directory!.FullName;
    }
}
