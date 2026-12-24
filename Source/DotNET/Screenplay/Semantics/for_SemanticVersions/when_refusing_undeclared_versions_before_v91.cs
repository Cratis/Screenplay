// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticVersions;

public class when_refusing_undeclared_versions_before_v91 : Specification
{
    [Theory]
    [InlineData(89)]
    [InlineData(90)]
    void should_refuse_the_version(uint major)
    {
        LanguageVersion.TryParse($"{major}.0", out _).ShouldBeFalse();
        SemanticVersion.TryParse($"{major}.0", out _).ShouldBeFalse();
        EsmSchemaV91Support.Supports(new(major, 0), new(major, 0)).ShouldBeFalse();
        Catch.Exception(() => EsmSchemaV91Support.EnsureSupported(new(major, 0), new(major, 0))).ShouldBeOfExactType<InvalidSemanticContract>();
    }

    [Fact] void should_admit_the_exact_v91_pair() => EsmSchemaV91Support.Supports(LanguageVersion.V91, SemanticVersion.V91).ShouldBeTrue();
    [Fact] void should_refuse_a_mixed_pair() => EsmSchemaV91Support.Supports(LanguageVersion.V88, SemanticVersion.V91).ShouldBeFalse();
}
