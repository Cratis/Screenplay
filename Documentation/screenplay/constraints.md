---
title: "Screenplay constraints: enforce uniqueness and interval clearance"
description: "Declare Screenplay constraints for unique values, event occurrences and non-overlapping intervals. A violation rejects the command before append."
---

# Constraints

A constraint in Cratis Screenplay protects unique values, event occurrences or time intervals before an event append commits. Chronicle checks uniqueness; the runner checks interval overlap. Use one to stop two invoices claiming the same number, or to prevent a payment attempt from being recorded twice. A violation rejects the command without committing any of its events.

This does not protect the sequence of an order's lifecycle. A [state machine](statemachines.md) observes recorded facts; it does not stop an invalid command. Put state-dependent decisions in command validation or a protected `require` condition, as described [below](#what-cannot-be-said-yet).

Both declarative `unique` forms and `no overlap` describe enforceable rules. A `file` form names a hand-written Chronicle `IConstraint` class, but cannot add an arbitrary append-time rule.

## Syntax

```screenplay
constraint <Name>
  unique <property>[, <property>...] on <EventType>   ← unique property constraint

constraint <Name>
  unique event <EventType>                 ← unique event type constraint

constraint <Name>
  unique <property> on <EventType>
  unique <property> on <OtherEventType>
  released by <ReleaseEventType>           ← repeatable
  ignore casing                            ← property or interval rules only
  message "<text>"

constraint <Name>
  file <Path>                              ← hand-written Chronicle IConstraint
```

A constraint can also have one quoted or fenced-text `description` body line (`PLAY0270`). It records intent and prints before rules or `file`; it supplies no rule and does not count as a file constraint's declarative option. Unlike `message`, it is not a violation response and is not localizable. Markdown `documentation` is not supported here.

| Form | Meaning |
| --- | --- |
| `unique <property>[, <property>...] on <EventType>` | No two event sources may hold the same value (or composite value) for those properties. Repeat the line for other event types that share the claim. |
| `unique event <EventType>` | The event type may occur at most once per event source. |
| `no overlap <start> for <amount-or-property> <unit> on <EventType> [per <properties>]` | No other event source in the same scope may hold an overlapping interval. Use `until <end>` instead of `for …` for an explicit end. |
| `buffer before/after <amount> <unit>` | Keeps other intervals clear of the core. Only for `no overlap`. |
| `released by <EventType>` | Release the claim when this event occurs on the claiming event source. Repeat for independent release events. |
| `ignore casing` | Compare property values without regard to casing (String scope values only for `no overlap`). Not valid for unique events (`PLAY0393`). |
| `message "<text>"` | Use this exact violation message; a `$strings.*` key is kept as written, not resolved. |
| `file <Path>` | Names a hand-written Chronicle `IConstraint` class in a repository-relative file. Chronicle's builder supports only unique property and unique event-type constraints; the parser warns with `PLAY0396`, and the executable semantic model rejects this form (`PLAY0268`). Prefer a declarative `unique` rule. |

## Examples

These two invoice rules guard different outcomes. `UniqueInvoiceNumber` prevents another event source from claiming an invoice number already held elsewhere. `OneRegistrationPerInvoice` prevents the same invoice source from recording a second registration, even if the number changes.

```screenplay
constraint UniqueInvoiceNumber
  unique invoiceNumber on InvoiceRegistered

constraint OneRegistrationPerInvoice
  unique event InvoiceRegistered
```

## What a constraint means

