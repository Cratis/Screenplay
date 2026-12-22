// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.for_ScreenplayCompiler.when_compiling_anonymous_policies;

public class and_authorize_lines_repeat : given.a_compiler
{
    const string Policies = "policy Anyone\n  require anonymous\npolicy Open\n  require anonymous\npolicy X\n  require role \"X\"\npolicy Y\n  require role \"Y\"\n";
    const string Command = "module M\n  feature F\n    slice StateChange S\n      command C\n        authorize ";

    [Fact]
    void should_join_them_with_and()
    {
        var result = _compiler.Compile(Policies + Command + "Anyone\n        authorize X\n        id String identifier");
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(diagnostic => diagnostic.Message)));
    }

    [Fact]
    void should_refuse_lines_naming_only_anonymous_policies()
    {
        var result = _compiler.Compile(Policies + Command + "Anyone\n        authorize Open\n        id String identifier");
        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.AnonymousPolicyInCompositeGate);
    }
}
