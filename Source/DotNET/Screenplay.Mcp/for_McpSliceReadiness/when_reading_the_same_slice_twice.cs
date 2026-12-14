// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpSliceReadiness;

public class when_reading_the_same_slice_twice : given.a_slice
{
    JsonElement _first;
    JsonElement _second;

    void Because()
    {
        _first = Readiness();
        _second = Readiness();
    }

    [Fact] void should_return_identical_output() => _second.GetRawText().ShouldEqual(_first.GetRawText());
    [Fact]
    void should_report_six_separate_verdicts_in_order() => _first.GetProperty("page").GetProperty("items")[0].GetProperty("steps").EnumerateArray()
        .Select(step => (step.GetProperty("step").GetString(), step.GetProperty("status").GetString())).ToArray()
        .ShouldEqual([("authoring", "pass"), ("binds", "pass"), ("obligations", "pass"), ("specs", "unknown"), ("stageAdmission", "unknown"), ("implementations", "unknown")]);
}
