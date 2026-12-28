// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_a_time_of_day;

public class in_mappings_and_graph_specifications : for_SemanticModelBinder.given.a_semantic_binder
{
    const string Command = """
        module Booking
          feature Rooms
            slice StateChange Opening
              command Open
                id String identifier
                produces Opened
                  for id
                  opensAt = "{0}"
              event Opened
                opensAt Time
        """;

    const string Reaction = """
        module Booking
          feature Rooms
            slice Automation Opening
              reaction Opener
                every 1 hour
                  produces Opened
                    for "rooms"
                    opensAt = "{0}"
              event Opened
                opensAt Time
        """;

    const string Capture = """
        module Booking
          feature Rooms
            slice Translate Legacy
              capture LegacyRooms
                source api
                  api LegacyRoomsApi
                key id
                append Opened
                  opensAt = "{0}"
              event Opened
                opensAt Time
        """;

    const string GraphSpecification = """
        command reads protected
        module Booking
          feature Rooms
            slice StateView Overview
              event RoomAdded
              graph Rooms
                node Room
                  roomId Uuid key
                  opensAt Time optional
              projection BuildRooms => graph Rooms
                node Room
                  from RoomAdded key $eventSourceId
                    roomId = $eventSourceId
              specification Opening
                when append RoomAdded
                  for "6fa459ea-ee8a-4ca4-894e-db77e160355e"
                then graph Rooms
                  has node Room "6fa459ea-ee8a-4ca4-894e-db77e160355e"
                    opensAt = "{0}"
        """;

    public static TheoryData<string> Positions => new() { Command, Reaction, Capture, GraphSpecification };

    static string Source(string template, string literal) => template.Replace("{0}", literal, StringComparison.Ordinal);

    [Theory]
    [MemberData(nameof(Positions))]
    public void should_bind_the_canonical_spelling(string template)
    {
        var model = Bind(Source(template, "08:30")).Value!.Model;

        var text = System.Text.Encoding.UTF8.GetString(Serialization.SemanticModelCanonicalJson.Serialize(model));

        text.ShouldContain("08:30:00.0000000");
    }

    [Theory]
    [MemberData(nameof(Positions))]
    public void should_refuse_what_is_not_a_time_of_day(string template) => Bind(Source(template, "24:00")).Success.ShouldBeFalse();
}
