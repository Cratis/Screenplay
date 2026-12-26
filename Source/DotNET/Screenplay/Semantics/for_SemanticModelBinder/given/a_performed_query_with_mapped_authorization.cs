// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.given;

public class a_performed_query_with_mapped_authorization : a_semantic_binder
{
    // Both policies declare the input so a mapping mistakenly passed to Anyone would also bind.
    protected const string Source = """
        policy Anyone
          buyer String
          require anonymous
        policy Buyers
          buyer String
          require role "Buyer"
        module Purchasing
          feature Orders
            slice StateView Listing
              readmodel Order
                orderId String key
              query FindOrder => Order
                by orderId String
                authorize Anyone
                authorize Buyers
                  buyer = orderId
                performer
                  file Queries/FindOrder.cs
        """;
}
