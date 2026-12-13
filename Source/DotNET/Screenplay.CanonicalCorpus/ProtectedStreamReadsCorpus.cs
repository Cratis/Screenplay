// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.CanonicalCorpus;

/// <summary>Publishes the canonical protected stream and reducer reads source and its v75 ESM.</summary>
public static class ProtectedStreamReadsCorpus
{
    /// <summary>Gets the application name used to compile the canonical source.</summary>
    public const string ApplicationName = "ProtectedStreamReads";

    /// <summary>Gets the protected source and the identity catalogue shared with its legacy control.</summary>
    public static CanonicalCorpusSourceForm Source
    {
        get
        {
            using var source = typeof(ProtectedStreamReadsCorpus).Assembly.GetManifestResourceStream(
                "Cratis.Screenplay.CanonicalCorpus.Corpus.ProtectedCommandReads.v75.source.application.play") ??
                throw new InvalidSemanticContract("Missing protected stream reads source.");
            using var buffer = new MemoryStream();
            source.CopyTo(buffer);
            var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create(ApplicationName));
            return new()
            {
                Name = "protected-stream-reads/v75",
                Documents = [new() { StableKey = "application", DisplayPath = "application.play", Bytes = [.. buffer.ToArray()] }],
                IdentityCatalogBytes = [.. SemanticIdentityCatalogSerializer.Serialize(catalog)]
            };
        }
    }

    /// <summary>Gets the frozen canonical ESM bytes of the v75 source.</summary>
    public static ImmutableArray<byte> EsmBytes => EsmGoldenVectors.Get(75).Bytes;
}
