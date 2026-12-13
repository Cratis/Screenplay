// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.CanonicalCorpus;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.CanonicalVectors.Specs.for_ProtectedCommandReadsCorpus;

public class when_loading_v75_source : Specification
{
    const string Preamble = "command reads protected\n";

    [Fact]
    void should_reproduce_the_v75_bytes_and_round_trip_them()
    {
        var result = Compile(source => source);
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        result.Diagnostics.ShouldBeEmpty();
        var model = result.Value!.Model;
        model.SemanticVersion.ShouldEqual(SemanticVersion.V75);
        model.LanguageVersion.ShouldEqual(LanguageVersion.V75);
        var bytes = ProtectedStreamReadsCorpus.EsmBytes;
        SemanticModelSerializer.Serialize(model).SequenceEqual(bytes).ShouldBeTrue();
        SemanticModelSerializer.Serialize(SemanticModelSerializer.Deserialize(bytes.AsSpan())).SequenceEqual(bytes).ShouldBeTrue();
    }

    [Fact]
    void should_refuse_the_identical_source_without_the_protection_preamble()
    {
        var legacy = Compile(source => source.StartsWith(Preamble, StringComparison.Ordinal) ? source[Preamble.Length..] : throw new InvalidOperationException("Missing protected preamble."));
        legacy.Success.ShouldBeFalse();
        legacy.Value.ShouldBeNull();
        legacy.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.PreservedLegacySemanticSyntax);
        legacy.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax);
    }

    [Theory]
    [InlineData("reads Balance\n          stream Ledger.Balances\n            streamId = period", "reads Balance", "stream-scope-required")]
    [InlineData("stream Ledger.Balances\n            streamId = period", "stream Ledger", "all-streams")]
    [InlineData("stream Ledger.Balances\n            streamId = period", "stream Ledger.Balances", "stream-id-required")]
    [InlineData("stream Ledger.Balances\n            streamId = period", "stream Ledger.Archive\n            streamId = period", "stream-scope-mismatch")]
    [InlineData("stream Ledger.Balances\n          streamId = period\n        produces Recorded", "stream Ledger.Archive\n          streamId = period\n        produces Recorded", "stream-scope-mismatch")]
    [InlineData("reads Restatement", "reads Restatement\n          stream Ledger.Archive\n            streamId = \"a\"", "stream-reducer")]
    void should_refuse_an_unprotectable_scope(string original, string replacement, string reason)
    {
        var result = Compile(source => source.Replace(original, replacement, StringComparison.Ordinal));
        result.Success.ShouldBeFalse();
        result.Diagnostics.Single(diagnostic => diagnostic.Code == DiagnosticCodes.UnprotectableDecisionRead)
            .Arguments["reason"].ShouldEqual(DiagnosticArgument.Keyword(reason));
    }

    [Fact]
    void should_admit_a_stream_read_of_an_ordinary_projection()
    {
        var result = Compile(source => source.Replace("readmodel Balance\n        stream Ledger.Balances", "readmodel Balance", StringComparison.Ordinal));
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        result.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V75);
        result.Value.Model.Application.Modules.Single().Features.Single().Slices.SelectMany(slice => slice.ReadModels).Single(model => model.Name == "Balance").Stream.ShouldBeNull();
    }

    [Fact]
    void should_refuse_v75_members_shipped_under_an_older_version()
    {
        var bytes = ProtectedStreamReadsCorpus.EsmBytes;
        var downgraded = Encoding.UTF8.GetString(bytes.AsSpan())
            .Replace("\"schemaVersion\":75", "\"schemaVersion\":74", StringComparison.Ordinal)
            .Replace("\"75.0\"", "\"74.0\"", StringComparison.Ordinal);
        Assert.Throws<InvalidSemanticContract>(() => StrictSemanticDocument.Read(Encoding.UTF8.GetBytes(downgraded)));
        Assert.Throws<InvalidSemanticContract>(() => UnknownPreservingSemanticModelReader.Read(bytes.AsSpan(), new(74, 0, uint.MaxValue)));
    }

    static CompilationResult<SemanticCompilation> Compile(Func<string, string> transform)
    {
        var form = ProtectedStreamReadsCorpus.Source;
        var catalog = SemanticIdentityCatalogSerializer.Deserialize(form.IdentityCatalogBytes.AsSpan());
        var documents = form.Documents.Select(document => SemanticSourceDocument.Create(catalog.ResolveDocument(document.StableKey), document.StableKey, document.DisplayPath, transform(document.Text)));
        return new SemanticModelCompiler().Compile(ProtectedStreamReadsCorpus.ApplicationName, SemanticDocumentSet.Create([.. documents], catalog));
    }
}
