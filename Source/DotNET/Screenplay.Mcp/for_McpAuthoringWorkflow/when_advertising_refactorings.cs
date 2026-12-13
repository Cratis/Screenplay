// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow;

public class when_advertising_refactorings : given.an_authoring_connection
{
    JsonElement _capabilities;

    void Establish() => Initialize();
    void Because() => _capabilities = Result("repair-capabilities");

    [Fact] void should_keep_the_version_one_capabilities_contract() => _capabilities.GetProperty("schemaVersion").GetInt32().ShouldEqual(1);

    [Fact]
    void should_advertise_unpinned_inline_event_extraction_with_required_canonical_formatting()
    {
        var extraction = _capabilities.GetProperty("refactorings").EnumerateArray().Single(item => item.GetProperty("tool").GetString() == "propose-extract-inline-event");
        (extraction.GetProperty("subjectKind").GetString(), extraction.GetProperty("requiredFormatting").GetString(), extraction.GetProperty("pinRepairEvidence").GetBoolean())
            .ShouldEqual(("inline-event", "CanonicalizeTouchedDocuments", false));
    }

    [Fact]
    void should_advertise_unpinned_non_event_rename_with_trivia_preservation()
    {
        var rename = _capabilities.GetProperty("refactorings").EnumerateArray().Single(item => item.GetProperty("tool").GetString() == "propose-rename");
        (rename.GetProperty("subjectKind").GetString(), rename.GetProperty("requiredFormatting").GetString(), rename.GetProperty("pinRepairEvidence").GetBoolean())
            .ShouldEqual(("non-event-declaration", "PreserveTrivia", false));
    }
}
