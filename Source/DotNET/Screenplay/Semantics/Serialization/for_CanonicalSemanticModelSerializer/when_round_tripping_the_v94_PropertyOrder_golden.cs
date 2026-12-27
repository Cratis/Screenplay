// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.for_PropertyOrder;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_round_tripping_the_v94_PropertyOrder_golden : Specification
{
    [Fact(Skip = "The v94 golden is generated after v92 and v93 land.")]
    void should_reproduce_and_round_trip_the_published_bytes()
    {
        using var resource = typeof(canonical_serialization_golden_vectors).Assembly
            .GetManifestResourceStream("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v94.json")!;
        using var buffer = new MemoryStream();
        resource.CopyTo(buffer);
        var golden = buffer.ToArray();
        var bound = property_order_source.Compile(property_order_source.Source).Model;
        SemanticModelSerializer.Serialize(bound).ShouldEqual(golden);
        SemanticModelSerializer.Serialize(SemanticModelSerializer.Deserialize(golden)).ShouldEqual(golden);
    }
}
