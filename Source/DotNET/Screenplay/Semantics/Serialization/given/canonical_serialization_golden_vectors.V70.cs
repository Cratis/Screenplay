// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>Supplies the canonical ESM v70 condition arithmetic example.</summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v70 golden.</summary>
    public static byte[] EsmV70Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v70.json");

    /// <summary>Creates the canonical v70 model with two command properties added together.</summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV70() => query_filter_source.Compile(
        """
        module Scheduling
          feature Notice
            slice StateChange Schedule
              command Schedule
                id String identifier
                startMinute Int
                lengthMinutes Int
                validate
                  require startMinute + lengthMinutes <= 1440
                produces Scheduled
                  for id
              event Scheduled
        """).Model;
}
#endif
