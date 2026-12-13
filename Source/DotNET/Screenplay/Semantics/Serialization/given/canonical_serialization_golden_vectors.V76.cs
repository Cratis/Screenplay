// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_lifecycles.given;

namespace Cratis.Screenplay.Semantics.Serialization.given;

public static partial class canonical_serialization_golden_vectors
{
    /// <summary>Gets the canonical bytes of the v76 workflow identity golden.</summary>
    public static byte[] EsmV76Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v76.json");

    /// <summary>Compiles a workflow covering each v36 node kind, with identities.</summary>
    /// <returns>The current workflow model.</returns>
    public static ExecutableSemanticModel CreateSemanticModelV76()
    {
        var result = property_order_binding.BindDefault(a_lifecycle_source.Source);
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        return result.Value!.Model;
    }
}
#endif
