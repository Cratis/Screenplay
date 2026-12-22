// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_a_combined_anonymous_gate : given.a_semantic_binder
{
    [Theory]
    [InlineData("authorize Anyone and Staff")]
    [InlineData("authorize Anyone\n        authorize Staff")]
    void should_refuse_it(string gate)
    {
        var result = Bind($"policy Anyone\n  require anonymous\npolicy Staff\n  require role \"Staff\"\nmodule M\n  feature F\n    slice StateChange S\n      command C\n        {gate}\n        id String identifier");

        result.Success.ShouldBeFalse();
        result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(DiagnosticCodes.InvalidSemanticBinding);
    }
}
