---
id: 0222
title: An external HTTP or gRPC service can be the storage of a read model
status: proposed
stage: none
class: contract
reversibility: costly
applies-to:
  - Documentation/screenplay/sinks.md
---

# 0222. An external HTTP or gRPC service can be the storage of a read model

## Context

An external service is read-only today: a [capture](../Documentation/screenplay/captures.md) polls it and records what changed as local events. Nothing can write a read model to one ([Cratis/Chronicle#7372](https://github.com/Cratis/Chronicle/issues/7372), epic Cratis/Chronicle#7371, language support in [Cratis/Screenplay#1670](https://github.com/Cratis/Screenplay/issues/1670)). A sink already says where a read model is stored ([0146](0146-sinks-are-realization-metadata.md)); this lets it say an external service.

## Decision

1. **Not a forwarder.** The external service is the storage. Nothing is materialized in Chronicle, and the read model is written in the shape the service expects. A stateful read model or reducer reads its previous state back through a `read` operation.
2. **A `service` declaration** at the application root: `service <Name> http|grpc`, with `allow writes` and named `operation <Name> upsert|remove|read <target>` lines. An HTTP target is a verb and a relative route with a `{key}` placeholder, with optional `header` and `body none` lines. A gRPC target is a unary `package.Service/Method` with `key <field>` and an optional `body <field>`.
3. **A sink names the service and the operations**: under `sink <Name> for readmodels`, an `external <Service>` block with `upsert`, `remove` and `read` lines and a `replay allowed|none` line. `upsert`, `read` and `replay` are required; without `remove`, removals are refused (`PLAY1286`).
4. **Replay** is configured on the sink. `allowed` re-sends the writes with the same idempotency keys; `none` makes the observer non-replayable, for projections and reducers.
5. **Write permission** is per service (`allow writes`); a sink writing to a service without it is refused (`PLAY1283`). Compliance-bearing read models are refused (`PLAY1285`). Only read models can be stored externally (`PLAY1284`).
6. **Echo safety** is runtime behaviour: the computed state is compared with the read-back state and written only on a difference. The compiler reports `PLAY1287` when a service is both captured and written.
7. **Realization metadata.** Services and the `external` block, like sinks, do not enter the ESM: its bytes and revision are unchanged. `SemanticCompilation.ExternalServices` and `SemanticSink.External` carry them, and a renderer includes them in its hashed render input.
8. **Diagnostics** `PLAY1277` to `PLAY1288`, reported by both compilers.

## Consequences

- No ESM version bump; older tools reject syntax JSON that carries `services` or `external`, as they do for `sinks`.
- Chronicle, Stage and Studio read the service and sink from the compilation sidecar and render the typed client configuration.
- Out of the first cut: bulk and batch writes, listing or observing instances, and optimistic concurrency with ETags.
