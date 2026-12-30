---
id: 0223
title: Idempotency is declared on each write operation of an external service
status: proposed
stage: none
class: contract
reversibility: costly
applies-to:
  - Documentation/screenplay/sinks.md
---

# 0223. Idempotency is declared on each write operation of an external service

## Context

[0222](0222-external-services-as-sinks.md) lets a sink store a read model in an external service and says `replay allowed|none` on the sink. Replaying sends every write again, which is only safe when repeating a write leaves the same result. That is a property of the operation, not of the sink: a `PUT` is repeatable, a `POST` that creates a row is not. The follow-up to epic Cratis/Chronicle#7371 adds per-operation idempotency to Chronicle, its clients and Studio; this decision is the Screenplay side.

Three terms are easy to confuse:

- **An idempotent operation** is one whose repetition leaves the same result. It is the author's statement about the operation.
- **The idempotency key** is the mechanism: every write carries a stable key (an `Idempotency-Key` header for HTTP, metadata for gRPC) that a service can use to ignore a repeat. Marking an operation idempotent states that the service honors the key or that the write is naturally repeatable.
- **The sink's replay policy** says whether the observer may be replayed. It can only narrow what the operations allow.

## Decision

1. **Form.** A write operation (`upsert` or `remove`) may say `idempotent` or `not idempotent` on its own line under the `operation` line, like `body none`. A `read` operation is inherently safe and says nothing; the line on a read is `PLAY1277`.
2. **Effective idempotency.** As stated; otherwise, for an HTTP operation, from its verb: `GET`, `PUT` and `DELETE` are idempotent, `POST` and `PATCH` are not (RFC 9110). A gRPC operation that does not say is not idempotent.
3. **gRPC states it.** gRPC has no verb to derive it from, so a gRPC `upsert` or `remove` without the line is an error (`PLAY1290`). This is the only newly invalid model: an HTTP operation never has to say, so every existing HTTP model stays valid, and a gRPC model adds one line per write operation.
4. **Replay narrows.** `replay` becomes optional. When stated `allowed` over a write operation of the sink that is not effectively idempotent, the model is refused (`PLAY1291`), naming the operation. `replay none` is always accepted. When replay is not stated, it derives: `allowed` when every write operation the sink uses is effectively idempotent, otherwise `none`, and a non-idempotent write reports the information code `PLAY1292`. Before this decision a sink had to state replay (`PLAY1279`); stating it stays valid.
5. **Visible.** The compilation carries what each operation states (`Idempotency`) and whether it is effectively idempotent (`IsIdempotent`), and each external sink carries its effective `Replay` and the `StatedReplay` it wrote, so a renderer and Studio can show both.
6. **No ESM change.** Like the rest of 0222 this is realization metadata. Syntax JSON writes `idempotency` on an operation only when it is stated, so syntax that predates it keeps its bytes and still reads.
7. **No chained services.** Chronicle can chain a further service after a write (`Then`). The language has no such construct, so there is nothing to check; if one is added, its writes join the same rule.

## Consequences

- Authors of gRPC services add `idempotent` or `not idempotent` to each write operation (migration note in [sinks](../Documentation/screenplay/sinks.md#idempotent-operations-and-replay)).
- A sink over a `POST` or `PATCH` write that stated `replay allowed` is now an error until the operation is marked `idempotent` or the sink says `replay none`.
- Stage and Studio render and import the statement; Chronicle refuses the same combination at registration.
