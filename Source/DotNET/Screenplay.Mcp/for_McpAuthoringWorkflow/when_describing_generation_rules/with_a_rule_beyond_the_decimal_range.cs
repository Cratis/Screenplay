// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow.when_describing_generation_rules;

public class with_a_rule_beyond_the_decimal_range : given.a_generated_concept
{
    const string Reason = "A numeric literal in the concept's rules lies outside the ESM Decimal range (PLAY0268); rule proofs are not established.";
    JsonElement _rule;

    void Establish() => Start("concept Code : String\n  generate pattern \"ORD-#{7}\"\n  validate\n    min 79228162514264337593543950336\n");

    void Because()
    {
        _generation = Result("declaration-details", new { address = "Code", kind = "Concept", view = "summary" }).GetProperty("details").GetProperty("generation");
        _rule = _generation.GetProperty("rules")[0];
    }

    [Fact] void should_leave_the_rule_unproven() => _rule.GetProperty("status").GetString().ShouldEqual("unproven");
    [Fact] void should_explain_the_out_of_range_literal() => _rule.GetProperty("reason").GetString().ShouldEqual(Reason);
    [Fact] void should_not_claim_a_derived_pattern() => _generation.GetProperty("derivedPattern").ValueKind.ShouldEqual(JsonValueKind.Null);
    [Fact] void should_not_invent_a_witness() => _rule.TryGetProperty("witness", out _).ShouldBeFalse();
}
