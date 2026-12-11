// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>Supplies the canonical ESM v73 interval constraint example.</summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v73 golden.</summary>
    public static byte[] EsmV73Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v73.json");

    /// <summary>Creates the canonical v73 model with a literal interval length.</summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV73() => query_filter_source.Compile(
        """
        module Work
          feature Reservations
            slice StateChange CreateBooking
              event BookingMade
                startsAt DateTime
                resourceId String
              constraint NoDoubleBooking
                no overlap startsAt for 30 minutes on BookingMade per resourceId
                buffer before 10 minutes
                buffer after 15 minutes
        """).Model;
}
#endif
