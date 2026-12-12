---
id: 0191
title: "State-entry body role: typed context, result, effects and determinism"
status: proposed
stage: none
decided: 2026-12-12
class: contract
reversibility: costly
decider: Sindre Alstad Wilting
amends: 0159
applies-to:
  - Source/DotNET/Screenplay/Semantics/**
  - Documentation/screenplay/**
---

## Context

A state-entry body (`SemanticStateEntryKind.RunBody`, role `StateEntryBody`, ESM v51 and later) is already bound and
validated: the binder records a requirement keyed `<machine>/<state>/<index>` over the followed read model. What is
missing is the execution contract. The typed-context catalog has no descriptor for the role, so a provider cannot
generate a typed wrapper; the reference lifecycle runner ignores the body silently; and no decision states what the
body may see, return or do. Stage#1342 therefore refuses it as an unaudited ESM member.

Decision 0159 (still `proposed`) says an `entering` body reuses the reaction-effect contract of decision 0121, so it
returns events or commands. That gives a body effects, which need exactly-once and replay rules nobody has decided.

## Decision

1. **Role and capability.** `StateEntryBody` has a context and result version pair of 1 and 1 and the capability
   `pure`. The host refuses I/O, clocks and randomness beyond the context, and may run the body any number of times.
2. **Context.** `Machine` (the machine name), `State` (the entered state), `Row` (the followed read model, shaped as it
   is after the entering fact, absent when none exists), `Fact` (the entering event payload with its revision), `Key`
   (the event source id), `Tenant`, `Occurred` and `SequenceNumber`. One descriptor is published per distinct entering
   event, and its operation id is that event's id. An initial state that no event enters has no descriptor.
3. **Result.** Nothing. The first release's body computes no result the host applies; its contract is the typed
   context and the pure, replay-safe capability.
4. **Effects stay a blocking typed gap.** A body that returns events or commands, invokes an ability, or does any I/O is
   not admitted. I/O goes through `entering invokes`. This amends the entering-body clause of 0159 section 1, which
   0159 marks as deferred by this decision.
5. **Determinism.** The result is a function of the context only, so replay and redelivery are safe and exactly-once is
   not needed.
6. **Reference evaluator.** The portable runner does not run ecosystem code (0117). It reports each entered body as
   unevaluated, which is not a failure. Specifications cannot yet assert a body's result.
7. **Published contract.** The typed-context sidecar moves to revision 5, written only when a `StateEntryBody`
   descriptor exists, so every existing sidecar keeps its bytes. This is not an ESM change and needs no ESM version bump.

## Deferred

Each follow-up must stay additive: a contract revision bump only, no ESM version bump.

- **Read-model assignments.** Writing properties on the followed read model records no event, so it is a determinism and
  replay risk in user code. Open question: are assignments derived state recomputed on replay, and how does a model
  declare which properties are assignable?
- **Events or commands through decision 0121.** This is the clause 0159 proposed. Open question: what replay and
  exactly-once guarantees an entering body that produces effects must have.

## Alternatives considered

- Reuse the reaction-effect contract as 0159 proposes. Rejected for the first release because it produces effects.
- A provider-only executor. Rejected because it is not portable and a specification cannot pin it.
- New `assigns` syntax. Rejected for now because it is a language change on every surface.

## Consequences

Stage can admit the body, render a typed wrapper and report an effectful body as a blocking gap instead of refusing the
member. Nothing is breaking: the descriptors, revision 5 and the unevaluated outcome are additive. The reported
required capability of a `StateEntryBody` requirement changes from provider-defined to `pure`.

## Related

0012, 0113, 0117, 0121, 0124, 0159, Cratis/Stage#1342, Cratis/Screenplay#139.
