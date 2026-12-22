// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.for_ScreenplayCompiler.when_compiling_anonymous_policies;

public class and_another_gate_encloses_a_combined_gate : given.a_compiler
{
    const string Policies = "policy Anyone\n  require anonymous\npolicy X\n  require role \"X\"\npolicy Y\n  require role \"Y\"\n";

    [Theory]
    [InlineData("X", "Anyone and Y")]
    [InlineData("Anyone", "Anyone and X")]
    void should_refuse_the_enclosed_gate(string module, string command)
    {
        var result = _compiler.Compile($"{Policies}module M\n  authorize {module}\n  feature F\n    slice StateChange S\n      command C\n        authorize {command}\n        id String identifier");
        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.AnonymousPolicyUnderEnclosingGate);
    }
}
