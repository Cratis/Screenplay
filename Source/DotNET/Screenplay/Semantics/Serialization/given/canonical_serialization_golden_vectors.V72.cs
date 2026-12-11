// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>Supplies the canonical ESM v72 query calendar example.</summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v72 golden.</summary>
    public static byte[] EsmV72Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v72.json");

    /// <summary>Creates the canonical v72 model with a fixed Date cutoff.</summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV72() => query_filter_source.Compile(
        """
        module Work
          feature Tasks
            slice StateView Overdue
              readmodel TaskView
                name String key
                dueOn Date
              query OverdueTasks => observable TaskView[]
                calendar "Europe/Oslo"
                filter dueOn < today
        """).Model;
}
#endif
