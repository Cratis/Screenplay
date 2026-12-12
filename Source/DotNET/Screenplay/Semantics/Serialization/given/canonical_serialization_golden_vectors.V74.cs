// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>Supplies the canonical ESM v74 rehearsal example.</summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v74 golden.</summary>
    public static byte[] EsmV74Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v74.json");

    /// <summary>Creates the canonical v74 model with a described rehearsal that grants an audience and suspends a feature.</summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV74() => query_filter_source.Compile(
        """
        audience Preview
          description "Tenants taking part in the preview"

        rehearsal Staging
          description "Against partners' test systems"
          grants Preview
          suspends Payments/Settlement

        rehearsal Load-Test

        module Payments
          feature Settlement
            slice StateChange SettleInvoice
              event InvoiceSettled
                invoiceId String
        """).Model;
}
#endif
