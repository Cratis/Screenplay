---
id: 0221
title: A query can return the number of days between two dates
status: proposed
stage: none
class: contract
reversibility: costly
applies-to:
  - Documentation/screenplay/queries.md
---

# 0221. A query can return the number of days between two dates

## Context

Business authors ask for "days late" as a number in a list or on a detail page ([Cratis/Screenplay#1600](https://github.com/Cratis/Screenplay/issues/1600)). A query can already filter on `today`, give a row a tone ([0175](0175-server-computed-query-row-tones.md)), and choose the calendar that decides what `today` is ([0187](0187-query-calendars.md)). It cannot return the number itself.

A projection is the wrong place for a number that depends on today. The number changes without an event, so the stored value is wrong the next day and replay gives a different answer.

## Decision

1. **Form.** A query declares `compute <field> = days from <date> to <date>`. Each date is a scalar `Date` field of the returned read model, or `today`. At least one of them is a field.
2. **Result.** The value is `to` minus `from` in whole calendar days, as an `Int`. With `from dueDate to today`, an item due yesterday gives 1, today gives 0 and tomorrow gives -1. Nothing is clamped.
3. **Missing dates.** The result is null when either date is null. The field is optional when either date is.
4. **Clock.** `today` follows the query calendar rules of 0187. One captured instant serves the filters, tones and computed fields of an evaluation. A specification that reads `today` without `given clock` rejects as `Contract`; two stored dates need no clock.
5. **Queries.** Allowed on declarative collection queries, snapshot or `observable`, and on keyed queries with an optional result. Refused on queries that promise exactly one result ([0216](0216-keyed-queries-that-require-a-result-stay-refused.md)), queries with a `performer` and graph queries.
6. **Never stored.** The field belongs to the query result, not to the read model, an event or a projection.
7. **Names.** A query can declare several computed fields. Each name differs from the read model's fields, the query's tones and its other computed fields.
8. **Use.** A computed field cannot be used in `filter`, `tone`, another `compute` or caller sorting. Filtering has an equal form: more than seven days late is `filter dueDate < today - 7 days`.
9. **Live queries.** A query that reads `today` is answered again when its data changes and at each local date change. A query over two stored dates is answered again only when its data changes.

`compute` is also the keyword of a workflow node. A query body and a workflow body never overlap, so the word is reused.

Malformed or refused declarations report `PLAY1268`. The ESM query gets an optional member that selects a new model version. Models without it keep their version and bytes.

## Options considered

- **A. A computed query field (chosen).** It reads as the business sentence and reuses the clock, calendar and live refresh that tones and filters already have.
- **B. Date subtraction in a projection.** Rejected: it breaks replay for `today`, and two dates that come from different events are not both available to one mapping.
- **C. A daily event with the number.** Rejected: it appends a fact every day for something that did not happen.
- **D. Free arithmetic, `today - dueDate`.** Rejected: the unit is hidden and the sign is easy to reverse.
- **E. Calculation in the browser.** Rejected: it uses the device's clock and zone.

`DateTime` fields, hours, sums and offsets such as `today + 1 days` are left out. A `DateTime` needs a zone before it has a date, so it needs its own decision.

## Default if unanswered

Queries keep filters and tones, and a model cannot return the number.

## Verification

**Done when** both compilers, the executable model and the evaluator accept the form, `queries.md` describes it, and the Library and Invoicing samples use it.

**Verify by** specifications for past, same and future dates across a leap day and a year boundary, a time when Oslo and UTC have different dates, missing dates, and every refusal in items 5, 7 and 8.

## Consequences

- An open item's number keeps growing. A query that uses `today` must leave out settled items, or a returned loan looks later every day.
- A host must refuse the new model version until it can answer the field. Leaving the field out silently is not allowed.
