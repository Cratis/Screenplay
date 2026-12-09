// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.Execution.for_SemanticQueryRun;
using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

/// <summary>Supplies the canonical ESM v67 query membership example.</summary>
public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v67 golden.</summary>
    public static byte[] EsmV67Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v67.json");

    /// <summary>Creates the canonical v67 model with both membership forms.</summary>
    /// <returns>The model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV67() => query_filter_source.Compile(
        when_filtering_by_child_collection_membership.Source.Replace("FILTER", "matching labels.label contains label\n        filter tag LabelTitle optional matching tags contains tag", StringComparison.Ordinal)).Model;
}
#endif
