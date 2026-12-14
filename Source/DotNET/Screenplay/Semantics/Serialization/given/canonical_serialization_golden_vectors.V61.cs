// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Extensions;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>
/// Supplies the ESM v61 golden: the v60 source plus a query with a matching filter.
/// </summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>
    /// Gets the source of the v61 golden, including the graph projection from v60.
    /// </summary>
    public static string MatchingQueryFilterSource => GraphProjectionScopeSource + """


        module SearchLibrary
          feature Browsing
            slice StateView FindBooks
              readmodel Book
                bookId String key
                title String
                author String
              query SearchBooks => Book[]
                filter search String optional matching title contains search or author starts with search
        """;

    /// <summary>
    /// Gets the canonical bytes of the v61 golden.
    /// </summary>
    public static byte[] EsmV61Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v61.json");

    /// <summary>
    /// Creates the v61 golden model.
    /// </summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV61()
    {
        using var fixture = ExtensionFixture.Locked("acme/wallet", "1", ExtensionComponentContract);
        var previous = ExtensionContractResolver.Current;
        ExtensionContractResolver.Current = fixture.Resolver();
        try
        {
            var result = property_order_binding.AdmitScreens(MatchingQueryFilterSource);
            if (!result.Success) throw new InvalidSemanticContract(string.Join('\n', result.Refusals));
            return ExecutableSemanticModel.Create(LanguageVersion.V61, SemanticVersion.V61, WithoutOperationIdentities(result.Compilation!.Model.Application), 2026);
        }
        finally
        {
            ExtensionContractResolver.Current = previous;
        }
    }
}
#endif
