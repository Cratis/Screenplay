// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.CanonicalCorpus;

/// <summary>Publishes the source and canonical ESM for command clock value offsets.</summary>
public static class ClockValueOffsetsCorpus
{
    const string Prefix = "Cratis.Screenplay.CanonicalCorpus.Corpus.ClockValueOffsets.v69";
    const string Application = "ClockValueOffsets";

    /// <summary>Gets the canonical source form and identity catalog.</summary>
    public static CanonicalCorpusSourceForm Source
    {
        get
        {
            var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create(Application));
            return new()
            {
                Name = "focused",
                Documents = [new() { StableKey = "notice", DisplayPath = "module.play", Bytes = Read("source.module.play") }],
                IdentityCatalogBytes = [.. SemanticIdentityCatalogSerializer.Serialize(catalog)]
            };
        }
    }

    /// <summary>Gets the version-69 model and expected specification outcomes.</summary>
    public static CanonicalCorpusVector V69 => new()
    {
        Name = "clock-value-offsets/v69",
        ApplicationName = Application,
        ApplicationIdentity = ApplicationIdentity.Create(Application),
        RuntimeStreamId = "3fa85f64-5717-4562-b3fc-2c963f66afa6",
        SourceForms = [Source],
        EsmBytes = Read("expected.esm-v69.json"),
        SemanticRevision = SemanticRevision.Parse(Encoding.UTF8.GetString(Read("expected.semantic-revision.txt").AsSpan()).Trim()),
        SpecificationExpectations =
        [
            Expect("AtBoundary", SemanticExecutionOutcomeKind.Accepted, 2),
            Expect("BeforeBoundary", SemanticExecutionOutcomeKind.Rejected, 1),
            Expect("AtCommandBoundary", SemanticExecutionOutcomeKind.Accepted, 2),
            Expect("BeforeCommandBoundary", SemanticExecutionOutcomeKind.Rejected, 1)
        ]
    };

    static CanonicalCorpusSpecificationExpectation Expect(string name, SemanticExecutionOutcomeKind outcome, int facts)
    {
        var application = ApplicationIdentity.Create(Application);
        var slice = SemanticAddress.ForSlice(application, "Scheduling", "Notice", "Schedule");
        return new()
        {
            Specification = SemanticIdentityCatalog.Empty(application).ResolveSemantic(SemanticAddress.ForSpecification(slice, name)),
            Name = name,
            Outcome = outcome,
            WorldFactCount = facts
        };
    }

    static ImmutableArray<byte> Read(string name)
    {
        using var stream = typeof(ClockValueOffsetsCorpus).Assembly.GetManifestResourceStream($"{Prefix}.{name}") ??
            throw new InvalidSemanticContract($"Missing clock value offset corpus resource '{name}'.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return [.. buffer.ToArray()];
    }
}
