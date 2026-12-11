// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticConstraintEnforcement;

public class when_a_publication_would_overlap
{
    const string Start = "2026-10-15T10:00:00.0000000+00:00";
    const string Source = """
        reaction batches atomic
        module Work
          feature Rooms
            slice StateChange Book
              command Book
                bookingId String identifier
                startsAt DateTime
                produces Booked
                  for bookingId
                  startsAt = startsAt
              event Booked
                startsAt DateTime
              constraint NoDoubleBooking
                no overlap startsAt for 30 minutes on Published
            slice Automation Cascade
              event Started
                startsAt DateTime
              reaction BookTwice
                when Started
                  produces Booked
                    for "first"
                    startsAt = startsAt
                  produces Booked
                    for "second"
                    startsAt = startsAt
            slice Translate PublishBooking
              direction outbound
              public event Published
                startsAt DateTime
              projection BookingPublisher => Published
                from Booked
                  startsAt = startsAt
        """;

    [Theory]
    [InlineData("command")]
    [InlineData("append")]
    [InlineData("reaction batch")]
    void should_discard_the_whole_append_when_outbound_facts_overlap(string path)
    {
        var plan = SemanticExecutionPlan.Compile(query_filter_source.Compile(Source).Model).Plan!;
        var evaluator = new SemanticEvaluator();
        var world = SemanticWorld.Create([path == "reaction batch" ? Fact("Started", "trigger") : Fact("Published", "first")], []);
        var result = path switch
        {
            "command" => ExecuteCommand(),
            "append" => SemanticEvaluator.Append(plan, world, Fact("Booked", "second"), [], null),
            _ => FireReaction()
        };

        var rejected = Assert.IsType<SemanticRejected>(result);
        rejected.Category.ShouldEqual(SemanticRejectionCategory.Constraint);
        rejected.Code.ShouldEqual("NoDoubleBooking");
        Assert.Same(world, rejected.World);

        SemanticFact Fact(string name, string destination)
        {
            var @event = plan.Events.Values.Single(candidate => candidate.Name == name);
            var startsAt = new SemanticPropertyValue(@event.Properties.Single().Id, SemanticValue.Text(Start));
            return new(@event.Id, SemanticValue.Text(destination), [startsAt])
            {
                Context = new(new(SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text), SemanticValue.Text(destination)))
            };
        }

        SemanticExecutionResult ExecuteCommand()
        {
            var command = plan.Commands.Values.Single();
            var values = command.Properties.Select(property => new SemanticPropertyValue(property.Id, SemanticValue.Text(property.Name == "bookingId" ? "second" : Start)));
            var request = SemanticExecutionRequest.Create(command.Id, [.. values], []);
            return evaluator.Execute(plan, world, request);
        }

        SemanticExecutionResult? FireReaction()
        {
            var loop = new SemanticReactionLoop(evaluator, plan, world);
            var reaction = plan.Reactions.Single();
            var trigger = world.Facts[0];
            var values = trigger.Values.ToDictionary(value => value.TargetProperty, value => value.Value);
            var failure = loop.Fire(reaction, reaction.Triggers[0], values, SemanticExpressionRootKind.Event, trigger, null);
            Assert.Same(world, loop.World);
            loop.Facts.ShouldBeEmpty();
            return failure;
        }
    }
}
