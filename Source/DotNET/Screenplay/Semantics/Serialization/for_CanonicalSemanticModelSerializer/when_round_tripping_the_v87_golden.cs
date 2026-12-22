// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_round_tripping_the_v87_golden : Specification
{
    byte[] _bytes;
    ExecutableSemanticModel _model;

    void Because()
    {
        _bytes = canonical_serialization_golden_vectors.EsmV87Bytes;
        _model = SemanticModelSerializer.Deserialize(_bytes);
    }

    [Fact] void should_write_the_frozen_contract() => SemanticModelSerializer.Serialize(canonical_serialization_golden_vectors.CreateSemanticModelV87()).ShouldEqual(_bytes);
    [Fact] void should_round_trip() => SemanticModelSerializer.Serialize(_model).ShouldEqual(_bytes);

    [Fact]
    void should_preserve_the_scalar_and_composite_prefixes() =>
        _model.Application.EventSources.Single().Streams.OrderBy(stream => stream.Name, StringComparer.Ordinal)
            .Select(stream => (stream.Name, stream.StreamIdPrefix)).ShouldEqual([("Notes", "note:"), ("Periods", "period:")]);

    [Fact]
    void should_preserve_v87_bytes_for_readers_that_retain_unknown_members() =>
        UnknownPreservingSemanticModelReader.Read(_bytes, new EsmAdmissionRange(87, 0, 0)).CopyBytes().ShouldEqual(_bytes);
}
