---
id: 0212
title: Backend store scope is the application boundary
status: accepted
stage: none
class: contract
reversibility: costly
decided: 2026-12-20
decider: L0 (Cratis/Screenplay#1352)
applies-to:
  - Documentation/screenplay/sinks.md
  - Documentation/screenplay/event-sources.md
---

# 0212. Backend store scope is the application boundary

## Context

Source adapters read backends that can hold more than one store. Marten has named event models and extra document stores. Generation keeps this as a backend scope (`BackendScopeKey`) and reports `GEN0062` (scope not supported) and `GEN0063` (name collision across stores). The CritterStack adapter does not treat an event-model name as an identity: two registrations can share a name or have none.

Screenplay has no store construct. `eventsource` and `stream` route events inside one event log; they do not own storage ([event sources](../Documentation/screenplay/event-sources.md)). `sink` places read models and graphs and is realization metadata ([0146](0146-sinks-are-realization-metadata.md)). An event from another store is declared with `from "<store>"`, which is opaque ([0009](0009-external-event-origin-and-translation-slices.md), [0049](0049-public-events-and-translation-direction.md), [0050](0050-public-event-execution-semantics.md)). Execution semantics assume one event sequence per application: constraints apply across it, and atomicity is whatever the event store provides.

[Cratis/Screenplay#1352](https://github.com/Cratis/Screenplay/issues/1352) asked whether the language needs a way to say which store or event model a declaration belongs to.

## Decision

1. The language gets no construct for store or event-model scope.
2. One application is one event store and one event model.
3. A separate document store is a named `sink` (`sink <Name> for readmodels` or `for graphs`).
4. A separate event store or event model is a separate application. It is reached through public events declared `from "<store>"`, with Translate slices inbound and public-event projections outbound.
5. A command or handler that appends to two event stores stays inexpressible. The adapter reports it (`GEN0062`, `GEN0063`). Screenplay adds no `PLAY` diagnostic for it.
6. Revisit only if a renderer must realize several event logs inside one application, such as Chronicle with several event stores per application or a Marten renderer.

## Options considered

- **A. No construct; map onto existing constructs (accepted):** nothing new to render, no ESM change, and the gap stays reported by the adapters.
- **B. `sink … for events` (rejected):** a sink is placement of derived data. Events are the source of truth, so it would change constraint scope, ordering and atomicity, which a sink must not do. It would also need an ESM version, and only Marten could realize it.
- **C. A `store` declaration (rejected):** it would need rules for constraint scope across stores, ordering, cross-store atomicity and public-event boundaries, duplicating what `from "<store>"` already says. It needs an ESM version and diagnostics, and only Marten could realize it.

## Default if unanswered

Authors would invent stores for scope the language cannot execute, and renderers would put every event in one event log.

## Verification

**Done when** this record and the sinks and event-sources pages state the mapping.

**Verify by** reading the linked pages. No code changes.

## Consequences

- Adapters keep `GEN0062` and `GEN0063`. No ESM, syntax JSON or downgrade impact.
- Realizing `from "<store>"` is still pending, so the mapping in item 4 is a modelling path until a renderer supports public events.
