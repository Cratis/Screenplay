// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticVersions;

public class when_refusing_undeclared_versions_before_v90 : Specification
{
    [Theory]
    [InlineData(89)]
    void should_refuse_the_version(uint major)
    {
        LanguageVersion.TryParse($"{major}.0", out _).ShouldBeFalse();
        SemanticVersion.TryParse($"{major}.0", out _).ShouldBeFalse();
        EsmSchemaV90Support.Supports(new(major, 0), new(major, 0)).ShouldBeFalse();
        Catch.Exception(() => EsmSchemaV90Support.EnsureSupported(new(major, 0), new(major, 0))).ShouldBeOfExactType<InvalidSemanticContract>();
    }

    [Fact] void should_admit_the_exact_v90_pair() => EsmSchemaV90Support.Supports(LanguageVersion.V90, SemanticVersion.V90).ShouldBeTrue();
    [Fact] void should_refuse_a_mixed_pair() => EsmSchemaV90Support.Supports(LanguageVersion.V88, SemanticVersion.V90).ShouldBeFalse();
}
