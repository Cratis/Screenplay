// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Semantics.for_SemanticTypedContextCatalog.given;

namespace Cratis.Screenplay.Mcp.for_McpSpecificationExecution;

public class when_a_state_entry_body_is_unevaluated : for_McpConnection.given.a_connection
{
    JsonElement _result;

    void Establish()
    {
        File.WriteAllText(Path.Combine(RootPath, "application.play"), a_state_entry_body_model.Source);
        Initialize();
    }

    void Because() => _result = Call("run-specifications", new { }).GetProperty("result").GetProperty("structuredContent");

    [Fact]
    void should_keep_a_passing_outcome_and_only_emit_unevaluated_for_the_scenario_that_enters_the_state()
    {
        _result.GetProperty("outcome").GetString().ShouldEqual("passed");
        var items = _result.GetProperty("page").GetProperty("items").EnumerateArray().ToArray();
        var entry = items.Single(item => item.GetProperty("address").GetString()!.EndsWith(".PackingEntersPacked", StringComparison.Ordinal));
        var repeated = items.Single(item => item.GetProperty("address").GetString()!.EndsWith(".RepeatedPackingDoesNotReenter", StringComparison.Ordinal));
        entry.GetProperty("outcome").GetString().ShouldEqual("passed");
        // The first event activates the machine in Waiting and then moves it to Packed; both states have a body.
        entry.GetProperty("unevaluated").GetArrayLength().ShouldEqual(2);
        repeated.TryGetProperty("unevaluated", out _).ShouldBeFalse();
    }
}
