// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.for_ScreenplayCompiler.when_compiling_anonymous_policies;

public class and_anonymous_is_joined_with_and : given.a_compiler
{
    const string Policies = "policy Anyone\n  require anonymous\npolicy Open\n  require anonymous\npolicy X\n  require role \"X\"\npolicy Y\n  require role \"Y\"\n";
    const string Command = "module M\n  feature F\n    slice StateChange S\n      command C\n        authorize ";

    [Theory]
    [InlineData("Anyone and X")]
    [InlineData("X and Anyone")]
    [InlineData("Anyone and X and Y")]
    [InlineData("Anyone and (X or Y)")]
    [InlineData("Anyone and Open and X")]
    [InlineData("Anyone and X and X")]
    [InlineData("Anyone X")]
    void should_accept_the_gate(string gate)
    {
        var result = _compiler.Compile(Policies + Command + gate + "\n        id String identifier");
        result.Success.ShouldBeTrue();
    }

    [Fact]
    void should_leave_an_unknown_policy_to_be_reported_as_unknown()
    {
        var result = _compiler.Compile(Policies + Command + "Anyone and Missing\n        id String identifier");
        var codes = result.Diagnostics.Select(diagnostic => diagnostic.Code).ToArray();
        codes.ShouldContain(DiagnosticCodes.UnknownPolicy);
        codes.ShouldNotContain(DiagnosticCodes.AnonymousPolicyInCompositeGate);
    }
}
