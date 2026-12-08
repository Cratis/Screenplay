// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow.when_proposing_records;

public class with_explicit_names_and_a_slice_subset : record_workspace
{
    [Fact]
    void should_preview_the_exact_cli_source_without_writing()
    {
        var opened = OpenWith(WithReference);
        var proposal = Accepted(Propose(
            opened,
            name: "Booking",
            properties: ["title:String"],
            slices: ["add", "list", "screen"],
            into: "application.play",
            module: "Reservations",
            feature: "Bookings",
            plural: "Bookings"));

        Assert.Equal(Encoding.UTF8.GetBytes(WithBooking), ReviewAfter(proposal));
        File.ReadAllText(ApplicationPath).ShouldEqual(WithReference);
        Result("discard-proposal", new { proposalId = proposal.GetProperty("proposalId").GetString() }).GetProperty("discarded").GetBoolean().ShouldBeTrue();
    }
}
