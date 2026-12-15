// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_round_tripping_the_v84_golden : Specification
{
    byte[] _bytes;
    ExecutableSemanticModel _model;

    void Because()
    {
        _bytes = canonical_serialization_golden_vectors.EsmV84Bytes;
        _model = SemanticModelSerializer.Deserialize(_bytes);
    }

    [Fact] void should_write_the_frozen_contract() => SemanticModelSerializer.Serialize(canonical_serialization_golden_vectors.CreateSemanticModelV84()).ShouldEqual(_bytes);
    [Fact] void should_round_trip() => SemanticModelSerializer.Serialize(_model).ShouldEqual(_bytes);

    [Fact]
    void should_preserve_v84_bytes_for_readers_that_retain_unknown_members() =>
        UnknownPreservingSemanticModelReader.Read(_bytes, new EsmAdmissionRange(84, 0, 0)).CopyBytes().ShouldEqual(_bytes);

    [Fact] void should_keep_the_v83_bytes_unchanged() => SemanticModelSerializer.Serialize(canonical_serialization_golden_vectors.CreateSemanticModelV83()).ShouldEqual(canonical_serialization_golden_vectors.EsmV83Bytes);
}
