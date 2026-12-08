// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.CanonicalCorpus;

/// <summary>
/// Provides the portable command clock mapping conformance vector.
/// </summary>
public static class ClockMappingCorpus
{
    const string Name = "ClockMappings";
    const string Specification = "BorrowingABook";
    const string Prefix = "Cratis.Screenplay.CanonicalCorpus.Corpus.ClockMappings.v62";

    /// <summary>Gets the same source under its original path and a relocated path.</summary>
    public static ImmutableArray<CanonicalCorpusSourceForm> SourceForms
    {
        get
        {
            var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create(Name));
            var document = new CanonicalCorpusDocument { StableKey = "lending", DisplayPath = "lending.play", Bytes = Resource("source.play") };
            var source = new CanonicalCorpusSourceForm { Name = "single", Documents = [document], IdentityCatalogBytes = [.. SemanticIdentityCatalogSerializer.Serialize(catalog)] };
            return [source, source with { Name = "relocated", Documents = [document with { DisplayPath = "Archive/lending.play" }] }];
        }
    }

    /// <summary>Gets the canonical ESM and expected outcome.</summary>
    public static CanonicalCorpusVector V62
    {
        get
        {
            var application = ApplicationIdentity.Create(Name);
            var slice = SemanticAddress.ForSlice(application, "Lending", "Loans", "Borrowing");
            var specification = SemanticIdentityCatalog.Empty(application).ResolveSemantic(SemanticAddress.ForSpecification(slice, Specification));
            return new()
            {
                Name = "clock-mappings/v62",
                ApplicationName = Name,
                ApplicationIdentity = application,
                RuntimeStreamId = "00112233-4455-7677-8899-aabbccddeeff",
                SourceForms = SourceForms,
                SpecificationExpectations = [new() { Name = Specification, Specification = specification, Outcome = SemanticExecutionOutcomeKind.Accepted, WorldFactCount = 1 }],
                EsmBytes = Resource("expected.esm-v62.json"),
                SemanticRevision = SemanticRevision.Parse(Encoding.UTF8.GetString(Resource("expected.semantic-revision.txt").AsSpan()).Trim())
            };
        }
    }

    static ImmutableArray<byte> Resource(string name)
    {
        using var stream = typeof(ClockMappingCorpus).Assembly.GetManifestResourceStream($"{Prefix}.{name}") ??
            throw new InvalidSemanticContract($"Clock mapping corpus resource '{name}' is missing.");
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return [.. bytes.ToArray()];
    }
}
