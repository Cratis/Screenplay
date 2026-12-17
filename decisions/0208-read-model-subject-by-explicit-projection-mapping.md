---
id: 0208
title: Read-model subjects come from explicit projection mappings
status: accepted
stage: none
class: contract
reversibility: costly
decided: 2026-10-29
decider: woksin (Cratis/Screenplay#559)
applies-to:
  - Source/DotNET/Screenplay/Parsing/EventSubjectValidator.cs
  - Source/Screenplay/Compiler/Parsing/EventSubjectValidator.ts
  - Source/DotNET/Screenplay/Diagnostics/DiagnosticCodes.cs
  - Documentation/screenplay/**
---

# 0208. Read-model subjects come from explicit projection mappings

## Context

An event can declare a data subject under [0047](0047-data-subject-mark-on-event-properties.md). A read model need not carry the same subject as the event it observes. Chronicle also reserves names in stored read-model documents for compliance-subject tracking.

## Decision

1. A read model may mark one property with the trailing `subject` modifier. Apply 0047's type rules: a required scalar `Uuid` or `String`, a concept over either, or an `Int`-backed concept. `pii` and `secret` concepts are not allowed as subject identifiers.
2. The marked property gets its value only from mappings written in the projection, such as a `from` mapping or the key. The compiler never fills it in from an event's subject mark or from `$eventContext.subject`. Implicit propagation hides which subject a read model carries.
3. Chronicle reserves `_subject`, `__subject` and `__subjects` in stored read-model documents (CHR0035). Screenplay refuses these names on top-level read-model properties (`PLAY1252`) using an ordinal match on the unescaped name.
4. Screenplay emits no C#. Stage renders `[Subject]` from the mark ([0137](0137-admit-event-subject-lineage-as-esm-v39.md), item 5; [Cratis/Stage#28](https://github.com/Cratis/Stage/issues/28)). With no mark, Chronicle's `ReadModelSubjectResolver` falls back to `Id`.

## Options considered

- **Explicit projection mapping (accepted):** The author states whose data the read model carries where the projection builds it.
- **Implicit propagation (rejected):** Inheriting a subject from the event hides which subject the read model carries.

## Default if unanswered

Read-model subject marks remain unsupported (`PLAY0594`). Without a reserved-name check, a model can compile while declaring a property that collides with Chronicle's compliance-subject tracking.

## Timeline and scope

Slices 1 and 2 record this decision and reject Chronicle's reserved names. Slice 3 of [Cratis/Screenplay#559](https://github.com/Cratis/Screenplay/issues/559) will lift `PLAY0594` and define which mappings qualify as explicit, including whether `= $eventContext.subject` qualifies. It will also decide whether the mark is report-only (`PLAY0270`, as in 0047) or admitted into the executable semantic model after 0137.

## Verification

**Done when** both compilers refuse the exact reserved names on read-model properties while still refusing subject marks with `PLAY0594`.

**Verify by** running the compiler conformance vectors, diagnostic catalogue specs and editor diagnostics specs for the new error.

## Consequences

Authors of read models with reserved property names must rename them. When subject marks are supported, projections must state whose data they store instead of relying on event-subject inheritance.
