// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>Supplies the canonical ESM v68 projection template example.</summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v68 golden.</summary>
    public static byte[] EsmV68Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v68.json");

    /// <summary>Creates the canonical v68 model with text and event value parts.</summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV68() => query_filter_source.Compile(
        """
        module Contacts
          feature Registration
            slice StateChange Register
              event Registered
                firstName String
                lastName String optional
            slice StateView Browse
              readmodel Contact
                id String key
                fullName String
              projection Contacts => Contact
                from Registered
                  fullName = `${firstName} ${lastName}`
        """).Model;
}
#endif
