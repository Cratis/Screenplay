// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.for_ScreenplayCompiler.when_compiling_anonymous_policies;

public class and_a_combined_gate_leaves_no_policy_to_decide : given.a_compiler
{
    const string Policies = "policy Anyone\n  require anonymous\npolicy Open\n  require anonymous\npolicy X\n  require role \"X\"\npolicy Y\n  require role \"Y\"\n";
    const string Command = "module M\n  feature F\n    slice StateChange S\n      command C\n        authorize ";

    [Theory]
    [InlineData("Anyone or X")]
    [InlineData("Anyone and Open")]
    [InlineData("Anyone and Anyone")]
    [InlineData("Anyone and (Anyone or X)")]
    [InlineData("X and (Anyone or Y)")]
    [InlineData("(Anyone and X) or Y")]
    void should_refuse_the_gate(string gate)
    {
        var result = _compiler.Compile(Policies + Command + gate + "\n        id String identifier");
        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.AnonymousPolicyInCompositeGate);
    }
}
