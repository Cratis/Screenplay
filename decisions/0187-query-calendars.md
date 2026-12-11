# 0187: Query calendars

- **Status:** Accepted
- **Date:** 2026-12-11
- **Issue:** #1235

## Decision

A declarative query can declare `calendar "<IANA id>"` or `calendar from $context.<member>`, using the command calendar syntax. The member must be the built-in `timeZone` or a declared `time zone` member. One calendar and one captured instant apply to clock operands in both tones and fixed row filters. A calendar changes the date derived by `today`, not the instant returned by `now`. The host uses the selected zone to schedule observable local-date boundaries.

A query calendar takes precedence over the scenario and application zones. A context-backed calendar reads only its named member from trusted execution context. A missing or invalid member value rejects the query as `Contract` instead of falling back. In specifications, `given time zone` supplies all calendar context members used by commands and queries; it does not override literal calendars. Queries without an override retain the existing scenario and application calendar behavior.

Use `PLAY1209` for malformed and duplicate declarations. Preserve the syntax and warn with `PLAY1209` at executable binding if the calendar has no effect: the query has no clock in its tones or fixed filters, or is performer-backed. Do not lower an ineffective calendar. Use the existing `PLAY0852` and `PLAY0853` errors for an unknown zone and undeclared context member.

## Version and scope

An effective query calendar adds optional `calendar` to the ESM query and selects v72. Reuse `CommandCalendar`, containing exactly one `timeZone` or `contextMember`. A strict reader rejects a calendar below v72 and a v72 model without one. No earlier canonical bytes change. Scoped exports keep v72 only if they retain a query calendar and otherwise select a version that admits the retained model.

This does not give projections clock operands, add value offsets or `now` to tones, change command calendars, add host time-zone lookup APIs, or implement observable scheduling in the reference runner. Hosts own scheduling and must refuse ESM v72 until they support query calendars.
