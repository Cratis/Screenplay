// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow.when_proposing_records;

public class with_a_duplicate_record : record_workspace
{
    [Fact]
    void should_refuse_without_a_proposal_or_a_source_write()
    {
        var opened = OpenWith(cli_source.Room);

        var response = Propose(opened);

        ShouldRefuse(response, "ScaffoldRefused");
        File.ReadAllText(ApplicationPath).ShouldEqual(cli_source.Room);
    }
}
