// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.CanonicalCorpus;

/// <summary>Publishes the source and canonical ESM for interval constraints.</summary>
public static class IntervalConstraintsCorpus
{
    const string Prefix = "Cratis.Screenplay.CanonicalCorpus.Corpus.IntervalConstraints.v73";
    const string Application = "IntervalConstraints";

    /// <summary>Gets the canonical source form and identity catalog.</summary>
    public static CanonicalCorpusSourceForm Source
    {
        get
        {
            var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create(Application));
            return new()
            {
                Name = "focused",
                Documents = [new() { StableKey = "reservations", DisplayPath = "module.play", Bytes = Read("source.module.play") }],
                IdentityCatalogBytes = [.. SemanticIdentityCatalogSerializer.Serialize(catalog)]
            };
        }
    }

    /// <summary>Gets the version-73 model and expected specification outcomes.</summary>
    public static CanonicalCorpusVector V73 => new()
    {
        Name = "interval-constraints/v73",
        ApplicationName = Application,
        ApplicationIdentity = ApplicationIdentity.Create(Application),
        RuntimeStreamId = "3fa85f64-5717-4562-b3fc-2c963f66afa6",
        SourceForms = [Source],
        EsmBytes = Read("expected.esm-v73.json"),
        SemanticRevision = SemanticRevision.Parse(Encoding.UTF8.GetString(Read("expected.semantic-revision.txt").AsSpan()).Trim()),
        SpecificationExpectations =
        [
            Expect("MakeBooking", "RefusesOverlap", SemanticExecutionOutcomeKind.Rejected, 1),
            Expect("MakeBooking", "AllowsAdjacency", SemanticExecutionOutcomeKind.Accepted, 2),
            Expect("MakeBooking", "ReschedulesSameBooking", SemanticExecutionOutcomeKind.Accepted, 2),
            Expect("MakeBooking", "ReleasesCancelledBooking", SemanticExecutionOutcomeKind.Accepted, 3),
            Expect("MakeBooking", "AllowsAnotherResource", SemanticExecutionOutcomeKind.Accepted, 2),
            Expect("BookWithCleanup", "AllowsAtAfterEdge", SemanticExecutionOutcomeKind.Accepted, 2),
            Expect("BookWithCleanup", "RefusesInsideAfterEdge", SemanticExecutionOutcomeKind.Rejected, 1),
            Expect("BookWithSetup", "AllowsAtBeforeEdge", SemanticExecutionOutcomeKind.Accepted, 2),
            Expect("BookWithSetup", "RefusesInsideBeforeEdge", SemanticExecutionOutcomeKind.Rejected, 1),
            Expect("OpenBillingPeriod", "AllowsAtPriorEndDate", SemanticExecutionOutcomeKind.Accepted, 2)
        ]
    };

    static CanonicalCorpusSpecificationExpectation Expect(string sliceName, string name, SemanticExecutionOutcomeKind outcome, int facts)
    {
        var application = ApplicationIdentity.Create(Application);
        var slice = SemanticAddress.ForSlice(application, "Work", "Reservations", sliceName);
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
        using var stream = typeof(IntervalConstraintsCorpus).Assembly.GetManifestResourceStream($"{Prefix}.{name}") ??
            throw new InvalidSemanticContract($"Missing interval constraints corpus resource '{name}'.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return [.. buffer.ToArray()];
    }
}
