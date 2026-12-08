// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow.when_proposing_records;

public class with_an_empty_workspace : record_workspace
{
    [Fact]
    void should_preview_the_exact_cli_source_without_writing()
    {
        var opened = OpenWith(null);
        var proposal = Accepted(Propose(opened));

        Assert.Equal(Encoding.UTF8.GetBytes(cli_source.Room), ReviewAfter(proposal));
        File.Exists(ApplicationPath).ShouldBeFalse();
        VerifyApplied(opened, proposal, cli_source.Room);
    }
}
