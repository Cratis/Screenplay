// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticTypedContextCatalog.given;

internal static class a_state_entry_body_model
{
    internal const string Source = """
        concept ParcelId : Uuid
        module Shipping
          feature Pickup
            slice StateView Parcels
              event OrderPacked
                label String
              event PackingConfirmed
                confirmed Bool
              readmodel ParcelStatus
                parcelId ParcelId key
                packed Bool
              projection ParcelStatusProjection => ParcelStatus
                from OrderPacked
                  packed = true
                from PackingConfirmed
                  packed = true
        statemachine ParcelFlow
          follows ParcelStatus
          state Waiting initial
            entering
              ```csharp
              return;
              ```
            on OrderPacked -> Packed
            on PackingConfirmed -> Packed
          state Packed final
            entering
              ```csharp
              return;
              ```
          specification PackingEntersPacked
            when append OrderPacked
              for "9c858901-8a57-4791-81fe-4c455b099bc9"
              label = "PK-1"
            then is Packed
          specification RepeatedPackingDoesNotReenter
            given OrderPacked
              for "9c858901-8a57-4791-81fe-4c455b099bc9"
              label = "PK-1"
            when append PackingConfirmed
              for "9c858901-8a57-4791-81fe-4c455b099bc9"
              confirmed = true
            then is Packed
        """;
}
