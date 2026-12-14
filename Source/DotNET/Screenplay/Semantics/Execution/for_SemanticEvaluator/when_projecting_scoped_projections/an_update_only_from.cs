// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticEvaluator.when_projecting_scoped_projections;

public class an_update_only_from : given.a_scoped_projection_plan
{
    const string Body = """
        from OrderPlaced key orderId
          label = label
        from OrderShipped key $eventSourceId
          label = carrier
        from OrderCancelled key orderId update only
          label = "cancelled"
        remove with ShippingCleared
          key orderId
        every
          count events
        """;

    void Establish() => Plan(Body);

    [Fact]
    void should_leave_no_row_after_a_miss()
    {
        Project(Cancel(FirstOrder));
        _failure.ShouldBeNull();
        _instances.ShouldBeEmpty();
    }

    [Fact]
    void should_apply_the_mappings_and_every_only_to_the_existing_payload_key_match()
    {
        Project(Ship(FirstOrder), Ship(SecondOrder), Cancel(FirstOrder));
        _failure.ShouldBeNull();
        _instances.Length.ShouldEqual(2);
        Value(FirstOrder, "label").ShouldEqual(Text("cancelled"));
        Value(FirstOrder, "events").ShouldEqual(Number(2));
        Value(SecondOrder, "label").ShouldEqual(Text("shipped"));
        Value(SecondOrder, "events").ShouldEqual(Number(1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_not_backfill_a_row_created_later(bool matchingSourceId)
    {
        Project(Cancel(FirstOrder), Place(matchingSourceId ? Customer : FirstOrder));
        _failure.ShouldBeNull();
        Value(FirstOrder, "label").ShouldEqual(Text("placed"));
        Value(FirstOrder, "events").ShouldEqual(Number(1));
    }

    [Fact]
    void should_discard_an_update_between_removal_and_recreation()
    {
        Project(Ship(FirstOrder), Fact("ShippingCleared", Customer, ("orderId", Text(FirstOrder))), Cancel(FirstOrder), Place(Customer));
        _failure.ShouldBeNull();
        Value(FirstOrder, "label").ShouldEqual(Text("placed"));
        Value(FirstOrder, "events").ShouldEqual(Number(1));
    }

    SemanticFact Cancel(string order) => Fact("OrderCancelled", Customer, ("orderId", Text(order)));

    SemanticFact Ship(string order) => Fact("OrderShipped", order, ("carrier", Text("shipped")));

    SemanticFact Place(string sourceId) => Fact("OrderPlaced", sourceId, ("orderId", Text(FirstOrder)), ("label", Text("placed")));
}
