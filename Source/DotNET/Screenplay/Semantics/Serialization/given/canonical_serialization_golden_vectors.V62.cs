// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Extensions;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>
/// Supplies the ESM v62 golden: the v61 source plus a clock mapping.
/// </summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>
    /// Gets the source of the v62 golden, including the query with a matching filter from v61.
    /// </summary>
    public static string ClockMappingSource => MatchingQueryFilterSource + """


        module Lending
          feature Loans
            slice StateChange Borrowing
              command BorrowBook
                bookId String identifier
                produces BookBorrowed
                  for bookId
                  dueBy = today + 14 days
              event BookBorrowed
                dueBy Date
        """;

    /// <summary>
    /// Gets the canonical bytes of the v62 golden.
    /// </summary>
    public static byte[] EsmV62Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v62.json");

    /// <summary>
    /// Creates the v62 golden model.
    /// </summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV62()
    {
        using var fixture = ExtensionFixture.Locked("acme/wallet", "1", ExtensionComponentContract);
        var previous = ExtensionContractResolver.Current;
        ExtensionContractResolver.Current = fixture.Resolver();
        try
        {
            var result = property_order_binding.AdmitScreens(ClockMappingSource);
            if (!result.Success) throw new InvalidSemanticContract(string.Join('\n', result.Refusals));
            return ExecutableSemanticModel.Create(LanguageVersion.V62, SemanticVersion.V62, WithoutOperationIdentities(result.Compilation!.Model.Application), 2026);
        }
        finally
        {
            ExtensionContractResolver.Current = previous;
        }
    }
}
#endif
