---
id: 0219
title: A keyed stream may declare a stream id prefix, admitted by ESM v87
status: proposed
stage: none
class: contract
reversibility: costly
applies-to:
  - Documentation/screenplay/event-sources.md
  - Documentation/screenplay/grammar.md
  - Source/DotNET/Screenplay/Semantics/SemanticEventRoutes.cs
---

# 0219. A keyed stream may declare a stream id prefix, admitted by ESM v87

## Context

[Cratis/Screenplay#1429](https://github.com/Cratis/Screenplay/issues/1429) asks for stored stream ids that start with fixed text, such as `saltEpd:2026/27`. A route states a typed key and cannot join text to it, so a model could not describe ids an existing store already holds without giving up the key's type.

## Decision

1. A keyed stream may declare one `prefix "<text>"`. The stored id is the prefix followed by the canonical key.
2. Command routes, production overrides, protected command reads, specifications and fixtures keep stating the typed key.
3. The prefix is nonempty Unicode NFC text without control characters. It is stored as written and never escaped. Violations, and a prefix on an unkeyed stream, are `PLAY1269`.
4. The complete stored id must be NFC. An id that is not is refused, never normalized.
5. Decoding compares the prefix ordinally, removes it once and decodes the rest as the key.
6. Adding, changing or removing a prefix is a contract-breaking change.
7. An event stream's optional `streamIdPrefix` member selects ESM v87. Other models keep their version and bytes.

Option A was chosen on 2026-12-22 under woksin's delegation of that date: "you can decide and answer all that have clear recommendations or answers or deciisojns".

## Options considered

- **A. A literal prefix on the stream (proposed):** one declaration owns the stored form, routes stay nominally typed and decoding stays exact.
- **A route-side expression or template:** loses the typed key, makes decoding ambiguous, and lets `ab` with `:c` and `ab:` with `c` collide on one stream.
- **Normalizing the joined id:** would silently change identity.
- **Escaping the prefix:** unnecessary, since it is a fixed literal and needs no delimiter.

Control characters are refused in the prefix only; refusing them in keys would break valid models. The whole-id NFC check applies only to prefixed streams, so other streams keep their behavior.

## Default if unanswered

A keyed stream stores the canonical key alone.

## Verification

**Done when** both compilers accept and refuse the same prefix forms, reference execution stores and decodes prefixed ids, and the executable model binds the prefix as ESM v87.

**Verify by** the prefixed rows of the shared stream id codec vectors, the conformance diagnostic vectors and the C# specifications.

## Consequences

- Consumers must admit ESM v87 or refuse it visibly; ignoring the member would store ids without the prefix.
- The version number is provisional until release; another change can claim it first.
