---
id: 0202
title: Operation identity for performed and graph queries (ESM v79)
status: accepted
stage: implemented
class: contract
reversibility: costly
decided: 2026-12-14
decider: Screenplay owner rulings on #1217 (D1-D5)
applies-to:
  - Source/DotNET/Screenplay/**
  - Source/Screenplay/Compiler/**
  - Source/Screenplay/Monaco/**
  - Documentation/screenplay/**
---

## Context

An agent allowlist names operations by identity. Ordinary queries have one; performed queries (a `performer` body) and graph queries (`query ... graph ...`) had none, so exposing either was refused with `PLAY0982`.

## Decision

- **ESM v79** gives both kinds an operation identity, in the Query kind under the declaring slice. A performed query is listed in `slices[].performedQueries[]` with its full shape (`id`, `name`, `readModel`, `cardinality`, `delivery`, `arguments`, `authorization`); it is never executed. A graph query gains `id` and `declaringSlice`.
- **Always emitted.** Whenever a model has a performed or graph query, the identities are written, in one code path, so the model revision is stable. Binding selects v79 for such models; other models keep their version and bytes.
- **`PLAY1232`** (error): a graph query shares a name with an ordinary query in its slice. Both are operations in one name space and need distinct identities. Both compilers refuse it.
- **`PLAY0982` is retired**; the number is never reused. Agents may expose performed and graph queries.
- Frozen goldens v48 to v78 and the corpus bytes are unchanged; the v79 corpus document is `full-esm-v79.json`.

## Consequences

Stage, Studio and CritterStack accept ESM v79, read `performedQueries` and the graph query `id` and `declaringSlice`, and accept agent query operations that point at them. Samples that use graph queries (`Samples/Organization`) now select v79.
