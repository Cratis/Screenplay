// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpLineage;

public class when_tracing_projection_template_sources : given.a_lineage_model
{
    const string Slice = "Contacts.Registration.Browse";

    void Establish() => Write("""
        module Contacts
          feature Registration
            slice StateView Browse
              event Recorded
                firstName String
                lastName String
              readmodel Contact
                label String
                fullName String
                recordedBy String
              projection Contacts => Contact
                from Recorded
                  label = `Contact`
                  fullName = `${firstName} ${lastName}`
                  recordedBy = `Recorded by ${$causedBy.name}`
        """);

    [Fact]
    void should_follow_both_event_property_holes()
    {
        var addresses = Hops(Trace($"{Slice}.Contact.fullName")).Select(hop => Text(hop, "address")).ToArray();
        addresses.ShouldContain($"{Slice}.Recorded.firstName");
        addresses.ShouldContain($"{Slice}.Recorded.lastName");
    }

    [Theory]
    [InlineData("label", "literal")]
    [InlineData("recordedBy", "context")]
    void should_distinguish_literal_text_from_context_holes(string property, string role)
    {
        var hops = Hops(Trace($"{Slice}.Contact.{property}"));
        hops.Select(hop => Text(hop, "role")).ShouldContain(role);
    }
}
