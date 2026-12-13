// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RehearsalParser;

public class when_rehearsal_access_names_policies_it_cannot_use : Specification
{
    const string Source =
        """
        audience Testers

        policy OwnsAsset
          asset String
          require authenticated

        rehearsal Staging
          authorize Missing
          overrides narrow for Testers
            authorize AlsoMissing

        rehearsal Demo
          authorize OwnsAsset
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact] void should_report_every_undeclared_policy() => _result.Diagnostics.Count(_ => _.Code == DiagnosticCodes.UnknownRehearsalPolicy && _.Severity == DiagnosticSeverity.Error).ShouldEqual(2);
    [Fact] void should_report_the_policy_that_needs_a_command_or_query() => _result.Diagnostics.Count(_ => _.Code == DiagnosticCodes.RehearsalPolicyRequiresArtifact).ShouldEqual(1);
}
