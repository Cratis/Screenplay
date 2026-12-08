// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpSpecificationExecution;

public class when_a_captured_event_property_has_the_wrong_type : given.a_model
{
    JsonElement _result;

    void Establish() => File.WriteAllText(Path.Combine(RootPath, "application.play"), """
        module Loans
          feature Lending
            slice Translate Imports
              capture Records
                source api
                  api LegacyApi
                  route /records
                key id
                append LoanImported
                  count = $.count
              event LoanImported
                count Int
              specification BadCount
                when capture Records
                  id = "root"
                  count = "not-a-number"
                then LoanImported
                  count = 42
        """);

    void Because() => _result = Call("run-specifications").GetProperty("result").GetProperty("structuredContent").GetProperty("page").GetProperty("items")[0];

    [Fact]
    void should_report_the_property_and_why_it_failed()
    {
        _result.GetProperty("outcome").GetString().ShouldEqual("failed");
        _result.GetProperty("members").EnumerateArray().Single().GetString().ShouldEqual("count");
        var failure = _result.GetProperty("failures")[0].GetString()!;
        failure.ShouldContain("Event property 'count' expects Int");
        failure.ShouldContain("42");
        failure.ShouldContain("'not-a-number'");
    }
}
