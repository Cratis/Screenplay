// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow.when_proposing_records;

public class with_a_name_ending_in_y : record_workspace
{
    [Fact]
    void should_preview_the_exact_cli_source_without_writing()
    {
        var opened = OpenWith(WithBooking);
        var proposal = Accepted(Propose(opened, name: "Category", properties: ["label:String"], into: "application.play"));

        Assert.Equal(Encoding.UTF8.GetBytes(WithBooking + "\n" + cli_source.Category), ReviewAfter(proposal));
        File.ReadAllText(ApplicationPath).ShouldEqual(WithBooking);
        Result("discard-proposal", new { proposalId = proposal.GetProperty("proposalId").GetString() }).GetProperty("discarded").GetBoolean().ShouldBeTrue();
    }
}
