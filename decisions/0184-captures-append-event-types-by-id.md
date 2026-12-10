# 0184 — Captures append event types by id

- **Status:** Accepted
- **Date:** 2026-12-10

## Context

A capture names the event it appends (`append <EventType>`), and the runtime looks that name up as an event type id. The parser only accepted a name starting with an uppercase letter (`[A-Z]\w*`), so an application whose event type ids are kebab-case, such as `vessel-registered`, could not append them from a capture. Event type ids are free-form strings in the runtime, and kebab-case is the convention of several client languages.

## Decision

An `append` accepts an id of letters, digits and underscores, starting with a letter, with hyphen-separated words (`vessel-registered`). The lowercase start is allowed. Hyphens cannot lead, trail or double. The `from` lines of an events source accept the same characters. Both compilers, the printer, Monaco completion and highlighting follow. Diagnostic codes are unchanged: a malformed id is still `PLAY0084`.

## Consequences

Existing captures still parse and print the same. In an assembled model events are declared by identifier, so a kebab-case id names no declared event and gets the existing unknown-event warning `PLAY0166`; the form is for standalone captures that name event types registered by the application.
