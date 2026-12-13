// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using System.Text;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>Supplies the canonical ESM v75 protected reads example.</summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v75 golden.</summary>
    public static byte[] EsmV75Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v75.json");

    internal static string ProtectedReadsV75Source => Encoding.UTF8.GetString(ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.protected-reads-v75.play"));

    /// <summary>Creates the canonical v75 model with a per-stream projection and a reducer read.</summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV75()
    {
        const string application = "ProtectedStreamReads";
        const string key = "application";
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create(application));
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument(key), key, "application.play", ProtectedReadsV75Source);
        var result = new SemanticModelCompiler().Compile(application, SemanticDocumentSet.Create([document], catalog));
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")));
        return result.Value!.Model;
    }
}
#endif
