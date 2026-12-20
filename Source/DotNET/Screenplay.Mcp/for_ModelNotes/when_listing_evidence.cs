// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_ModelNotes;

public class when_listing_evidence : given.an_evidence_workspace
{
    JsonElement _coverage;
    JsonElement _gaps;
    Exception? _itemsFailure;

    void Because()
    {
        string[] evidenceIds = ["E-012", "E-044", "E-099"];
        _coverage = Result(Workspaces.ListNotes(Arguments(new { view = "evidence", evidenceIds })));
        _gaps = Result(Workspaces.ListNotes(Arguments(new { view = "evidence-gaps", evidenceIds })));
        _itemsFailure = Catch.Exception(() => Workspaces.ListNotes(Arguments(new { view = "items", evidenceIds })));
    }

    [Fact] void should_list_the_command_evidence() => Items(_coverage).Single(item => Kind(item) == "Command").GetProperty("evidence")
        .EnumerateArray().Select(reference => reference.GetProperty("id").GetString()).ShouldEqual(new[] { "E-012", "E-044" });
    [Fact] void should_list_the_event_as_a_gap() => Items(_gaps).Any(item => Kind(item) == "EventContract").ShouldBeTrue();
    [Fact] void should_list_the_slice_as_a_gap() => Items(_gaps).Any(item => Kind(item) == "Slice").ShouldBeTrue();
    [Fact] void should_not_list_the_command_as_a_gap() => Items(_gaps).Any(item => Kind(item) == "Command").ShouldBeFalse();
    [Fact] void should_report_the_unused_evidence_id() => _gaps.GetProperty("unusedEvidenceIds").EnumerateArray().Select(id => id.GetString()).ShouldEqual(new[] { "E-099" });
    [Fact] void should_refuse_evidence_ids_on_the_items_view() => ((McpFailure)_itemsFailure!).Code.ShouldEqual(-32602);

    static JsonElement.ArrayEnumerator Items(JsonElement result) => result.GetProperty("page").GetProperty("items").EnumerateArray();

    static string? Kind(JsonElement item) => item.GetProperty("address").GetProperty("kind").GetString();
}
