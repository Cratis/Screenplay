// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>Supplies the canonical ESM v79 operation identity example.</summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v79 golden.</summary>
    public static byte[] EsmV79Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v79.json");

    /// <summary>Creates the canonical v79 model: a performed query and a graph query, each with an operation identity, both exposed to agents.</summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV79() => query_filter_source.Compile(
        """
        policy Staff
          require role "Staff"

        module Sales
          authorize Staff
          feature Invoices
            slice StateView Listing
              readmodel Invoice
                invoiceId Uuid key
                title String
              graph Directory
                node InvoiceNode
                  invoiceId Uuid key
                  title String
              query ByPerformer => Invoice[]
                filter title String optional
                performer
                  ```csharp
                  return [];
                  ```
              query ByGraph => Invoice[] graph Directory
                match invoice:InvoiceNode
                return
                  invoiceId = invoice.invoiceId
                  title = invoice.title

        agents
          tokens personal
          query ByPerformer
            scope read
            description "Find invoices through a performer"
          query ByGraph
            scope read
            description "Find invoices through the graph"
        """).Model;
}
#endif
