// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Extensions;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>
/// Supplies the ESM v63 golden: the v62 source plus a query tone.
/// </summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>
    /// Gets the source of the v63 golden, including the command clock mapping from v62.
    /// </summary>
    public static string QueryToneSource => ClockMappingSource + """


        module Billing
          feature Collections
            slice StateView Outstanding
              readmodel OutstandingInvoice
                invoiceId String key
                dueDate Date optional
              query ListOutstanding => observable OutstandingInvoice[]
                tone dueState
                  danger "Overdue" when dueDate < today
                  warning "Due today" when dueDate < today + 1 days
                  otherwise success "Not due"
        """;

    /// <summary>
    /// Gets the canonical bytes of the v63 golden.
    /// </summary>
    public static byte[] EsmV63Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v63.json");

    /// <summary>
    /// Creates the v63 golden model.
    /// </summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV63()
    {
        using var fixture = ExtensionFixture.Locked("acme/wallet", "1", ExtensionComponentContract);
        var previous = ExtensionContractResolver.Current;
        ExtensionContractResolver.Current = fixture.Resolver();
        try
        {
            var result = property_order_binding.AdmitScreens(QueryToneSource);
            if (!result.Success) throw new InvalidSemanticContract(string.Join('\n', result.Refusals));
            return ExecutableSemanticModel.Create(LanguageVersion.V63, SemanticVersion.V63, WithoutOperationIdentities(result.Compilation!.Model.Application), 2026);
        }
        finally
        {
            ExtensionContractResolver.Current = previous;
        }
    }
}
#endif
