---
id: 0225
title: Record read-model property order on request, and always completely
status: proposed
stage: none
class: contract
reversibility: costly
applies-to:
  - Source/DotNET/Screenplay/Semantics/**
  - Source/DotNET/Screenplay.CanonicalCorpus/**
  - Source/DotNET/Screenplay.CanonicalVectors.Specs/**
  - Documentation/screenplay/**
---

# 0225. Record read-model property order on request, and always completely

## Context

Canonical ESM writes read-model properties in semantic id order. Ids are hashes, so this order has no meaning to the author. Stage builds record constructors from it, and a reducer body that uses positional arguments can fail to compile ([Cratis/Stage#896](https://github.com/Cratis/Stage/issues/896)).

ESM 37.1 introduced `propertyOrder` on read models. It is available only through a binder option, only for a model at exactly 37.0. The compiler cannot request it, and the validator refuses the member in every other version. No model compiled from `.play` source through the compiler carries its declared order.

Three existing rules limit the solution:

- [0004](0004-admission-and-governance-of-portable-executable-semantics.md): existing models keep their bytes and revisions, and a new version is selected only by use.
- [0066](0066-published-esm-versions-are-frozen.md): a published version is frozen.
- [0118](0118-unknown-preserving-esm-admission.md): an older major receives no new minor.

## Decision

1. Declared read-model property order is recorded only when the caller asks the compiler for it. The default is off.
   - `SemanticModelCompiler.Compile`, `SemanticModelCompiler.CompileAdmissible` and `ScreenplayWorkspace.Create` each get an overload that takes the compilation options. Existing signatures and interfaces keep their behavior.
   - `SemanticCompilation` and `ScreenplayWorkspace` expose the requested options read-only, also when no order was written.
   - Workspace edits and recompilation keep the options. A serialized or reopened workspace does not store them and compiles with the defaults.
2. When requested, every read model with properties records its complete order, also when it equals id order. A model with at least one recorded order selects ESM v94 or later.
3. From v94, recording is all or nothing within a model. Models that mix read models with and without an order are refused; a missing order is never invented. If one read model has `propertyOrder`, every read model with properties has it. Each order names every property id of its read model exactly once.
4. **Absence means "not recorded".** It does not mean that the declared order equals id order. This holds for every version except 37.1.
5. ESM 37.1 is unchanged. It still refuses an order equal to id order, so in a 37.1 document a reader falls back to id order for a read model without `propertyOrder`. The binder option that creates 37.1 keeps its behavior and its bytes.
6. `propertyOrder` itself does not affect evaluation. A model that moves to v94 follows v94 evaluation rules, just as it would for any newer feature. This can change the result of the model's own specifications, without a source change:
   - Leaving v1: replayed facts need an occurrence context, and an allocated event source needs its declared identity type in the request. The host supplies both.
   - Coming from a version before v6: a specification whose action appends an event that reaches a reducer is unsupported unless the host runs reducer bodies. Before v6 such a specification passes without running the reducer, as long as it does not assert the reducer's read model.
   - Also from a version before v6: after `when append`, the `then` events no longer include the appended event itself. A specification that restates it fails until that `then` is removed.
   - Coming from a version before v83: a graph specification that reads an authorized graph query is checked against its caller. Without `given caller` the read is denied.

   Recording order adds no diagnostic and no legacy evaluation mode. The order is part of the canonical bytes, so changing it changes the semantic revision of a model that records it.
7. Only read models are covered. Composite types, commands and events are not.

## Options considered

- **On request, always complete (chosen).** Existing models do not change, and absence has one meaning.
- **Always write the order.** Rejected: every model with read models would get a new version, new bytes and a new revision without a source change, against 0004.
- **Write it only when it differs from id order.** Rejected for two reasons. Ids are hashes, so most read models with several properties differ, and most existing models would still move. A model that does not differ would stay at its old version and look the same as one that never recorded its order.
- **On request, but only when it differs.** Rejected: a caller that asked for the order could not tell whether it was recorded.
- **Extend 37.1 or add another minor.** Rejected: 37.1 is published, and 0118 allows no new minor on an older major.
- **Keep the evaluation rules of the version the model would otherwise select.** Rejected: a v94 document would need a second version for evaluation, and the older rules let a specification pass without running the reducer it reaches.
- **Carry the order beside the model.** Rejected: two models with the same revision could produce different code, and the order would be lost in JSON.

## Default if unanswered

The declared order stays unavailable to compiled models. Stage keeps id order for constructor parameters, and authors must use named arguments in reducer bodies.

## Scope

In scope: the compiler option, ESM v94, validation, reading and writing, the schema, conformance vectors and documentation.

Out of scope: `.play` syntax, recording by default in workspaces (a workspace records only when asked), MCP or export, the order of composite types, commands and events, and changes in consumer repositories.

**Done when:** a model compiled with the option selects v94 and round-trips with a complete order. The same model compiled without it keeps its version, revision and bytes. The 37.1 vectors are unchanged. Before the first package with v94 is published, Stage has shown with a local package that the same options pass through its release baseline, authoring metadata and screen source checks. Stage, CLI, Studio and Generation each have a tracking issue.

**Verify by:** compile one source with and without the option, compare versions, revisions and bytes; edit an opted-in workspace and compare again; run a v1 source’s own specifications for a command with an allocated destination with and without the option, and compare the specification outcomes; and run the canonical vector specs.

## Consequences

A consumer that needs the author's order can request it and see whether it is present. It must handle absence openly, and must not present id order as the author's order.

Turning the option on changes a model's revision once. After that, reordering properties also changes it. Approvals and caches keyed on the revision must be recalculated. Tools that compare revisions must compile both sides with the same setting.

Consumers must admit v94 explicitly and refuse it until then.
