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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_select_v64_only_with_a_message(bool includeMessage)
    {
        var commandSource = canonical_serialization_golden_vectors.ReadMessageSource[canonical_serialization_golden_vectors.QueryToneSource.Length..];
        var source = "command reads protected\n" + (includeMessage ? commandSource : commandSource.Replace(" message \"No such account\"", "", StringComparison.Ordinal));
        var result = property_order_binding.BindDefault(source);
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        (result.Value!.Model.SemanticVersion == SemanticVersion.V64).ShouldEqual(includeMessage);
    }
    [Fact]
    void should_refuse_to_write_a_message_below_v64() => Assert.Throws<InvalidSemanticContract>(() => SemanticModelSerializer.Serialize(
        ExecutableSemanticModel.Create(LanguageVersion.V63, SemanticVersion.V63, _with.Application, 2026)));
    [Fact] void should_leave_the_previous_golden_unchanged() => SemanticModelSerializer.Serialize(_without).ShouldEqual(canonical_serialization_golden_vectors.EsmV63Bytes);
}
