// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>Supplies the canonical ESM v69 clock value offset example.</summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v69 golden.</summary>
    public static byte[] EsmV69Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v69.json");

    /// <summary>Creates the canonical v69 model with a command property as the offset amount.</summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV69() => query_filter_source.Compile(
        """
        module Scheduling
          feature Notice
            slice StateChange Schedule
              command Schedule
                id String identifier
                startsAt DateTime
                minimumNotice Int
                validate
                  require startsAt >= now + minimumNotice minutes
                produces Scheduled
                  for id
              event Scheduled
        """).Model;
}
#endif
