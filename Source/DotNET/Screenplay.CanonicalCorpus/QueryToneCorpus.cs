// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.CanonicalCorpus;

/// <summary>
/// Provides the portable query row tone conformance vector.
/// </summary>
public static class QueryToneCorpus
{
    const string Name = "QueryTones";
    const string Specification = "ClassifyOpenInvoices";
    const string Prefix = "Cratis.Screenplay.CanonicalCorpus.Corpus.QueryTones.v63";

    /// <summary>Gets the same source under its original path and a relocated path.</summary>
    public static ImmutableArray<CanonicalCorpusSourceForm> SourceForms
    {
        get
        {
            var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create(Name));
            var document = new CanonicalCorpusDocument { StableKey = "billing", DisplayPath = "query-tones.play", Bytes = Resource("source.play") };
            var source = new CanonicalCorpusSourceForm { Name = "single", Documents = [document], IdentityCatalogBytes = [.. SemanticIdentityCatalogSerializer.Serialize(catalog)] };
            return [source, source with { Name = "relocated", Documents = [document with { DisplayPath = "Archive/query-tones.play" }] }];
        }
    }

    /// <summary>Gets the canonical ESM and expected outcome.</summary>
    public static CanonicalCorpusVector V63
    {
        get
        {
            var application = ApplicationIdentity.Create(Name);
            var slice = SemanticAddress.ForSlice(application, "Billing", "Invoices", "OpenInvoices");
            return new()
            {
                Name = "query-tones/v63",
                ApplicationName = Name,
                ApplicationIdentity = application,
                RuntimeStreamId = "00112233-4455-7677-8899-aabbccddeeff",
                SourceForms = SourceForms,
                SpecificationExpectations = [.. new[] { Specification, "ReclassifyAfterLocalMidnight", "AnUnmatchedRowHasNoToneOrWords" }.Select(name => new CanonicalCorpusSpecificationExpectation
                {
                    Name = name,
                    Specification = SemanticIdentityCatalog.Empty(application).ResolveSemantic(SemanticAddress.ForSpecification(slice, name)),
                    Outcome = SemanticExecutionOutcomeKind.Accepted,
                    WorldFactCount = 0
                })],
                EsmBytes = Resource("expected.esm-v63.json"),
                SemanticRevision = SemanticRevision.Parse(Encoding.UTF8.GetString(Resource("expected.semantic-revision.txt").AsSpan()).Trim())
            };
        }
    }

    static ImmutableArray<byte> Resource(string name)
    {
        using var stream = typeof(QueryToneCorpus).Assembly.GetManifestResourceStream($"{Prefix}.{name}") ??
            throw new InvalidSemanticContract($"Query tone corpus resource '{name}' is missing.");
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return [.. bytes.ToArray()];
    }
}
