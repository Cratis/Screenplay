// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Parsing.for_AgentsParser;

public class when_refusing_agent_approval
{
    [Theory]
    [InlineData("")]
    [InlineData("  command M.F.S.Release\n    scope write\n    description \"Release\"\n  ")]
    void should_direct_the_author_to_the_command_clause(string enclosingOperation)
    {
        var parsed = new ScreenplayCompiler().Parse("agents\n  tokens personal\n" + enclosingOperation + "  approval by Reviewer\n");
        var diagnostic = parsed.Diagnostics.Single();
        diagnostic.Code.ShouldEqual(DiagnosticCodes.AgentApprovalNotSupported);
        Assert.Contains("'approve by'", diagnostic.Message, StringComparison.Ordinal);
    }
}
