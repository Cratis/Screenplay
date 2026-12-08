// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpSpecificationExecution;

public class when_a_protected_event_property_has_the_wrong_type : given.a_model
{
    const string InvalidDate = "invalid-import-date";

    JsonElement _response;

    void Establish() => File.WriteAllText(Path.Combine(RootPath, "application.play"), $$"""
        concept BirthDate : Date pii
        module Records
          feature Registration
            slice Translate Imports
              capture Records
                source api
                  api LegacyApi
                  route /records
                key id
                append PersonImported
                  birthDate = $.birthDate
              event PersonImported
                birthDate BirthDate
              specification BadBirthDate
                when capture Records
                  id = "root"
                  birthDate = "{{InvalidDate}}"
                then PersonImported
                  birthDate = "2026-12-31"
        """);

    void Because() => _response = Call("run-specifications", new { verbose = true });

    [Fact]
    void should_identify_the_failed_member_without_returning_its_value()
    {
        var item = _response.GetProperty("result").GetProperty("structuredContent").GetProperty("page").GetProperty("items")[0];
        item.GetProperty("outcome").GetString().ShouldEqual("failed");
        item.GetProperty("members").EnumerateArray().Single().GetString().ShouldEqual("birthDate");
        item.GetProperty("failures")[0].GetString()!.ShouldContain("withheld");
        _response.GetRawText().ShouldNotContain(InvalidDate);
    }
}
