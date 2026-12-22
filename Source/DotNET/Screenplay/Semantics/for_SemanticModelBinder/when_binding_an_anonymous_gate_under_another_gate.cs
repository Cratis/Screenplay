// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_an_anonymous_gate_under_another_gate : given.a_semantic_binder
{
    const string Policies = "policy Anyone\n  require anonymous\npolicy Staff\n  require role \"Staff\"\nmodule M\n  authorize Staff\n  feature F\n";

    [Theory]
    [InlineData("    slice StateChange S\n      command C\n        authorize Anyone\n        id String identifier")]
    [InlineData("    slice StateView S\n      readmodel R\n        id String\n      query Q => R[]\n        authorize Anyone\n        performer\n          file Queries/Q.cs")]
    void should_report_the_enclosed_gate(string slice)
    {
        var result = Bind(Policies + slice);

        result.Success.ShouldBeFalse();
        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.AnonymousPolicyUnderEnclosingGate);
    }
}
