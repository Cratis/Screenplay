---
id: 0195
title: Admit stream-scoped projections, source-wide reducers and per-stream models as protected command reads
status: proposed
stage: none
class: contract
reversibility: costly
decider: ruling by woksin on 2026-10-30 (Cratis/Screenplay#805); acceptance of this record pending
amends: 0017, 0085
applies-to:
  - Source/DotNET/Screenplay/Parsing/**
  - Source/DotNET/Screenplay/Syntax/**
  - Source/DotNET/Screenplay/Semantics/**
  - Source/DotNET/Screenplay/Diagnostics/**
  - Source/DotNET/Screenplay.CanonicalCorpus/**
  - Source/DotNET/Screenplay.Mcp/**
  - Source/Screenplay/Compiler/**
  - Source/Screenplay/Monaco/**
  - Source/Screenplay/VSCodeExtension/**
  - Documentation/screenplay/**
  - Samples/**
---

## Context

[0017](0017-map-declared-decision-reads-to-chronicle-decision-reads.md) and [0085](0085-admit-protected-command-reads-through-an-explicit-preamble.md) admit one shape of protected command read: a projection keyed on the event-source identity over the event log, with a finite handled set that includes a removal, and no reducer, join, children, derived values, `every`, payload key or `byParts`. 0085 ruling 4 leaves Chronicle's newer shapes to [#805](https://github.com/Cratis/Screenplay/issues/805).

Chronicle now protects more (`Source/Clients/DotNET/ReadModels/IDecisionReads.cs`, `DecisionReadRefusalReason.cs`):

- **Stream-scoped decision reads** and `AdmitForStream<T>` (v19.39.0): a projection routed by stream is read for one event source, one stream type and one explicit stream id.
- **Reducer decision reads** (v19.68.0): a reducer is admitted when it is unfiltered and has no constructor dependencies other than infrastructure.
- **Per-stream read models** (v19.71.0): a read model declares one event stream, is folded from that stream only, is passive and refuses key-only reads.

Real models need them: about 11 of KeldaKraft's 36 reads stay refused under the strict shape.

woksin ruled on 2026-10-30 and refined the ruling after verification:

1. Protected command reads admit stream-scoped projections, unfiltered source-wide reducers and declared per-stream models, in the next ESM version.
2. Stream-scoped reducers, joins, children, payload keys and singleton approximations stay refused. Each refusal reason maps explicitly to Chronicle's `DecisionReadRefusalReason`.
3. Chronicle's admission gates all stay in force. Dependency capture becomes stream-aware and covers reducers. `NoRemoval` stays.
4. The new ESM version applies only to the new shapes, so existing models keep their bytes.

## Decision

**This record amends 0017 and 0085; it supersedes neither.** Everything they admit and refuse stays, except 0085 ruling 4 and the reducer and named-stream refusals below, which become admissions only under the conditions stated here. The ESM version is numbered at admission under [0025](0025-allocate-esm-v7-to-responses-and-number-later-versions-at-admission.md); this record allocates none.

### Gate

A model uses the new shapes only under `command reads protected` (0085) and only when the binder selects the admitting version because at least one read uses a new shape. A model whose reads are all in the strict shape keeps its current version, bytes and revision. The same source with a new-shape read but without the preamble keeps the PLAY0271/PLAY0268 refusals. The default of [0194](0194-protected-command-reads-by-default-for-new-models.md), if accepted, does not change this: admission rules apply identically to the default and to the preamble.

### Admitted shapes

Every shape still needs a required, scalar, non-generated key of text or canonical UUID type (0085), declared on the command or as its identifier, and a finite, non-empty handled event set.

1. **Stream-scoped projection.** A projection whose handled events are all produced on one declared stream of one event source, keyed on the event-source identity within that stream. The read names one stream (`source.stream`) and supplies the stream id the way a command route does (0033): a scalar or composite mapping from required, non-generated command properties or literals. A projection that handles events of more than one stream, or of a stream and the default log, is refused. Removals are required (`NoRemoval` stays).
2. **Source-wide reducer.** A reducer keyed on the event-source identity over the event log with no stream scoping, no filter on its events and no dependencies beyond the evaluator's infrastructure. The handled event set is finite and non-empty. A reducer has no removal construct, so `NoRemoval` does not apply to it; a reducer whose fold never leaves a state the command can distinguish from "absent" is the author's responsibility, and absence follows 0085 ruling 2.
3. **Declared per-stream model.** A read model that declares the one stream it is folded from, is read for exactly that stream and supplies the stream id as in shape 1. A key-only read of it, or a read for a different stream or source type, is refused.

### Still refused

Stream-scoped reducers, joins (including removal joins), children and nested scopes, `every`/`all` subscriptions, payload-property keys, `byParts`, singleton and literal-keyed views, derivatives, named sequences other than the event log, generated, optional and collection keys, `optional`, `advisory` and `via query` reads. A read of an all-streams scope is refused.

### Refusal reasons

PLAY0781 keeps one published keyword per refusal; keywords are permanent and existing ones keep their meaning. The new shapes add keywords where Chronicle has a reason the model can express, and every Chronicle reason is accounted for:

| Chronicle reason | Screenplay keyword | Disposition |
| --- | --- | --- |
| `Reducer` | `reducer` | Refused when the reducer is stream-scoped, filtered or has dependencies; admitted otherwise (shape 2). |
| `AmbiguousProjection`, `DefinitionMismatch`, `DefinitionMissing`, `FoldIncomplete`, `GenerationDeliveryNotSupported`, `ReducerGeneration`, `ReducerDispatchIncomplete`, `StreamScopeNotSupported`, `UnsupportedEventTypeId` | none | Host, kernel or generated-definition conditions the model cannot cause or avoid. The renderer and runtime report them; they are not modelled. |
| `NotEventLog` | `named-source-or-stream` | Still refused for named sequences; a declared stream is admitted by shape 1 and 3. |
| `Join` | `join` | Unchanged. |
| `Hierarchy` | `children` | Unchanged. |
| `OpenEndedEventTypes` | `open-subscription` | Unchanged. |
| `Derivatives` | `derivative` (new) | A projection over derived event types is refused; today it falls under `open-subscription`, and the new keyword splits it out without changing which models are refused. |
| `FromEventProperty` | `payload-key` | Unchanged. |
| `NotEventSourceKeyed` | `singleton`, `payload-key` | Unchanged. |
| `KeyConversion`, `InvalidKey` | `key-type` | Unchanged. |
| `NoEventTypes` | `empty-handled-set` | Unchanged. |
| `StreamKeyRequiresStreamScope`, `ReadModelRequiresStreamScope` | `stream-scope-required` (new) | A read of a stream-keyed or per-stream model without a stream scope. |
| `AllStreamsNotSupported` | `all-streams` (new) | A read over all stream types. |
| `StreamKeyRequiresExplicitStreamId` | `stream-id-required` (new) | A stream scope without an explicit stream id mapping. |
| `StreamScopeDoesNotMatchReadModel` | `stream-scope-mismatch` (new) | The read's stream or source type differs from the model's declaration, or its projection handles events of another stream. |
| `ReducerDependencies` | `reducer-dependencies` (new) | A reducer with non-infrastructure dependencies. |
| `ReducerFilters` | `reducer-filters` (new) | A reducer that filters its events. |
| none | `stream-reducer` (new) | A reducer scoped to a stream: refused by ruling, with no Chronicle equivalent to keep aligned. |
| none | `no-removal`, `generated-key`, `optional-key`, `collection-key`, `by-parts` | Unchanged; Screenplay-side. |

Diagnostic codes are permanent: this record adds keywords to PLAY0781 and allocates no code. The documentation table and `SemanticDecisionReadRefusalKeywords` are the single source and are held equal by a specification.

### Dependency capture

0085 ruling 3 stays: decide captures the unfiltered log length as the boundary and a dependency set; commit conflicts (`DecisionStateChanged`, no facts) when a fact after the boundary matches the set. The set is extended, never loosened:

- **Strict shape (unchanged):** the key and the view's handled event types.
- **Stream-scoped projection and per-stream model:** the key, the stream type, the stream id and the handled event types. A fact conflicts only when its event source, stream type and stream id all match, so writes to another stream of the same source do not conflict.
- **Source-wide reducer:** the key and the reducer's handled event types, on every stream of that event source, since the reducer folds the source's whole log. A fact of a handled type for that source conflicts whichever stream it is on.

Reads of one key, stream and view merge. The ESM records the read's stream route (source, stream, stream-id mapping) and the reducer flag; it stores no sequence number, boundary or event-type list, so the model stays renderer-neutral and the guarded set derives from the admitted definition. Arc's read-protection mode (`Off`/`Measure`/`On`) is a host setting, not a modelling concept; a renderer targeting Arc emits `CratisReadProtection` `On` for a model with protected reads, and for stream shapes the Arc routing attributes `[EventSource<T>]` and `[EventStreamId]` (ARCCHR0037 otherwise). The renderer of a target that cannot protect a shape rejects the model, as 0085 requires.

### What the ESM records

Only for the admitting version: a read gains an optional `stream` member (declared stream id and the stream-id mapping, scalar or composite per 0033) and a read model reference may name a reducer. Earlier schemas and programmatic validators reject both. Exact member spellings are pinned by the admitting version's golden file, with an identical-source control that keeps the earlier version.

## Options considered

- **Admit everything Chronicle protects (stream-scoped reducers, joins, children).** Rejected by ruling.
- **Keep the strict shape and re-model KeldaKraft's reads.** Rejected: it leaves real models unguarded or unmodellable.
- **Select the version by the shapes used (chosen).** The version is chosen by whether a new-shape read exists inside an already explicit preamble, so no unchanged model moves. This differs from 0085's rejection of version selection by features, which concerned selecting protection itself; protection here is already an explicit opt-in.
- **Merge the new refusal keywords into existing ones.** Rejected: the published keyword is the author's fix guide, and Chronicle's stream and reducer reasons need distinct fixes.

## Default if unanswered

0017 and 0085 stay as they are. The strict shape remains the only admitted protected read, and the binder keeps refusing the new shapes with their current reasons.

## Timeline and scope

Holds until superseded. In scope after acceptance: the stream route form on a read and the per-stream model declaration (spelling settled at admission), the reducer admission, PLAY0781 keywords, the ESM version with golden and identical-source controls, both compilers, the evaluator's stream-aware dependency capture and its vectors (including a write to another stream, a write to another source, and a reducer conflict across streams), printer, Monaco, VS Code grammar, MCP and CLI descriptions, documentation, samples and the Cratis/AI issue.

Not in scope: `optional`/`advisory` reads (#308), composite keys beyond 0033 (#599), reaction reads (0006), stream-scoped reducers, joins and children.

## Verification

**Done when:** each admitted shape binds under the preamble to the admitting version; the same sources without a new-shape read keep earlier bytes and versions; v1 to the previous version goldens are byte-identical; every refused shape fails with the keyword in the table; the evaluator conflicts only for facts matching the extended dependency set.

**Verify by:** a golden and a source-backed corpus with identical-source controls; parser, binder and strict-reader specifications in both compilers for every admitted and refused shape; evaluator vectors for the three capture rules; a specification that holds the refusal table, `SemanticDecisionReadRefusalKeywords` and the documentation equal.

## Consequences

KeldaKraft's stream and reducer reads can be modelled and guarded, and the refusal reasons track Chronicle's. The cost is one more ESM version, new PLAY0781 keywords in every surface, and a stream-aware evaluator. Joins, children and singleton views stay refused and must be re-modelled.

Consumer follow-ups, filed with the implementation under 0004: Stage (render to `AdmitForStream<T>`, reducer reads and `[EventStream<T>]` models; reject targets that cannot protect), Arc#3298, Studio, the Cratis/AI corpus, KeldaKraft.

## Related issues

Screenplay: [#129](https://github.com/Cratis/Screenplay/issues/129), [#308](https://github.com/Cratis/Screenplay/issues/308), [#599](https://github.com/Cratis/Screenplay/issues/599), [#805](https://github.com/Cratis/Screenplay/issues/805), [#1007](https://github.com/Cratis/Screenplay/issues/1007). Decisions: 0017, 0033, 0085, 0194.
