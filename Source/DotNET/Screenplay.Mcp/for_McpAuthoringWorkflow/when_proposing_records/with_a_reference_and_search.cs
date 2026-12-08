// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow.when_proposing_records;

public class with_a_reference_and_search : record_workspace
{
    [Fact]
    void should_preview_the_exact_cli_source_without_writing()
    {
        var opened = OpenWith(cli_source.RoomType);
        var proposal = Accepted(Propose(
            opened,
            properties: ["name:String", "capacity:Int", "price:Decimal", "active:Bool", "day:Date", "stamp:DateTime", "other:Uuid"],
            references: ["RoomType"],
            search: ["name", "roomTypeId"],
            into: "application.play"));

        Assert.Equal(Encoding.UTF8.GetBytes(WithReference), ReviewAfter(proposal));
        File.ReadAllText(ApplicationPath).ShouldEqual(cli_source.RoomType);
        VerifyApplied(opened, proposal, WithReference);
    }
}
