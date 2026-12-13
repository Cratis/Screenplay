// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RehearsalParser;

public class when_rehearsal_access_is_malformed : Specification
{
    const string Source =
        """
        audience Testers

        policy RehearsalUsers
          require authenticated

        policy Developers
          require role "Developer"

        rehearsal Staging
          authorize RehearsalUsers or Developers
          overrides sideways for Testers
          overrides narrow
          available for Testers

        rehearsal Demo
          authorize RehearsalUsers
          authorize Developers
          overrides narrow for Testers
            available for Testers
          overrides widen for Testers
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    // Staging: a combined policy, an unknown permission and an overrides without 'for'. Demo: a second authorize, a line under
    // overrides other than authorize, and a second overrides.
    [Fact] void should_report_each_malformed_line() => _result.Diagnostics.Count(_ => _.Code == DiagnosticCodes.InvalidRehearsalDeclaration).ShouldEqual(6);
    [Fact] void should_keep_the_first_authorize() => ((PolicyReferenceSyntax)_result.Value!.Rehearsals.Last().Authorize!.Requirement).Name.ShouldEqual("RehearsalUsers");
}
