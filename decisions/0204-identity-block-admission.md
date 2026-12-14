---
id: 0204
title: Admit identity details into ESM v81
status: accepted
stage: implemented
class: contract
reversibility: costly
decided: 2026-12-14
decider: woksin (Cratis/Screenplay#600)
applies-to:
  - Source/DotNET/Screenplay/**
  - Source/DotNET/Screenplay.Mcp/**
  - Source/Screenplay/Compiler/**
  - Source/Screenplay/Monaco/**
  - Documentation/screenplay/**
  - Samples/Invoicing/**
---

## Context

Decision [0052](0052-identity-details-as-authoring-metadata.md) reserved executable admission for #600. A host needs the caller detail shape and source declarations, and commands need a portable way to record selected detail values without treating them as token claims.

## Decision

- **One shape.** The presence of an `identity` block selects ESM v81, even when no command uses a detail. The required `application.identity` object contains an optional description and a required details array in declaration order. Each detail has a name, type (including optionality) and one source. There is no per-provider shape. A model with no identity block keeps its version and bytes.
- **Closed sources.** A claim source names a token claim. A query source identifies a declarative keyed query that returns a single read-model row or no row. Its key uses a scalar literal or token-derived path compatible with the query argument type, never another detail or an arbitrary member. The detail's declared type is the query's read model. Performer-backed queries are refused at binding. Inline code and files bind as `IdentityDetailValue` implementation requirements owned by the application, with provider-defined capability. Their requirement IDs are derived from the application ID, role and detail name, and must match the corresponding attachment.
- **Mapping only.** A command's produced-event mapping can read a scalar `$identity.<detail>` as an `identityDetail` expression, subject to mapping type and optionality checks. Read-model details and their member paths are not event mapping values in v81. Conditions, tags, query parameters and reactions do not admit detail reads (`PLAY0268`); reactions have no caller. `$context.identity` continues to expose built-ins only, and `scoped to` remains an opaque name.
- **Claims decide authorization.** Both compilers report `PLAY1237` for a declared detail in a policy condition, row filter, availability gate or provided value. Both `$identity` and `$context.identity` paths are checked, including in named policies referenced by `authorize` and inherited gates. Binding and the strict reader refuse these detail references as well. `authorize` still takes only policy names and logical combinations; its input mappings accept property names, not expressions. Built-in caller values and claims remain available where their existing rules permit them.
- **Absence.** An unauthenticated caller has no details. A missing claim produces no detail. An absent detail leaves an optional mapping target absent and rejects a required mapping. An optional detail cannot be mapped statically to a required target. Reading a code- or file-sourced detail is unsupported by the reference evaluator; declaring one does not prevent unrelated scenarios from running.
- **Query resolution.** A host resolves a query detail as the caller, under the query's own authorization and against pre-command state. Denial or no row yields no detail. The reference evaluator does not read query rows into events in v81.
- **Host refusal.** A host that cannot resolve the details a command reads once per request, as the caller, must refuse the v81 model. It must not reuse details from a prior request or from `/.cratis/me`.

## Consequences

The strict reader admits what a String key admits because v81 cannot distinguish an empty enum from String; both compilers refuse literal keys for empty enums.

The ESM declares the detail shape and sources. A host resolves details a command reads once per request, as the caller, before evaluating its mappings. Stage#284 can use the identity provider or a per-request Arc API to satisfy this contract. A host that cannot resolve details per request must refuse v81 models that read them; presentation data from `/.cratis/me` is not a substitute. Consumers that do not support v81 must explicitly refuse it. The Invoicing model retains its separate performer query example and uses claims for its executable identity mappings.
