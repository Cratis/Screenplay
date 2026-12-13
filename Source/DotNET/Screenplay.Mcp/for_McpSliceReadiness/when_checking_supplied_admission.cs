// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpSliceReadiness;

public class when_checking_supplied_admission : given.a_slice
{
    [Theory]
    [InlineData(null, "pass", "pass")]
    [InlineData(null, "fail", "fail")]
    [InlineData(null, "skipped", "unknown")]
    [InlineData("revision", "pass", "unknown")]
    [InlineData("tool", "pass", "unknown")]
    [InlineData("target", "pass", "unknown")]
    [InlineData("missing tool", "pass", "unknown")]
    [InlineData("missing target", "pass", "unknown")]
    void should_only_accept_matching_evidence(string? mismatch, string status, string expected)
    {
        var revision = Readiness().GetProperty("sourceRevision").GetString();
        var arguments = new Dictionary<string, object?>
        {
            ["scope"] = Address,
            ["includeExecution"] = true,
            ["admission"] = new[]
            {
                new
                {
                    sliceAddress = Address,
                    sourceRevision = mismatch == "revision" ? "stale" : revision,
                    toolVersion = mismatch == "tool" ? "TOOL" : "tool",
                    targetVersion = mismatch == "target" ? "TARGET" : "target",
                    status
                }
            }
        };
        if (mismatch != "missing tool") arguments["expectedToolVersion"] = "tool";
        if (mismatch != "missing target") arguments["expectedTargetVersion"] = "target";

        var report = Readiness(arguments);
        Status(report, "stageAdmission").ShouldEqual(expected);
        Status(report, "specs").ShouldEqual("pass");
    }
}
