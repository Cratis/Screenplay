---
id: 0213
title: Admit property-path stream id mappings in a later ESM version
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

## Context

A stream id mapping may read a path into a command input, such as `streamId = input.period`, but only in authoring. Decision [0033](0033-composite-event-stream-ids.md) accepts "a command property path or a literal". Binding to the executable model refuses any path that contains `.` with `PLAY0268` (`Source/DotNET/Screenplay/Semantics/SemanticModelBinder.Routes.cs:63-79`). Decision [0036](0036-admit-event-sources-streams-and-command-routes.md) deferred paths because "they add a nullability case the runner would have to define". So a model that keys a stream by a member of a composite input cannot be executed or rendered ([Cratis/Screenplay#574](https://github.com/Cratis/Screenplay/issues/574)).

### What is already decided

On 2026-10-29 `woksin` [commented on #574](https://github.com/Cratis/Screenplay/issues/574#issuecomment-6503432561):

> Decision: Stream-id property paths must be statically required, with explicit pre-append rejection semantics.
>
> Reason: This keeps a missing intermediate value from becoming a runtime surprise.
>
> Next: Define the rejection semantics before a new ESM version admits this.

That sets the direction. It does not choose the rejection semantics, representation, terminal types or versioning details. Those are what this record proposes, and none of them is accepted.

### Behavior today

| Layer | Behavior |
|---|---|
| C# authoring | Resolves the path, folds optional and collection flags of every ancestor into the last member, and reports `PLAY0504` for an absent or incompatible source (`Parsing/EventSourceValidator.CommandRoutes.cs:178-201`, `Parsing/ConsistencyDeclarations.cs:238-246`). Compatibility is not judged when a type name is unknown. |
| TypeScript authoring | Folds the same two flags (`Source/Screenplay/Compiler/Parsing/EventSourceValidator.ts:101`). |
| Binder | Refuses every path with `PLAY0268`. A direct input that is generated, optional, a collection or of another type gets `PLAY0273` (`SemanticModelBinder.Routes.cs:72-75`). |
| ESM | A resolved expression holds one property id, so no path can be written (`SemanticValues.cs:434-437`). |
| Model validator | Accepts only a direct, required, non-generated scalar command property of the declared type, or a literal (`SemanticModelValidator.EventRoutes.cs:103-115`). |
| Reference runner | Validates the request's shape before validation rules and route resolution. A missing or null required member of a composite is refused there (`Execution/SemanticCommandExecution.cs:91-107`, `SemanticValueValidator.cs:111-115,216-219`). Routes are resolved before generation and productions (`SemanticCommandExecution.cs:224-254`). |

C# paths in this table without a prefix are under `Source/DotNET/Screenplay/` and, for the last four rows, its `Semantics/` folder.

## Decision

A later ESM version admits a command property path as the source of a scalar stream id or of a composite stream id part. The authored syntax does not change:

```screenplay
streamId = input.period
```

It applies wherever a command route is bound: the command route, a production's override, a possible event's route and a decision read's stream.

### Which paths are admitted

- The first segment is a command property that is not generated.
- Every segment, including the first and last, is required and is not a collection.
- Every segment before the last is of a composite `type`. A concept wraps one primitive and has no members to traverse.
- The last segment has exactly the declared stream id or part type. That type is within today's set: `String`, `Uuid`, a concept of either, or an `Int`-backed concept. Bare `Int`, enums and composite types stay refused, and `PLAY0515` still applies to `pii` and `secret` concepts.
- A path that cannot be proven to meet these rules, including one through an imported type of unknown shape, is refused.

Authoring keeps reporting `PLAY0504`. Binding reports `PLAY0273` for a path that authoring could not judge. No new diagnostic code is proposed.

### Missing or null segments

An admitted path is required by type, so a missing or null segment means the request is malformed. The outcome is the same for any segment:

1. Authorization is evaluated first and wins.
2. Request shape validation then returns `Rejected(Contract)`.
3. No validation rule runs, no route is resolved, nothing is generated or appended, and there is no response.

The route is never skipped, defaulted or shortened. This is the existing check for a malformed command value, so no new rejection category is needed. A runner that nevertheless reaches route resolution with an unreadable segment also returns `Rejected(Contract)`, with a message that contains no value.

A segment that is present but cannot be formatted, such as empty text or an `Int` outside the Double bound, keeps 0036's behavior: `Rejected(Contract)` at the route phase, after validation rules.

In a reaction-invoked command, the command's route failure behaves as 0036 defines: facts accepted earlier in the cascade are kept.

### Representation

A new expression kind, `propertyPath`, holds `root`, `source`, `target` (the first property's id) and `members` (a non-empty, ordered array of member property ids). It holds ids, not names. It is valid only in a command route's `streamId` and `streamIdParts`; the strict reader and model validator refuse it elsewhere, when `members` is empty, and below the admitting version. A direct input is still written as `resolved`.

The runner treats the first segment as a routed input wherever it treats a directly mapped input as one.

### Versioning

This is a new major ESM version, under decisions [0004](0004-admission-and-governance-of-portable-executable-semantics.md) and [0025](0025-allocate-esm-v7-to-responses-and-number-later-versions-at-admission.md). This record reserves no number; admission takes it. Only a model that binds a path selects that version. Other models keep their version, bytes, revision and outcomes, and published versions stay frozen ([0066](0066-published-esm-versions-are-frozen.md)).

## Options considered

- **Statically required paths and a new `propertyPath` kind (chosen).** It follows the ruling and reuses the existing request check. Every consumer has to implement one more expression kind.
- **Keep refusing paths.** No contract work, and a direct input is a usable workaround. The command's input shape then has to be flattened or duplicated to suit routing, and authoring goes on accepting what cannot execute.
- **Optional segments with a deterministic rejection.** More models would bind. It was offered nowhere in the ruling and contradicts "statically required".
- **Skip the route, or use `Default`, when a segment is missing.** The command would succeed and put facts in the wrong stream, and stored facts cannot be quietly moved.
- **A `Validation` rejection instead of `Contract`.** A client could show it beside a field. A missing required member is a shape breach already classed as `Contract`, and a route-specific category would make the outcome depend on what reads the member.
- **Add `members` to `resolved`.** A smaller schema change. A consumer that reads `root` and `target` and ignores the new member would route on the root value; a new kind makes it fail instead.
- **Store member names.** Easier to read, but a rename would break the reference and `resolved` already uses ids.
- **Let the renderer flatten paths without an ESM change.** The ESM could not express the path, so the runner and renderer could disagree.

## Default if unanswered

Paths stay accepted by authoring and refused by binding with `PLAY0268`. Affected models must route on a direct command input.

## Timeline and scope

Admission is scheduled only after this record is accepted. In scope: command-rooted paths in command-route stream ids. Out of scope: paths into events, read models, context values or specification fixtures (fixtures take literals), optional or collection segments, generated inputs, and new terminal types.

## Verification

**Done when:** a path mapping binds, runs and round-trips in the admitting version, and every model without one is byte-identical to before.

**Verify by:** specifications, goldens and corpus vectors covering a scalar path, composite parts, a path of more than two segments, missing and null segments, authorization winning over a malformed input, an unformattable terminal value, each refused path shape, strict reading below the admitting version, and unchanged frozen goldens.

## Consequences

- A command can keep a composite input and still key a stream by one of its members.
- Member ids in a route become dependencies: rename, removal, type and optionality changes to any segment must be seen by diagnostics and workspace tooling.
- Changing a segment to optional later stops the model binding.
- **Stage** has to render the new kind before it can accept the version. Its route renderer casts every non-literal source to `SemanticResolvedExpression` and names one command property (`Source/Rendering.Cratis/Semantics/SemanticCommandRouteRendering.cs:118-120`), and it detects scalar command stream ids by that same type (`Naming/GeneratedTypeNames.cs:247-248`). It must also refuse a null or absent segment with the reference outcome and keep authorization ahead of it. Checked at Stage commit `1fa5f6396`.
- **Arc** needs no change for this proposal. Its stream id templates read direct public properties only (`Source/DotNET/Chronicle/Commands/EventStreamIdTemplate.cs`, commit `b70204de7`), so a renderer has to compute a path value in generated code.
- **Chronicle** is unaffected: it receives the formatted stream id as it does today.
- Other ESM consumers must implement the kind or keep refusing the version.

## Open questions

- Is `Contract` the right outcome for a rendered HTTP application, and what status and body must a renderer produce for a missing segment? Arc's and Stage's handling of a null required member has not been tested.
- May a path pass through a member that carries personal or secret data while its terminal concept does not?
