---
title: "Scenarios"
description: "Describe an ordered sequence of actions and checkpoints across Screenplay slices. Learn what the authoring preview supports and why it cannot run yet."
---

Use `scenario` to describe behavior that crosses slices, such as placing, paying for, and dispatching an order. Declare it in a `feature`, alongside its slices. A scenario can refer to declarations in other slices using the usual scope and import rules.

**Authoring preview:** The compilers and editors understand this syntax, but a model that contains a scenario cannot be executed or exported as an executable semantic model. The tools refuse the whole model with [`PLAY0268`](diagnostics.md#play0268), naming issue #394. They do not skip scenarios and run the rest.

## Write a scenario

This feature member describes a sequence using commands and events declared in its slices:

```screenplay
scenario OrderToDelivery
  description "An order is placed, paid and dispatched."
  step PlacingTheOrder
    when PlaceOrder orderId = "order-1"
    then OrderPlaced orderId = "order-1"
  step PayingForIt
    when PayOrder orderId = "order-1"
    then OrderPaid orderId = "order-1"
  step DispatchingIt
    when DispatchOrder orderId = "order-1"
    then OrderDispatched orderId = "order-1"
```

A scenario needs at least one `step`. Scenario names are unique within the feature; step names are unique within the scenario. Before the steps, you can give the scenario a `description` and share event, read model, caller, clock, or capture setup with `given`.

Each step may override the shared caller with `given caller` or `given caller as <Persona>`. A step cannot add other setup. Write exactly one `when` action, followed by any `then` checkpoints. A step can run a command, append an event, perform a query, fire a trigger, advance the clock, or deliver a capture record. These use the [specification action and checkpoint syntax](specifications.md#syntax), but scenarios do not accept `parameter` or `case`.

Keep [specifications](specifications.md) for independent checks of one slice. A scenario describes how actions and their resulting state carry across slices; it does not count as a slice specification. Use a [storyline](storylines.md) instead if you only want to name and review a path through the model without actions or checkpoints.
