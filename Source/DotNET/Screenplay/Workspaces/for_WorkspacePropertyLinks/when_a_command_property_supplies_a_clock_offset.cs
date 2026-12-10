// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Workspaces.for_WorkspacePropertyLinks;

public class when_a_command_property_supplies_a_clock_offset : given.a_model
{
    [Fact]
    void should_link_the_amount_to_the_command_member()
    {
        var links = Create(Source.Replace("        produces Registered", "        notice Int\n        startsAt DateTime\n        validate\n          require startsAt >= now + notice minutes\n        produces Registered", StringComparison.Ordinal));
        var member = links.Find("Projects.Registration.Register.Register.notice").Single();

        links.Incoming(member).Single(link => link.Reference.Role == "condition").Resolution.ShouldEqual("resolved");
    }
}
