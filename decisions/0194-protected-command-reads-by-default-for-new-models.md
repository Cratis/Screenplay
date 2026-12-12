---
id: 0194
title: Protected command reads are the default for new models, with an explicit opt-out
status: proposed
stage: none
class: contract
reversibility: costly
decider: direction by woksin on 2026-10-20 (Cratis/Screenplay#1007, Option B); acceptance pending
amends: 0085
applies-to:
  - Source/DotNET/Screenplay/Parsing/**
  - Source/DotNET/Screenplay/Syntax/**
  - Source/DotNET/Screenplay/Semantics/**
  - Source/DotNET/Screenplay/Diagnostics/**
  - Source/DotNET/Screenplay/Workspaces/**
  - Source/DotNET/Screenplay.CanonicalCorpus/**
  - Source/DotNET/Screenplay.Mcp/**
  - Source/Screenplay/Compiler/**
  - Source/Screenplay/Monaco/**
  - Source/Screenplay/VSCodeExtension/**
  - Documentation/screenplay/**
  - Samples/**
---

## Context

[0085](0085-admit-protected-command-reads-through-an-explicit-preamble.md) makes protected command reads an opt-in: the root preamble `command reads protected` selects the mode, and a model without it keeps its bytes, revision and the PLAY0271/PLAY0268 refusals (ruling 1). It also says new-model scaffolding and samples declare the preamble by default. That part is shipped (#1007, part 1): the record scaffold writes the preamble for a new root, the MCP `open-workspace` guidance tells a new model to start with it, PLAY0786 offers the repair for eligible legacy models, and every sample whose reads the binder admits declares it.

The Founder's direction (2026-10-20) is that new Cratis applications run with read protection on by default, and the `dotnet new` templates already do. Declaring the preamble is therefore a ritual every new model repeats, and a model that forgets it silently gets the unguarded behavior. woksin chose Option B on #1007: record, as `proposed`, that a later ESM version makes protected reads the default for new models with an explicit opt-out, while legacy models and bytes stay unchanged (0085 keeps explicit opt-in for them). This record is that proposal. It does not change the language until it is accepted and implemented.

The difficulty is the word *new*. Source carries no marker that tells a new model from a legacy one: both are a domain document with no preamble. Version selection in the language is by use of admitted features (0085 ruling 1, 0078), never by a declared version, so there is nothing for "a later ESM version" to key a default on. Any default must say how the compiler recognizes a new model without reinterpreting an existing one.

## Decision

Proposed, for the decider to accept, change or reject:

1. **Two spellings, one mode.** The application root accepts `command reads protected` (today) and a new explicit opt-out, `command reads legacy`. The ESM carries the mode as the existing optional final application member `commandReadMode`, and the new version admits the value `"legacy"` in addition to `"protected"`. A model never writes both. A duplicate or conflicting declaration uses the existing `InvalidCommandReadsDeclaration` diagnostic. `legacy` keeps today's meaning: `reads` is refused with PLAY0271 and read paths with PLAY0268.
2. **The default.** In the admitting version, an application root with **neither** spelling that the compiler recognizes as new (ruling 3) is bound as `protected`, exactly as if the preamble were written. The ESM writes `commandReadMode: "protected"` for it, so every consumer reads one explicit value and no consumer implements a default.
3. **What is new.** A model is new when its application root declares the language-version marker that the admitting version introduces (recommended option A below). Without that marker a model is legacy whatever it contains, and keeps its bytes, revision and refusals. The scaffolds, MCP `open-workspace` and the templates write the marker, so new models get the default and no one has to remember the preamble.
4. **No silent upgrade.** No existing model changes meaning or bytes. PLAY0786 stays the migration path for a legacy model that is eligible, and gains no new behavior. A legacy model moves to protected reads only by adding `command reads protected` or the marker, both deliberate edits.
5. **Admission and refusals are unchanged.** 0085's admission rules, absence rule, races, read paths and refusals (PLAY0781-PLAY0785) apply to the default exactly as to the preamble. A new model whose reads are not admissible gets the refusal with its reason and the opt-out in the message; it never falls back to an unguarded read.

### Options considered for "new"

- **A. A root language-version marker (recommended).** The compiler admits a root `language <n>`-style declaration (spelling settled at admission) whose version is at or after the admitting version. The marker is the single place a model states which defaults it wants, so it also serves later default changes (0190 already plans "the next language version"). Cost: a new root preamble and a member in every surface, and a later decision for its spelling.
- **B. Infer from content.** Treat a model with no `reads` and no `concurrency` as new. Not recommended: adding the first `reads` to a model would change which mode it is in, and two sources differing by one command would get different semantics.
- **C. Flag day.** Make protected the default for every model without a preamble in one major release and ship a migration repair. Not recommended: it breaks every legacy model and its bytes, which woksin's direction rules out.
- **D. Do nothing.** Keep the preamble opt-in and rely on scaffolds. This is the status quo and the fallback if the record is not accepted.

### What the ESM records

Only the optional application member `commandReadMode` changes: the admitting version allows `"legacy"` next to `"protected"`, still absent for models that wrote nothing and are legacy. Earlier schemas and programmatic validators reject the new value. No read, key, presence or dependency field changes.

## Default if unanswered

The language keeps 0085's opt-in. New models rely on the scaffold, MCP guidance and templates that already write the preamble; a model that omits it keeps the unguarded legacy behavior. Nothing breaks, and the Founder's default is realized by tooling only.

## Timeline and scope

In scope after acceptance: the opt-out spelling and its diagnostics, the language-version marker (or the option the decider picks), the ESM version with a golden vector and an identical-source legacy control, both compilers, the printer, the repair, Monaco, the VS Code grammar, the MCP and CLI descriptions, the documentation, the samples and the corpus issue in Cratis/AI. Renderer behavior (an assembly-wide read protection setting) stays in Cratis/Stage#660. The version is numbered at admission under 0025.

Not in scope: changing any legacy model, making the preamble mandatory, `optional`/`advisory` reads (#308), stream-scoped and reducer reads (#805).

## Verification

**Done when:** a new model without a preamble binds its admitted reads as protected and writes `commandReadMode: "protected"`; `command reads legacy` keeps today's refusals and writes `"legacy"`; a legacy model without the marker keeps its bytes, revision and refusals; both compilers agree on every form; the repair and the scaffolds produce the marker; each consumer admits the new value or rejects it explicitly.

**Verify by:** a golden file and a source-backed corpus for the admitting version with identical-source legacy controls; conformance vectors for the preamble, the opt-out, the marker and their conflicts; and the version-table check. Generated vectors are regenerated and reviewed, never hand-edited.

## Consequences

New models are protected without a ritual, and the opt-out makes the exception visible in source. The cost is one more root declaration and a second member value in every consumer, plus a decision on the marker. The default never reaches a model that did not ask for it, so adoption is gradual and a legacy model is still migrated by an edit.

## Related issues

Screenplay: [#1007](https://github.com/Cratis/Screenplay/issues/1007), [#771](https://github.com/Cratis/Screenplay/issues/771), [#308](https://github.com/Cratis/Screenplay/issues/308), [#805](https://github.com/Cratis/Screenplay/issues/805). Stage: [#660](https://github.com/Cratis/Stage/issues/660). Decisions: [0003](0003-decision-consistency-for-command-reads.md), [0017](0017-map-declared-decision-reads-to-chronicle-decision-reads.md), [0025](0025-allocate-esm-v7-to-responses-and-number-later-versions-at-admission.md), [0078](0078-opt-into-atomic-reaction-production-batches.md), [0085](0085-admit-protected-command-reads-through-an-explicit-preamble.md), [0190](0190-host-language-fragments-warn-then-error.md).
