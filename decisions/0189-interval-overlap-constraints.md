# 0189: Interval overlap constraints

- **Status:** Accepted
- **Date:** 2026-12-11
- **Issue:** #1226

> **2026-12-25 — amended by #1653.** An event that is already recorded claims no period when its start or end is empty (null, an empty text or the default date `0001-01-01`, midnight UTC for a DateTime), or when a length of a `pii` type is null or zero. It still replaces its source's earlier claim. Absent and unreadable values, a zero length of any other type and a negative length still reject as `Contract`, also next to an empty value. A new event with empty dates or a length that is not positive always rejects as `Contract`. The original decision text is preserved.

## Decision

Declare `no overlap <start> for <amount-or-property> <unit> on <Event> [per <scope-properties>]` or use `until <end>` in place of `for`. Rules under the same constraint compete. Each event source owns one claim: a new target event replaces its previous claim and a `released by` event removes it. The booking is the event source; use `per resourceId` to scope claims to a resource. Without `per`, the whole event sequence competes. `ignore casing` applies to String scope values.

Intervals are half-open. `buffer before` and `buffer after` keep other bookings' cores out, so adjacent cores need a gap of `max(before, after)`. Start and end are required Dates or DateTimes of the same primitive type; lengths use positive integers and minutes, hours or days (only days for Dates). DateTimes compare as UTC instants at tick precision and a day is 24 hours. Missing, invalid or overflowing values fail closed as `Contract`; an overlap rejects as `Constraint`, with the declared message or the default that names only the constraint. No clock is used.

This is an exception to [0001](0001-chronicle-runtime-semantic-authority.md): Chronicle has no append-time interval constraint. A runner reads claims, decides, then appends with a concurrency scope using the last sequence number read and the union of target and release event types. On conflict it must re-decide or refuse as `Concurrency`. This serializes writers of those types in the namespace unless targets and releases are routed to a stream per scope key.

## Version and scope

ESM v73 adds `nonOverlappingInterval`, `target.interval` and optional `constraint.buffer`. Earlier canonical bytes are unchanged. A scoped export needs v73 only if it retains an interval constraint. Hosts must refuse v73 until they support it, and must not report its sandbox specifications as passing while refusing the model.

`PLAY1210` reports malformed interval declarations; `PLAY1211` reports invalid or incompatible interval property types. `PLAY1212` warns when the event source is the scope and the rule cannot reject a second booking.

Per-event buffers, seconds, Decimal lengths, derived scope keys and narrower stream-scope routing are out of scope.
