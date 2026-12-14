// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>Supplies the canonical ESM v80 group policy example.</summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v80 golden.</summary>
    public static byte[] EsmV80Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v80.json");

    /// <summary>Creates the canonical v80 model: a performed query and a graph query, each exposed to agents, plus two group declarations and a group policy.</summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV80() => query_filter_source.Compile(
        """
        group Finance
          description "Works in finance"
        group Payroll

        policy FinanceMembers
          require group "Finance"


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
