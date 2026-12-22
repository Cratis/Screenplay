// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Syntax.Serialization.for_SyntaxJson;

public class when_round_tripping_unmatched_join_fallback : Specification
{
    readonly AllSyntax _all = new([], AutoMapMode.Inherit, SourceLocation.Start);

    [Fact]
    void should_omit_false_from_legacy_json() => SyntaxJson.Serialize(_all).TryGetProperty("includeUnmatchedJoins", out _).ShouldBeFalse();

    [Fact]
    void should_default_missing_to_false() => ((AllSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(_all))).IncludeUnmatchedJoins.ShouldBeFalse();

    [Fact]
    void should_preserve_true() => ((AllSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(_all with { IncludeUnmatchedJoins = true }))).IncludeUnmatchedJoins.ShouldBeTrue();
}
