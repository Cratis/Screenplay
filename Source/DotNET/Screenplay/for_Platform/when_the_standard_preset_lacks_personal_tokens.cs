// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.for_Platform;

public class when_the_standard_preset_lacks_personal_tokens : given.a_platform_model
{
    [Theory]
    [InlineData("", null, 0)]
    [InlineData("\nagents", DiagnosticCodes.AgentTokensMissing, 3)]
    [InlineData("\nagents\n  tokens oauth", DiagnosticCodes.UnsupportedAgentTokenKind, 4)]
    void should_refuse_the_preset_without_suppressing_agent_diagnostics(string block, string? agentCode, int agentLine)
    {
        var result = Compiler.Compile(Standard + "\nimport \"other.play\"" + block);
        var errors = result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        var expected = (Code: DiagnosticCodes.PlatformRequiresPersonalAgentTokens, Line: 1);
        if (agentCode is null)
        {
            Compiler.Compile(Standard).Diagnostics.Single().Code.ShouldEqual(expected.Code);
            errors.ShouldBeEmpty();
        }
        else
        {
            errors.Select(diagnostic => (diagnostic.Code, diagnostic.Location.Line)).ShouldEqual([(Code: agentCode, Line: agentLine), expected]);
        }
    }
}
