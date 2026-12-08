// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow.when_proposing_records;

public class with_an_optional_property : record_workspace
{
    [Fact]
    void should_refuse_without_a_proposal_or_a_source_write()
    {
        var opened = OpenWith(null);

        var response = Propose(opened, properties: ["name:String?"]);

        ShouldRefuse(response, "InvalidRequest");
        File.Exists(ApplicationPath).ShouldBeFalse();
    }
}
