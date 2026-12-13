// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>Supplies the canonical ESM v78 role declaration example.</summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v78 golden.</summary>
    public static byte[] EsmV78Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v78.json");

    /// <summary>Creates the canonical v78 model with roles that carry other roles, one of them only the operator may assign.</summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV78() => query_filter_source.Compile(
        """
        role Maintainer
          description "Runs the organization's workspace"
          carries Member
          carries cratis-identity:access-administrator

        role Member

        role Operator
          description "Keeps the service running"
          carries Maintainer
          operator only

        policy Maintainers
          require role "Maintainer"

        module Payments
          feature Settlement
            slice StateChange SettleInvoice
              event InvoiceSettled
                invoiceId String
        """).Model;
}
#endif
