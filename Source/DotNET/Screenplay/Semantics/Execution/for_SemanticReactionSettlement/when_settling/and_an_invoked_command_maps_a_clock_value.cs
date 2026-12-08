// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticReactionSettlement.when_settling;

public class and_an_invoked_command_maps_a_clock_value : given.a_settlement
{
    void Establish()
    {
        Compile(
            """
            module M
              feature F
                slice Automation Work
                  event Started
                  event Scheduled
                    dueDate Date
                  command Schedule
                    item String identifier
                    calendar "UTC"
                    produces Scheduled
                      for item
                      dueDate = today + 14 days
                  reaction ScheduleOnStart
                    when Started
                      invokes Schedule
                        item = "one"
            """);
        _input = new(EventId("Started"), SemanticValue.Text("one"), [])
        {
            Occurred = new DateTimeOffset(2026, 9, 30, 9, 0, 0, TimeSpan.Zero)
        };
        _world = SemanticWorld.Create([_input], []);
    }

    void Because() => _result = _settlement.Settle(_plan, _world, [_input], _occurred);

    [Fact]
    void should_map_the_due_date_from_the_triggering_event_instead_of_the_settlement_clock()
    {
        var scheduled = Assert.Single(Assert.IsType<SemanticAccepted>(_result).Facts);
        scheduled.Values.Single().Value.ShouldEqual(SemanticValue.Text("2026-10-14"));
    }
}
