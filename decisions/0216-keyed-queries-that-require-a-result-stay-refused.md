---
id: 0216
title: Keyed queries that require a result stay refused
status: proposed
stage: none
class: contract
reversibility: cheap
applies-to:
  - Source/DotNET/Screenplay/Semantics/SemanticBehaviors.cs
  - Source/DotNET/Screenplay/Semantics/SemanticModelBinder.ReadModels.cs
  - Source/DotNET/Screenplay/Semantics/Execution/**
  - Documentation/screenplay/queries.md
---

## Context

A keyed query over a read model (`SemanticKeyedQuery`) in the executable semantic model can have the cardinality `One`, "exactly one result". No rule says what it answers when no instance has the key ([#1605](https://github.com/Cratis/Screenplay/issues/1605)).

- Source text cannot produce it. The binder refuses such a query when it returns one read model without `optional` (`PLAY0268`). Graph queries and queries with a `performer` are separate kinds, described below.
- Only constructed models and models from earlier versions contain it, including published golden models. They can be read, but the execution plan refuses the query as `UnsupportedQuery`.
- Stage waits for this answer before it runs or permanently refuses these queries ([Cratis/Stage#551](https://github.com/Cratis/Stage/issues/551)).

## Proposed decision

1. The execution plan keeps refusing a keyed query with cardinality `One` as `UnsupportedQuery`. The refusal is intended, not a gap. A target may report the same.
2. `optional` is the way to look up one instance. It succeeds with no result when no instance has the key.
3. No outcome, rejection category or semantic model version is added. Existing models keep their bytes and revisions and can still be read.
4. If a later decision admits required lookups in source text, it must state the answer for a missing instance and for several matches. Neither may be an empty success or a silently chosen row, and authorization must run first, so an unauthorized caller cannot learn whether an instance exists.

Queries with a `performer` are outside this decision, because the reference evaluator does not run them.

Graph queries are also unchanged. Their binder accepts a single result without `optional`. When nothing matches, the reference runner returns no row and reports no error. When several rows match, a query that collects nested rows returns the first and other graph queries return all of them. The documentation states the missing case; changing either behavior needs its own decision.

## Options considered

- **Keep refusing (proposed):** costs nothing, and no author loses a form they can write today.
- **Reject with a new category `NotFound`:** keeps the promise of `One`, but adds a published enum value that consumers must handle, and extra work in targets because Arc completes a missing row as a success. No source text would use it.
- **Succeed with no result:** makes `One` the same as `ZeroOrOne`, so the model would state a promise it does not keep.

## Default if unanswered

The execution plan keeps refusing these queries, and Stage#551 stays parked.

## Verification

**Done when** this decision is accepted, the queries page shows only admitted forms as ordinary, and Stage#551 lists required keyed queries as an intended refusal.

**Verify by** the existing specification that compiles a keyed `One` query and expects `UnsupportedQuery`, and the unchanged golden models.

## Consequences

- An older model with a required keyed query must change the query to `optional`, or to a collection, before it can run.
- Required lookups in source text remain possible later without breaking a model.
