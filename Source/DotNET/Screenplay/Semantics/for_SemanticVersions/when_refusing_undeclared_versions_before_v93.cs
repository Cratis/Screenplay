// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticVersions;

public class when_refusing_undeclared_versions_before_v93 : Specification
{
    [Theory]
    [InlineData(88)]
    [InlineData(89)]
    [InlineData(90)]
    [InlineData(91)]
    [InlineData(92)]
    void should_refuse_the_version(uint major)
    {
        LanguageVersion.TryParse($"{major}.0", out _).ShouldBeFalse();
        SemanticVersion.TryParse($"{major}.0", out _).ShouldBeFalse();
        EsmSchemaV93Support.Supports(new(major, 0), new(major, 0)).ShouldBeFalse();
        Catch.Exception(() => EsmSchemaV93Support.EnsureSupported(new(major, 0), new(major, 0))).ShouldBeOfExactType<InvalidSemanticContract>();
    }

    [Fact] void should_admit_the_exact_v93_pair() => EsmSchemaV93Support.Supports(LanguageVersion.V93, SemanticVersion.V93).ShouldBeTrue();
    [Fact] void should_refuse_a_mixed_pair() => EsmSchemaV93Support.Supports(LanguageVersion.V87, SemanticVersion.V93).ShouldBeFalse();
}
