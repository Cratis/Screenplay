// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>Supplies the canonical ESM v71 query row filter example.</summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v71 golden.</summary>
    public static byte[] EsmV71Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v71.json");

    /// <summary>Creates the canonical v71 model with a fixed Date cutoff.</summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV71() => query_filter_source.Compile(
        """
        module Work
          feature Tasks
            slice StateView Overdue
              readmodel TaskView
                name String key
                dueOn Date
              query OverdueTasks => observable TaskView[]
                filter dueOn < today
        """).Model;
}
#endif
