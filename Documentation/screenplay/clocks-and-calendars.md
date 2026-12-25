---
title: "Cratis Screenplay clocks and calendars: today, now and time zones"
description: "How a Screenplay model reads the clock with today, now and date of, which time zone decides the date, where clock operands are allowed, and how a specification fixes the clock and the zone."
---

# Clocks and calendars

A Screenplay model can compare a value with the current date or instant, map either into an event, or keep only the rows that are overdue. This page covers the operands (`today`, `now`, `date of`), the zone that decides which date `today` is, and the specification givens that make a scenario repeatable.

The rules come from decisions [0106](https://github.com/Cratis/Screenplay/blob/main/decisions/0106-the-application-calendar-and-clock-operands.md), [0107](https://github.com/Cratis/Screenplay/blob/main/decisions/0107-admit-today-and-now-in-command-conditions.md), [0108](https://github.com/Cratis/Screenplay/blob/main/decisions/0108-admit-query-where-predicates-with-clock-operands.md), [0109](https://github.com/Cratis/Screenplay/blob/main/decisions/0109-live-answers-follow-the-clock.md), [0174](https://github.com/Cratis/Screenplay/blob/main/decisions/0174-a-clock-expression-is-a-produces-mapping-source.md), [0185](https://github.com/Cratis/Screenplay/blob/main/decisions/0185-clock-value-offsets-and-condition-arithmetic.md) and [0187](https://github.com/Cratis/Screenplay/blob/main/decisions/0187-query-calendars.md). The syntax is in the [grammar](grammar.md).

## At a glance

| You write | Meaning |
| --- | --- |
| `today` | A `Date`: the local date of the evaluation instant in the effective zone |
| `now` | A `DateTime`: the evaluation instant. It does not depend on any zone |
| `today + 14 days`, `today - 7 days` | Calendar arithmetic on a `Date`. Whole days only |
| `now + 2 hours`, `now - 30 minutes`, `now + 1 days` | Elapsed time on an instant. A day is 24 hours |
| `date of now` | The `Date` of the instant in the effective zone |
| `time zone "Europe/Oslo"` | Application-wide zone, at the top of the model |
| `calendar "Europe/Oslo"` | Zone for one command or query |
| `calendar from $context.timeZone` | Zone the host supplies for the caller |
| `given clock "..."`, `given time zone "..."` | Fix the instant and the zone in a specification |

`today - 7 days` and `now - 7 days` differ on purpose. The first is seven calendar days earlier. The second is 168 elapsed hours earlier.

A bare `today` or `now` is an ordinary path when a property has that name, so a property called `today` still works.

## The receipt-instant rule

The server reads the clock once per evaluation. Nothing reads it again while the command runs, so every clock operand in the command sees the same instant.

- A command received from a client uses the instant the server received it.
- A command invoked by a reaction uses the instant of the occurrence that triggered the reaction: the event's occurred time, the scheduled time of a clock trigger, or the received time of an application trigger.
- A redelivered reaction reuses that instant. The zone is resolved again on redelivery, so a changed zone can change the answer.
- The same instant is `$context.occurred`, and an event keeps the computed value as a fact.
- A client never evaluates a clock operand. Client-side validators leave out any rule that contains one, and the server stays authoritative.
- A snapshot query evaluates once per call at one captured instant. An observable query uses one instant per evaluation and re-evaluates on data changes and when the local date changes.

## Where clock operands are allowed

| Position | Allowed | Notes |
| --- | --- | --- |
| Command `require` and `produces when` | Yes | Either side may be a clock operand. ESM v37 |
| Right side of a command `validate` comparison rule on a `Date` or `DateTime` property | Yes | `dueDate >= today`. ESM v37 |
| Command `produces` mapping to an event property | Yes | Literal offsets only. Needs no command input. ESM v62 |
| Offset amount from a command property | Yes | `now + minimumNotice minutes`. `require` and comparison rules only. ESM v69 |
| Query fixed `filter` and `tone` cases | Yes | See [Queries](#queries) for what each admits |
| Concept rules, reaction `where`, screens, query keys, read paths | No | `PLAY0268` |
| A clock compared with another clock | No | `PLAY0268`. Compare against a command property |
| `today` offset in hours or minutes | No | `PLAY0268`. Use `now` |
| Optional operands in `require` or `produces when` | No | Declare the property required |
| Any position with a [`Time`](concepts.md#time-of-day) operand or target | No | `PLAY0268`; `PLAY1181` for a clock mapping. There is no `time of now` |

A clock is compared with a required scalar command property of the same primitive. `today` and `date of ...` are `Date`, and `now` is `DateTime`. There is no implicit conversion in either direction: to compare a `DateTime` property with a day, write `date of`.

In a validation rule, an absent value passes every rule except `not empty`, so `dueDate >= today` does not reject a missing `dueDate`.

### In a command condition

```screenplay
command Reserve
  id String identifier
  startsAt DateTime
  arriveBy Date
  validate
    arriveBy >= today
    require startsAt >= now + 30 minutes
      message "Book at least 30 minutes ahead"
    require arriveBy >= date of now
      message "Arrive today or later"
  produces Reserved
    for id
    startsAt = startsAt
event Reserved
  startsAt DateTime
```

### As an event value

A `produces` mapping can read a clock operand directly. The value is computed from the command's receipt instant and calendar, and the event keeps it. `today` and `date of now` need a `Date` event property. `now` needs a `DateTime` property. A mismatch reports `PLAY1181`.

```screenplay
command BorrowBook
  loanId String identifier
  bookId String
  produces BookBorrowed
    for loanId
    bookId = bookId
    dueDate = today + 14 days
    borrowedAt = $context.occurred
    reminderAt = now + 2 hours
event BookBorrowed
  bookId String
  dueDate Date
  borrowedAt DateTime
  reminderAt DateTime
```

The [clock mapping fixture](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/fixtures/clock-mapping.play) is the executable version, with the specification that pins `given clock`.

### Amounts from a property

From ESM v69 the amount in an offset can be a required scalar `Int` or `Decimal` command property: `now + minimumNotice minutes` or `today - graceDays days`. The sign is in the expression. A missing, null, negative or out-of-range amount rejects the command with a Contract failure. A protected read value, such as `Terms.noticeHours`, is allowed only in `require`. Event mappings and query tones take literal amounts only. See [commands](commands.md#calendar-and-clock-operands) for the full rules.

## Which zone decides `today`

`today` and `date of` need a zone. `now` does not. The server resolves the zone and never takes it from the browser, the caller's locale or a request value.

| Source | Where it is written |
| --- | --- |
| Command or query calendar | `calendar "Europe/Oslo"` or `calendar from $context.timeZone` inside the command or query |
| Application time zone | `time zone "Europe/Oslo"` before the `module` declarations |
| UTC | Nothing declared. Never the machine's zone |

Zone ids are exact-case IANA ids, checked at compile time against an embedded registry, so every machine agrees. There is no fallback to UTC for an unknown id.

`calendar from $context.<member>` reads a zone the host supplies and trusts. The member is the built-in `timeZone`, or a member declared as `time zone` in the application `context` block (see [context](context.md)). A request value is never a source. If the host supplies no valid value at run time, the command or query rejects with a Contract failure instead of falling back.

### Precedence

At run time the first source that applies wins:

1. The command's or query's own `calendar`
2. The deployment-configured application zone, only when the application declared `time zone configurable default "..."`
3. The declared application `time zone`
4. UTC

In a specification the same order applies, with one change: deployment configuration never affects a specification, and `given time zone` takes the place of the application zone.

| `time zone` | `calendar` | `given time zone` | Zone a specification uses |
| --- | --- | --- | --- |
| none | none | none | UTC |
| `"Pacific/Auckland"` | none | none | `Pacific/Auckland` |
| `"Pacific/Auckland"` | none | `"America/Los_Angeles"` | `America/Los_Angeles` |
| `"Pacific/Auckland"` | `"America/Los_Angeles"` | `"Pacific/Auckland"` | `America/Los_Angeles`, because a literal calendar is not overridden |
| any | `from $context.timeZone` | `"Europe/Oslo"` | `Europe/Oslo`, because `given time zone` supplies the context member |

This model runs each of the first four rows. The instant is 12:00 UTC on 1 March, which is already 2 March in Auckland and still 1 March in Los Angeles:

```screenplay
time zone "Pacific/Auckland"

module Billing
  feature Invoices
    slice StateChange Stamping
      command StampPlain
        stampId String identifier
        produces Stamped
          for stampId
          issuedOn = today
      command StampPinned
        stampId String identifier
        calendar "America/Los_Angeles"
        produces Stamped
          for stampId
          issuedOn = today
      event Stamped
        issuedOn Date
      specification PlainUsesTheApplicationZone
        given clock "2026-03-01T12:00:00Z"
        when StampPlain
          stampId = "a"
        then Stamped
          for "a"
          issuedOn = "2026-03-02"
      specification GivenTimeZoneReplacesTheApplicationZone
        given clock "2026-03-01T12:00:00Z"
        given time zone "America/Los_Angeles"
        when StampPlain
          stampId = "a"
        then Stamped
          for "a"
          issuedOn = "2026-03-01"
      specification CommandCalendarWinsOverGivenTimeZone
        given clock "2026-03-01T12:00:00Z"
        given time zone "Pacific/Auckland"
        when StampPinned
          stampId = "a"
        then Stamped
          for "a"
          issuedOn = "2026-03-01"
```

### A caller's zone

Use `calendar from $context.timeZone` when the date should follow the caller. A specification supplies the member with `given time zone`.

```screenplay
time zone "UTC"

module Billing
  feature Invoices
    slice StateChange Filing
      command FileInvoice
        invoiceId String identifier
        calendar from $context.timeZone
        produces InvoiceFiled
          for invoiceId
          filedOn = today
      event InvoiceFiled
        filedOn Date
      specification FiledOnTheCallersLocalDate
        given clock "2026-03-01T23:30:00Z"
        given time zone "Europe/Oslo"
        when FileInvoice
          invoiceId = "inv-1"
        then InvoiceFiled
          for "inv-1"
          filedOn = "2026-03-02"
```

The [Invoicing sample](../../Samples/Invoicing/invoicing.play) declares its own context member, `accountantTimeZone time zone`, and reads it with `calendar from $context.accountantTimeZone`.

## Specifications

A specification fixes the two inputs a clock operand needs:

- `given clock "<ISO 8601 instant>"` is the receipt instant of everything the scenario does.
- `given time zone "<IANA id>"` replaces the application zone, and supplies every `calendar from $context.<member>` the scenario reaches. It does not override a literal `calendar`.

A specification of a command that reaches a clock operand supplies `given clock`. Without it the scenario has no occurrence time and the usual Contract outcome for a missing occurrence applies. Without `given time zone` the specification uses the declared application zone, or UTC.

The `FiledOnTheCallersLocalDate` specification above shows both: at 23:30 UTC the Oslo date is already the next day.

Run specifications with `screenplay specs <folder>`. The [clock preview fixture](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/fixtures/clock-preview.play) is a second complete example.

## Queries

A query can use clock operands in three places.

- Row tones (ESM v63) compare a `Date` field with `today` and whole-day offsets.
- Fixed row filters (ESM v71) compare a scalar field with a literal or a clock operand. `today` and `now` take offsets in whole days, and `now` also in hours and minutes. `date of`, value offsets and arithmetic are not admitted. A query key or screen action cannot hold a clock operand.
- [Computed fields](queries.md#days-between-two-dates-esm-v91) (ESM v91) count the calendar days between a `Date` field and `today`, or between two `Date` fields. They take no offsets.

A query calendar (ESM v72) sets the zone for all three, so a list of overdue invoices follows the accountant's local date:

```screenplay
slice StateView Overdue
  query ListDue => observable DueRow[]
    calendar from $context.timeZone
    filter dueOn < today
  readmodel DueRow
    dueRowId String
    dueOn Date
```

- Write at most one `calendar`, with no indented block, at the same indentation as `tone` and `filter`.
- A query calendar takes precedence over the scenario and application zones. `given time zone` supplies a context-backed calendar but never overrides a literal one.
- `calendar` changes the date `today` yields, not the instant `now` returns.
- Without a query calendar the application zone applies, or UTC.
- An observable query re-evaluates when the local date changes in the selected zone, not 24 hours after the last evaluation. The reference runner evaluates on query execution and does not schedule; the host owns that.
- A malformed or duplicate `calendar` reports `PLAY1209`. A calendar with nothing to act on, because the query has no clock in its tones, filters or computed fields or is backed by a `performer`, warns with `PLAY1209` and is dropped.

See [queries](queries.md#fixed-row-filters-esm-v71) for filter semantics.

## Diagnostics

| Code | Cause | Fix |
| --- | --- | --- |
| `PLAY0852` | `time zone`, `calendar` or `given time zone` names an id that is not a known IANA zone, such as `Europe/Oslp` | Use the exact-case canonical id. There is no UTC fallback |
| `PLAY0853` | `calendar from $context.<member>` names something other than `timeZone` or a declared `time zone` context member, such as `$context.zone` | Write `$context.timeZone`, or declare the member in `context` |
| `PLAY0268` | A clock operand in a refused position, a clock compared with a clock, or a `today` offset in hours | See [where clock operands are allowed](#where-clock-operands-are-allowed) |
| `PLAY1181` | A clock mapping targets a property of the wrong type | Map `today` and `date of` to `Date`, `now` to `DateTime` |
| `PLAY1209` | Malformed, duplicate or ineffective query `calendar` | Declare one calendar, on a query that has a clock operand and no `performer` |

For example, these are refused:

```text
time zone "Europe/Oslp"          PLAY0852: not a known IANA time zone
calendar from $context.zone      PLAY0853: the only trusted member is '$context.timeZone'
require due > today + 2 hours    PLAY0268: 'today' is offset in whole days; use 'now' for hours or minutes
require today < date of now      PLAY0268: a clock operand is compared with a command property
```

See [diagnostics](diagnostics.md#application-calendar-and-clock-operands) for the full table.

## ESM versions

A model that does not use any of this keeps its version and bytes.

| Version | Adds |
| --- | --- |
| 37 | Clock operands in command conditions and validation rules, command calendars, the application time zone, context time-zone members and `given time zone` |
| 62 | A clock operand as a `produces` mapping source |
| 63 | Clock operands in query tones |
| 69 | Amounts from a command property or protected read in offsets |
| 71 | Clock operands in fixed query filters |
| 72 | Query `calendar` |

A host that does not support a version must refuse the model. See [interoperability](interoperability.md) for the shapes.

## Limits

- Redelivery of a reaction reuses the instant but resolves the zone again, so a changed zone can change the result. Zones change rarely and this is accepted.
- No operand reads the clock in a projection, a concept rule, a reaction `where` or a screen. A projection does not refresh on the clock. See [show how late something is](queries.md#show-how-late-something-is) for what a query can do instead.
- Clock-triggered work is a [reaction trigger](reactions.md), not a clock operand. A clock operand writes no event and schedules nothing.
