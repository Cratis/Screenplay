// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Completeness.for_PersonaCompleteness;

public class when_a_gate_joins_an_anonymous_policy : Specification
{
    const string Source = """
        policy Anyone
          require anonymous
        policy Member
          require role "A"
        policy Restricted
          require role "Other"
        persona Person
          policy Member
        module M
          feature F
            slice StateChange S
              command Open
                authorize Anyone and Member
              command Closed
                authorize Anyone and Restricted
        """;

    IEnumerable<Diagnostic> _unreachable;

    void Because()
    {
        CompletenessChecks.TryParse("personas", out var checks).ShouldBeTrue();
        _unreachable = ModelCompleteness.Check(new ScreenplayCompiler().Compile(Source), checks)
            .Where(diagnostic => diagnostic.Code == DiagnosticCodes.GateWithoutPersona);
    }

    [Fact] void should_let_the_other_policy_decide() => _unreachable.Single().Message.ShouldContain("'Closed'");
}
