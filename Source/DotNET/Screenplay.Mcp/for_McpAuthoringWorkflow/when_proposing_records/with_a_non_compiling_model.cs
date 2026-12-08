// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow.when_proposing_records;

public class with_a_non_compiling_model : record_workspace
{
    [Fact]
    void should_refuse_without_a_proposal_or_a_source_write()
    {
        var opened = OpenWith("unexpected source");

        var response = Propose(opened);

        ShouldRefuse(response, "ModelDoesNotCompile");
        File.ReadAllText(ApplicationPath).ShouldEqual("unexpected source");
    }
}
