// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpSemanticDiff;

public class when_comparing_stream_key_schemas : given.a_semantic_comparison
{
    const string Streams = "concept Period : Int\neventsource Account\n  stream Ledger\n    streamId\n      bucket String\n      period Period\n";

    [Theory]
    [InlineData("", "p:")]
    [InlineData("p:", "q:")]
    [InlineData("p:", "")]
    void should_report_stream_prefix_changes_as_contract_breaking(string before, string after)
    {
        static string AppendPrefix(string prefix) => prefix.Length == 0 ? Streams : Streams + $"    prefix \"{prefix}\"\n";

        CompareSnapshots(AppendPrefix(before), AppendPrefix(after));
        Items("members").Single(item => item.GetProperty("kind").GetString() == "EventStream" && item.GetProperty("member").GetString() == "prefix")
            .GetProperty("contractBreaking").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    void should_not_apply_the_stream_key_rule_to_generation_prefixes()
    {
        const string concept = "concept Ref : String\n  generate uuid prefix \"ref_\"\n";
        CompareSnapshots(concept, concept.Replace("ref_", "new_", StringComparison.Ordinal));
        Items("members").Single(item => item.GetProperty("kind").GetString() == "Concept" && item.GetProperty("member").GetString() == "generation")
            .GetProperty("contractBreaking").ValueKind.ShouldEqual(JsonValueKind.Null);
    }

    [Fact]
    void should_report_a_schema_order_change_as_potentially_destructive()
    {
        CompareSnapshots(Streams, Streams.Replace("      bucket String\n      period Period", "      period Period\n      bucket String", StringComparison.Ordinal));
        Items("members").Single(item => item.GetProperty("kind").GetString() == "EventStream" && item.GetProperty("member").GetString() == "streamIdParts")
            .GetProperty("contractBreaking").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    void should_report_a_same_type_part_swap_as_contract_breaking()
    {
        const string source = "eventsource Journey\n  stream Routes\n    streamId\n      origin String\n      destination String\n";
        CompareSnapshots(source, source.Replace("      origin String\n      destination String", "      destination String\n      origin String", StringComparison.Ordinal));
        Items("members").Single(item => item.GetProperty("kind").GetString() == "EventStream" && item.GetProperty("member").GetString() == "streamIdParts")
            .GetProperty("contractBreaking").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    void should_report_a_part_type_change_as_contract_breaking()
    {
        CompareSnapshots(Streams, Streams.Replace("bucket String", "bucket Uuid", StringComparison.Ordinal));
        Items("members").Single(item => item.GetProperty("kind").GetString() == "EventStream" && item.GetProperty("member").GetString() == "streamIdParts")
            .GetProperty("contractBreaking").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    void should_report_an_added_part_as_contract_breaking()
    {
        CompareSnapshots(Streams, Streams + "      region String\n");
        Items("members").Single(item => item.GetProperty("kind").GetString() == "EventStream" && item.GetProperty("member").GetString() == "streamIdParts")
            .GetProperty("contractBreaking").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    void should_not_treat_a_position_preserving_part_rename_as_stored_identity()
    {
        CompareSnapshots(Streams, Streams.Replace("bucket String", "partition String", StringComparison.Ordinal));
        Items("members").Single(item => item.GetProperty("kind").GetString() == "EventStream" && item.GetProperty("member").GetString() == "streamIdParts")
            .GetProperty("contractBreaking").ValueKind.ShouldEqual(JsonValueKind.Null);
    }
}