All three declarative forms are part of the executable semantic model. A runtime that admits them must enforce their semantics. Keep the index and composite-value differences described [below](#when-a-constraint-is-violated) in mind when moving between the reference executor and Chronicle.

### The name is the constraint's identity

A constraint's name is what a violation reports and how the constraint is looked up. For a unique property constraint, the name also keys the event store's index. Two consequences follow:

- A name is unique across the whole application, not just its slice. Declaring the same name twice is an error (`PLAY0392`).
- Renaming a unique property constraint starts it from an empty index, so values claimed under the old name are no longer protected by the new one. Interval claims are read from events, not a named index.

### Where it applies

The constraint applies across the event sequence within a namespace, not just the slice that declares it. A unique property claim can therefore conflict with another event source anywhere in that sequence; a unique event rule still checks each source separately. An interval rule may key competition by event properties with `per`, not by stream routing; see [what cannot be said yet](#what-cannot-be-said-yet).

### Unique property values

`unique <property> on <EventType>` means that a value, once an event source holds it, is not available to any other event source.

- **A value belongs to an event source.** The event source that holds a value may append the event with the same value again — re-claiming its own value is never a violation.
- **An event source holds one value per constraint.** When it appends the event with a different value, the new value replaces the old one, and the old value becomes available to others.
- **A null value is skipped.** When all constrained properties have no value, the event is neither checked nor does it claim anything. Two event sources may both leave the property empty.
- **Composite keys preserve property order.** `unique year, code on InvoiceRegistered` compares the combination, not either value alone.
- **Values are compared exactly,** including their casing, unless you declare `ignore casing`.

The property must be one the event declares directly (`PLAY0391`), and the event must be one the application declares (`PLAY0390`). A nested path such as `address.street` is not supported yet.

### Unique events

`unique event <EventType>` means an event source may have the event at most once. A second occurrence for the same event source is a violation; the same event for a different event source is not. Several `unique event` lines under one name are mutually exclusive: once any listed event occurs, another listed event violates the rule until a `released by` event ends the cycle. Do not mix event and property rules under one name.

## Intervals that must not overlap

```screenplay
constraint NoDoubleBooking
  no overlap startsAt for lengthMinutes minutes on BookingMade per resourceId
  no overlap startsAt until endsAt on BookingMoved per resourceId
  buffer before 10 minutes
  buffer after 15 minutes
  released by BookingCancelled
  message "The resource is already booked at that time"
```

Each booking must be its own event source; key the scope with `per resourceId`. Routing events to the resource instead means bookings replace each other instead of competing (`PLAY1212`). The newest target event replaces a source's previous claim, even when it changes resource. Cancellation releases the claim. Without `per`, every target in the event sequence competes. Use the resource, not the resource and a day: a booking can cross midnight. Target rules under one name must agree on the interval and scope types.

Intervals are half-open: an interval ending at 10:30 does not overlap one starting at 10:30. A buffer keeps the other interval's **core** out; buffers may overlap each other. With 10 minutes before and 15 minutes after, the required gap is `max(10, 15) = 15 minutes`: if a booking ends at 10:30, the next may start at 10:45, but not 10:44.

Start and `until` properties must be required scalar Dates or DateTimes (including concepts), of the same primitive type. A `for` length is a positive integer literal or a required `Int` property. Use minutes, hours or days; Dates only take days. DateTimes compare as UTC instants at tick precision; a day is 24 hours. There is no clock or calendar, and past claims remain until released, replaced or emptied, as described below. Scope keys are required direct scalar properties. Values needed for the check that are invalid or absent from the event, inverted or zero-length intervals and arithmetic overflow reject as `Contract` rather than being skipped.

An event that is already recorded claims no period when its start or end is empty: null, an empty text or the date `0001-01-01` (midnight UTC for a DateTime). The same applies when its length has a `pii` type and is null or zero. A booking that has lost one of these values no longer blocks the time it held, and that time can be booked again. An absent or unreadable value still rejects, even when another value is empty. A recorded zero length of any other type still rejects, and so does a new event with empty dates or a zero length. Guard business inputs such as length with validation.

The reference evaluator supports this form in ESM v73. Chronicle has no append-time interval check. A runner reads claims and appends with a concurrency scope over the target and release event types, using the last observed sequence number. It must re-decide or refuse as `Concurrency` on conflict. This serializes writers of those types unless routing supports narrowing to one stream per scope. Hosts that do not implement this must refuse the model and must not count its sandbox specs as passes.

## When a constraint is violated

Handle a constraint violation as a business rejection. One violating event rejects the whole command, so none of that command's events are committed. The rejection identifies the constraint and the kind of rule that failed:

| Form | Message |
| --- | --- |
| `unique <property> on <EventType>` | `Constraint '<Name>' is violated: another event source already holds the constrained value.` |
| `no overlap … on <EventType>` | `Constraint '<Name>' is violated: another event source already holds an overlapping interval.` |
| `unique event <EventType>` | `Constraint '<Name>' is violated: the event source already has the constrained event.` |

The reference executor compares composite constraint values component-wise; Chronicle currently joins components with `-` before hashing, so values containing `-` can collide there until [Cratis/Chronicle#4131](https://github.com/Cratis/Chronicle/issues/4131) is fixed.

The default message never contains the value that collided. A value can be personal data, and a rejection travels further than the event store does. If you declare `message`, its text is returned instead; do not include a sensitive value in that text.

A constraint is checked against what the command would append, together with everything already in the event sequence — including events the same command appends before the one being checked. The reference executor also checks `no overlap` on outbound publications before committing a command, `when append` step, or reaction batch. Publications follow the primary events in the same append.

### Specifying a violation

A specification's `given` events belong to the event source the command runs against unless a `for` names another, so a specification can pin a violation of a unique event constraint with `then error`:

```screenplay
module Billing
  feature Payments
    slice StateChange RecordPayment
      command RecordPayment
        paymentId Uuid identifier
        produces PaymentRecorded
          for paymentId
          paymentId = paymentId

      event PaymentRecorded
        paymentId Uuid

      constraint OnePaymentPerAttempt
        unique event PaymentRecorded

      specification RecordingAPaymentTwice
        given PaymentRecorded
          paymentId = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
        when RecordPayment
          paymentId = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
        then error "Constraint 'OnePaymentPerAttempt' is violated: the event source already has the constrained event."
```

A `given` event can also name another event source with `for`, so a specification can show a unique property constraint rejecting the same value on a second event source:

```screenplay
module Accounts
  feature Registration
    slice StateChange ClaimEmail
      command ClaimEmail
        accountId Uuid identifier
        email String
        produces EmailClaimed
          for accountId
          email = email

      event EmailClaimed
        email String

      constraint OneAccountPerEmail
        unique email on EmailClaimed

      specification ClaimingAnEmailTwice
        given EmailClaimed
          for "11111111-1111-1111-1111-111111111111"
          email = "ada@example.com"
        when ClaimEmail
          for "22222222-2222-2222-2222-222222222222"
          accountId = "22222222-2222-2222-2222-222222222222"
          email = "ada@example.com"
        then error
```

The `given` claims the email on the first event source; the command then tries the same email on the second and is refused. A `for` assertion selects ESM v2; see [specifications](specifications.md). A `unique event` constraint is scoped to one event source, so two different event sources never collide on it.

## What cannot be said yet

Chronicle can enforce more than the language can declare. The language cannot yet express **narrower stream scope**: limiting a constraint to an event source type, an event stream type or an event stream. The default remains the event sequence within a namespace.

A `file <Path>` constraint names a hand-written Chronicle `IConstraint` class, not a general C# predicate. The Chronicle builder can only declare unique property or unique event-type constraints. Keep existing files parseable, but new declarations should use `unique` so they are portable (`PLAY0396`). The executable semantic model rejects `file` constraints (`PLAY0268`) rather than silently treating them as enforceable rules.

A state-transition rule is not uniqueness. Express it with command validation or a `require` condition over command properties. Conditions over read-model state require application-root `command reads protected` and an admitted view/key shape; see [protected command reads](commands.md#what-reads-guarantees). A `file` constraint is not a substitute for a protected read.

## Guidance

Place the constraint in the `StateChange` slice whose events it guards, and choose its name as carefully as an event name. For uniqueness, renaming starts a new, empty index rather than migrating the existing claims.

Chronicle checks uniqueness before the append commits, but updates the index used by later checks after the commit. Index update failures are logged, not rolled back ([Cratis/Chronicle#4123](https://github.com/Cratis/Chronicle/issues/4123)); this is not an atomic index-and-append guarantee.

Once the rule is declared, add a [specification](specifications.md) for both an accepted claim and a collision. If a reaction invokes the command, [refusal branches](reactions.md#refusal-branches) let it describe how to handle the rejection.
