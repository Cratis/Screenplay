// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Semantics.Serialization.for_CanonicalSemanticModelSerializer;

public class when_a_read_message_selects_v64 : Specification
{
    ExecutableSemanticModel _with;
    ExecutableSemanticModel _without;

    void Because()
    {
        _with = canonical_serialization_golden_vectors.CreateSemanticModelV64();
        _without = canonical_serialization_golden_vectors.CreateSemanticModelV63();
    }

    [Fact] void should_select_v64_only_with_a_message() => (_with.SemanticVersion, _without.SemanticVersion).ShouldEqual((SemanticVersion.V64, SemanticVersion.V63));
    [Fact]
    void should_refuse_to_write_a_message_below_v64() => Assert.Throws<InvalidSemanticContract>(() => SemanticModelSerializer.Serialize(
        ExecutableSemanticModel.Create(LanguageVersion.V63, SemanticVersion.V63, _with.Application, 2026)));
    [Fact] void should_leave_the_previous_golden_unchanged() => SemanticModelSerializer.Serialize(_without).ShouldEqual(canonical_serialization_golden_vectors.EsmV63Bytes);
}
