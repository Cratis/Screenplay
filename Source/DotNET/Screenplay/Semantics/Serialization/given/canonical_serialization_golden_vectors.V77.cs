// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>Supplies the canonical ESM v77 rehearsal access example.</summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v77 golden.</summary>
    public static byte[] EsmV77Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v77.json");

    /// <summary>Creates the canonical v77 model with rehearsals that decide who may select them and override availability in them.</summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV77() => query_filter_source.Compile(
        """
        audience Preview
          description "Tenants taking part in the preview"

        audience Rehearsers
          description "May work in rehearsals"

        audience Testers
          description "May try parts on and off in a rehearsal"

        provide region String from host

        policy RehearsalUsers
          require role "Tester" or role "Developer"

        rehearsal Staging
          description "Against partners' test systems"
          available for Rehearsers or Testers
          authorize RehearsalUsers
          overrides narrow for Testers
            authorize RehearsalUsers
          grants Preview
          suspends Payments/Settlement

        rehearsal Load-Test
          available for Rehearsers
          available when $context.region == "Nordics"
          overrides widen for Testers and not Preview

        rehearsal Demo
          authorize RehearsalUsers

        module Payments
          feature Settlement
            slice StateChange SettleInvoice
              event InvoiceSettled
                invoiceId String
        """).Model;
}
#endif
