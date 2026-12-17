// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_refusing_command_approval : given.a_semantic_binder
{
    [Theory]
    [InlineData("Reviewers")]
    [InlineData("identifier")]
    void should_refuse_a_role_approval_instead_of_lowering_only_the_authorization(string approver)
    {
        var source = $$"""
            concept by : String
            policy Reviewers
              require role "reviewer"
            policy identifier
              require role "approver"
            module Ledger
              feature Settlements
                slice StateChange Releases
                  command Release
                    identifier String
                    authorize Reviewers
                    approve by {{approver}}
                    produces event Released
            """;
        new ScreenplayCompiler().Compile(source).Success.ShouldBeTrue();
        var result = Bind(source);
        result.Success.ShouldBeFalse();
        result.Value.ShouldBeNull();
        var diagnostic = result.Diagnostics.Single();
        diagnostic.Code.ShouldEqual(DiagnosticCodes.CommandApprovalNotAdmitted);
        diagnostic.Location.Line.ShouldEqual(12);
    }
}
