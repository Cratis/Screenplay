---
title: "Projections in the semantic model"
description: "Cratis Screenplay's semantic binder mirrors Chronicle projection behavior in a portable executable model, with explicit execution limits."
---

# Projections in the semantic model

A projection is written once, in the Projection Declaration Language, and read by two consumers. Cratis Chronicle compiles it with the Screenplay compiler and runs it. The Screenplay semantic binder turns it into the executable semantic model (ESM) that Stage, rendered applications and the reference evaluator share. This page explains how the two stay in agreement and where the semantic model deliberately stops.

Date values in projection state and keys remain text with ordinal equality. ESM v26's chronological Date/DateTime comparisons apply only to command conditions and command/property rules; they do not change projection key matching or specification `then` equality. DateTime command comparisons use UTC ticks rather than text ordering. Read paths and reaction `where` remain refused for date comparisons. See [command date comparisons](../commands.md#chronological-command-date-comparisons) and the [version contract](../interoperability.md#executable-semantic-model-versions).

## Chronicle is the semantic reference

The grammar belongs to Screenplay, and Chronicle uses the Screenplay parser as it is. What a projection *means* - which instance an event affects, what a join may create, what a removal removes - is decided by Chronicle's lowering (`ProjectionDefinitionSyntaxVisitor`), its validation (`ProjectionValidator`) and its engine. The semantic binder mirrors those rather than defining meaning of its own. Where these pages and Chronicle disagree, Chronicle is right and the page is wrong.

In practice that means:

- **For single-key read models, every block is legal at every level.** Chronicle lowers the projection body, a `children` body and a `nested` body with one recursive switch, so `join`, `every`, `all`, `remove with`, `remove via join` and `clear with` bind inside `children` and `nested` as well as at the top.
- **The default key is the event source.** A `from` block without a key, and one with `key $eventSourceId`, are the same declaration. The key is resolved from the event's inline key, then the block's key, then the event source - never from a `key` written directly on the projection.
- **`from A, B` is one transition per event**, and all of them share the block's mappings.
- **`clear x` and `x = null` are one operation**, and **`count` is `increment`.**
- **`set once x = v` writes only an empty target.** A target that is missing or null takes the value; one that holds a value keeps it (ESM v43, operation `setOnce`).
- **A children ordering is stored.** `insert first` adds a new child at the start and `sort by` sorts the collection, stably, when a child is added; an update never moves a child (ESM v43, `ordering` on the children). `insert last` is what a block without an ordering does and binds to no ordering.
- **Arithmetic is typed by the read model.** `add` and `subtract` convert both operands to the target property's type before the operation - a whole-number target rounds half to even - and a target with no value yet starts at zero. There are no arithmetic operators; `add … by` and `subtract … by` are the whole arithmetic surface.
- **A source with no value sets the target to null.**
- **Nested paths create what is missing.** `quantity.amount = amount` creates `quantity` if it is absent; `basis = quantity.basis` reads through a composite event property.

## The two shapes of a projection

A projection the original vertical can express - one or more `from` blocks keyed by an event property, setting read-model properties directly - keeps its flat shape, so everything that already reads it is unaffected:

```screenplay
projection ProjectSummaryProjection => ProjectSummary
  from ProjectRegistered key projectId
    name = name
```

Anything more - children, nested objects, joins, removals, `every` and `all`, variants, event-source, literal and composite keys, and every mapping kind - binds to a *scoped* shape. A scope holds one level's transitions, joins, child collections, nested objects, `every` mappings, removals and join removals, and a child collection or nested object carries a scope of its own:

```screenplay
projection OrderDetails => OrderView
  every
    lastSeen = $eventContext.occurred
    exclude children
  from OrderPlaced key orderId
    label = label
  join customer on customerId
    with CustomerRegistered
      customerName = name
  children lines identified by lineNumber
    from LineAdded key lineNumber
      parent orderId
      add subtotal by amount
      count quantity
    remove with LineRemoved key lineNumber
      parent orderId
  nested shipping
    from OrderShipped
      carrier = carrier
    clear with ShippingCleared
  remove with OrderCancelled key orderId
```

What a block means depends on the level it sits in. `remove with` deletes the instance at the top, removes one child inside `children`, and clears a nested object back to null inside `nested`. Keys inside `children` identify the child, and `parent` identifies the parent - the event source when it is left out. Inside `nested`, keys keep addressing the enclosing instance, because a nested object lives in the same document.

## Flat composite identities

A read model with two or more top-level scalar key properties always uses the scoped shape. Its root `from` and `remove with` blocks supply every part in an untyped key block. Canonical ESM writes these as `{kind: "parts", parts: [{property, value}]}`, ordered by property id, without a composite type. Declaration/display order is not identity. Each value compares under the existing semantic equality rules; Uuid values retain ordinal text comparison.

Creation seeds every key property, including with auto-map disabled. Mappings may also set those properties, but completion requires each one to equal its resolved key part. Removal deletes only the instance whose parts all match; a later `from` can recreate it. Other projection blocks and reducers on this shape remain `PLAY0268` until separately admitted. Compatible event-context parts bind, but the reference evaluator still reports `UnsupportedEventContext` for projection context values other than the event source identity; binding does not promise an executable reference plan.

A single-instance query writes `keyParts: [{id, name, type, keyProperty}]`, sorted by key-property id, instead of `argument` and `keyProperty`. Requests, state fixtures and absence assertions reuse composite values keyed by the read-model property ids. Query matching requires all key parts and supplied filters to match. Every supplied by-part value runs its concept rules after authorization, while fixtures and projected state receive type/shape/enum checks only. A part value that violates a concept can therefore bind in a specification and produce a Validation rejection at execution.

Only a model with a read model of this shape selects the new contract; single-key models retain their bytes and versions. Earlier readers and validators reject several identifiers, `keyParts` and `kind: "parts"`. Renderer realization is separate: a target that cannot look up a single instance by parts must refuse that query, not encode a private string key.

## Update-only root handlers

ESM v82 adds optional `updateOnly: true` to a scoped `From` transition after `mappings`. An event-property key selects an existing root row. A hit follows normal `from` mapping and ordinary join behavior; a miss does not create, defer or backfill. An ordinary `from` omits the flag. The Cratis target must refuse this form until Chronicle supports these semantics.

## Which instances an event affects

`SemanticAffectedProjectionInstances.GetAffectedInstances(projection)` (or its application-aware overload for unset child identities) derives read-only `SemanticAffectedProjectionInstance` records for Studio. Each record identifies the event contract (or `null` for the open `all` subscription), block kind, path from the read-model root, and matching shape. Flat and scoped `from` transitions and ordinary removals affect one by key, potentially deferred until a parent exists. Root `all` addresses one by event source. A root join updates *existing* instances whose `Property` equals the event source id (never creates); a child join and child `remove via join` match across parents on the child's identity (not the join's `on` property). `Path` identifies child collections and nested objects; `Key`, `FlatKey`, `Property` and `ParentKey` retain the operands needed to draw the relationship. A root `remove via join` is reported as `Unverified` rather than as a root deletion: Chronicle wires it as a child pull with no child collection. The affected-instance view currently omits joins inside `nested`, even though Chronicle 19.99.1 and the reference evaluator support them in root-level nested objects. Children and remove-via-join inside `nested`, and nested joins under children, remain unsupported by Chronicle. The projection-only overload reports an unset child identity as `Unverified` rather than guessing; the application-aware overload resolves the element property named like the ESM read-model identifier. Chronicle instead falls back to the root schema's `id`/`Id` key property. The Screenplay rule can differ only for hand-built or deserialized ESM, since the binder always supplies `identified by`. The view is derived, not authored, and never enters canonical ESM bytes. Reducers are keyed by event source only (decision 0002), not by a per-event list or an authored reducer key.

`ZeroOrOne` and `Many` on legacy *flat projection transitions* have no Chronicle routing meaning. A constructed or deserialized ESM exposes warning `PLAY0445` through `ExecutableSemanticModel.DeprecationDiagnostics`; the binder only creates `One`. These cardinalities remain in canonical ESM until the next ESM version. `SemanticQueryCardinality` is unchanged. A variant root join currently carries a key that the reference evaluator honours but Chronicle ignores in favour of the event source id; see Cratis/Chronicle#4165.

## Variants

A [variant group](variants.md) binds as one independent scoped projection per variant read model. Only the variant's `enters on` events can create an instance. Shared projection-level handlers merge before reclassification: all other `from` handlers become update-only joins correlated on the variant's identifier using the handler's event key (or event source identity). Sibling entering events remove the variant's instance by event source identity. The projection's ESM name/address is length-prefixed (`8:WorkItem:BacklogItem`) to keep each variant's semantic identity distinct; the read model is simply `BacklogItem`. This mirrors Chronicle's client SDK reclassifier. Chronicle's textual declaration-language visitor does not yet lower variants ([Cratis/Chronicle#4109](https://github.com/Cratis/Chronicle/issues/4109)).

## Joins, `every` and `all`

A join never creates an instance. At the root, when a joined event arrives, every existing instance whose `on` property equals the joined event's source is updated. Inside `children`, the child's identity is compared to the join key instead of `on`. At the root, when a `from` event sets the `on` property (or the root key), the latest joined event is read again, so a customer registered before the order still names it. The same applies inside root-level nested objects: a `from` mapping of the nested `on` property backfills the latest matching joined event into that object. A later joined event updates existing nested objects with a matching reference; it never creates a root instance. Inside `children`, backfill happens only when `on` equals the child's identity; joins inside nested objects under children remain unsupported. The identifier written directly after `join` is not part of the definition - Chronicle's lowering discards it.

`every` mappings run with each `from` and `join` event of their level. `all` does the same and additionally reaches event types no block names, keyed by the event source. Only a projection's own level can subscribe to every event type: Chronicle drops that flag below it, so `all` inside `children` or `nested` binds as `every` and reports warning `PLAY0380`.

An `automap` or `no automap` written on a joined event decides auto-mapping for that event alone, as it does in Chronicle; without one, the joined event follows the auto-map of the level the join sits in.

## Establishing a reference world from facts

`new SemanticEvaluator().EstablishWorld(plan, facts)` takes a capability-admitted `SemanticExecutionPlan` and an ordered `ImmutableArray<SemanticFact>`. It validates the entire fact history against the plan's event contracts before projecting it, then returns a `SemanticAccepted` whose `World.Facts` preserves occurrence order and whose `World.ReadModels` contains derived keyed instances in deterministic semantic-identity/key order. The accepted result carries the supplied facts, no query results and no command response: world establishment executes no command. Accepted command execution may carry an ESM v7 [response](../commands.md#generated-values-and-responses); only acceptance carries it. An empty array establishes an empty world. A default array, unknown event, malformed occurrence or payload returns `SemanticRejected` with category `Contract` and an unchanged empty world. ESM v2/v3 facts require a nonempty typed event-source identity matching the event's unambiguous declared producer destination type; ESM v1 facts may omit occurrence context; when a v1 fact supplies one, it must match the declared producer destination type too. Every tag must be nonempty text. A projection failure returns `SemanticUnsupported` with capability `Projection`. The public operation also returns `Unsupported` when a supplied event affects a reducer-backed read model: reducer transitions are opaque and cannot be replayed by the reference evaluator. Authored `given` events in specification runs share the validation and projection core, but retain two compatibility rules: a given event without an event source is carried without one even in v2/v3 and belongs to the event source the specification acts on (see [givens without an event source](../specifications.md#givens-without-an-event-source)), and observing an event alone does not make a specification unsupported unless it asserts or queries reducer-backed state. Supplied event sources still undergo declared-type validation. Explicit given read-model overrides are applied after establishment.

A child event whose parent does not yet exist stays pending in the reference world rather than failing the specification. After a later event projects, the evaluator retries pending children in arrival order until no more parents can be found. Resolving one child can make its grandchildren resolvable in the same pass. Mappings use the original event values and event-source context, including ancestor `every` mappings unless they exclude children. Pending children survive from `given` into `when` and across accepted commands. A parent that never arrives leaves its child absent; an ambiguous parent still fails closed.

When a flat root and child both handle the same event type, the evaluator uses the root handler's resolved key as the child's parent, matching Chronicle's current-event fallback. It does not implement the earlier-child-creation branch of `FindParentEvent` (`Source/Kernel/Core/Projections/Engine/KeyResolvers.cs:389-415` in Chronicle). For a shared event that updates a child created by a different event type, Chronicle can resolve that child's existing location through `TryResolveViaCreationEventSource`; the evaluator still uses the current parent handler's key. Do not use the evaluator as a conformance oracle for that self-referential shared-event shape.

This is **reference semantics**, not Chronicle replay. Chronicle's lowering, validation and engine decide runtime meaning (decision 0001); use Chronicle when rebuilding runtime state. This operation builds a world from the whole history. It does not execute reactions. To add facts to a world you already hold, use `ExtendWorld`.

## Extending a world with facts from outside

`new SemanticEvaluator().ExtendWorld(plan, world, facts)` adds facts that already hold in the log, such as facts another writer appended between a decision and its commit. It validates the new facts exactly as `EstablishWorld` does, then projects only those facts onto the world's read models and pending children, taking the world's facts as the prior history. It checks no constraint and publishes nothing, because the facts are already in the log. A fact that reaches a reducer returns `SemanticUnsupported`, as it does in `EstablishWorld`.

For a successfully established prefix `a` on the same plan, the world of `ExtendWorld(Establish(a), b)` equals the world of `Establish(a + b)`: the same facts, read models and pending children. The accepted result is not equal as a whole, because its `Facts` hold only `b`. A default array, an unknown event, a malformed occurrence or payload returns `SemanticRejected` with category `Contract`. Any failure returns the input world unchanged.

The extension facts are validated as public replay, so each must carry a typed event-source identity matching its event's declared producer type. Facts of a locally published public event have no producer type and are refused until that rule changes; extend with the facts of private events and imported public events.

The host loop that uses it, with the commit and the guarded write, is in [Append a settled command in a live host](../reactions.md#append-a-settled-command-in-a-live-host).

## Routed facts

Executable semantic model **v8** admits application-owned sources and streams, command routes, and specification routes. A routed `SemanticFact` carries `Route` with the stored `sourceKind`, `streamKind`, and the canonical encoded `streamId` when keyed. Stored names use the declaration's `id` pin when present, otherwise its name. Unrouted facts carry no route; the model never fills in Chronicle's `Default`, `All`, `"Default"` triple. Exactly `Default` is reserved as a stored source name.

World establishment resolves each supplied route to one declared source and its owned stream, strictly decodes its scalar or composite key, and validates the event-source identity against the source's declared identifier type. If the source has no identifier type, exactly one unambiguous producer destination type supplies the fallback. Routed history needs no producer when its source declares an identifier. Unknown, foreign, noncanonical or mistyped routes are contract rejections before projections observe them. A route classifies facts; it does not filter projections or change their keys, constraints, reducers, reactions or queries.

Command routes resolve once after declarative validation and requirements, before generation and productions. Formatting-only failures reject the failing command as `Contract` without allocation, append or response; authorization and validation retain precedence. Non-NFC or ill-formed direct inputs already fail request type validation. Arc computes stream ids before authorization, so its native ordering is not equivalent: a renderer must preserve this portable precedence. A later cascade failure keeps already accepted facts. See [event sources and streams](../event-sources.md#route-phase-and-failure) for mapping and formatting rules.

Catalog identities survive source/stream renames and file relocation. A source rename migrates its owned streams atomically, but an unpinned rename changes its stored name. Pin `id` before renaming a declaration with stored events. Models without event routes retain their existing versions, bytes and outcomes; consumers must explicitly admit the ESM v8 event routes contract rather than ignore its members.

## Template lowering and formatting

A template selects ESM v68. The source binder and strict contract reader reject templates that assign an enum property. Chronicle `19.224.0` is the first kernel release containing [#6677](https://github.com/Cratis/Chronicle/pull/6677). An older kernel does not evaluate the template.

| ESM part | Chronicle lowering |
| --- | --- |
| `text` | Emit literal text in position. Text cannot contain backticks or an interpolation opener (`${`), including across adjacent text parts. A hole cannot follow a backslash. For a template with no holes, lower to a string literal, or append an empty string hole when the stored resolver requires a hole. |
| Event property `value` | Resolve the property IDs to a source path and emit `${path}`. |
| Event source identity `value` | Emit `${$eventSourceId}`. |
| Event context `value` | Put the same expression as an ordinary context or `$causedBy` read inside the hole. |

| Resolved value | Rendered text |
| --- | --- |
| Text | Unchanged |
| Boolean | `true` or `false` |
| Number | Invariant culture; an absent required number formats as `0` |
| Null or absent optional value | Empty text |
| Date or UUID | Invariant scalar value |
| Concept based on an admitted scalar type | The format for the underlying type |

Date-times, including `$eventContext.occurred` and DateTime-based concepts, are not admitted in holes. Chronicle can render date-times in host-local time, so the result would not be portable. This restriction does not change ordinary date-time mappings.

## What stays out of the semantic model

Each of these is reported with a precise message rather than bound and ignored:

| Construct | Why |
| --- | --- |
| A bare `$causedBy` | It is the whole identity, not one value. `$causedBy.subject`, `.name` and `.userName` bind as `$eventContext.causedBy.<member>`. Paths through optional `onBehalfOf` are not admitted as portable scalar values. |
| `$eventContext.<path>` for a path Chronicle's event context does not have | Chronicle would throw when it builds the projection. The binder admits a small set of scalar paths until a shared event-context catalog replaces it. |
| String templates outside scalar text assignments in `from` or `join` | ESM v68 admits [templates](expressions.mdx#string-templates) only for `set` or `set once`, with supported scalar holes. |
| String templates in keys, and raw expressions in mappings and keys | They are not executable projection values. A typed composite key template fails source compilation with `PLAY0073`; the binder refuses template keys that reach it with `PLAY1203`. |
| A number or Boolean literal key | Chronicle reads any key literal other than text as a property path. Write `key literal "…"`. |
| `parent` outside `children` | Chronicle never reads it there. |
| A second `every` or `all` on one level | Chronicle keeps only the last at the top and merges them below; the semantic model admits one. |
| `include unmatched joins` | The compiler accepts it only in a root `all` block; the binder refuses it with `PLAY0268` (Cratis/Screenplay#1604). |
| `sequence` | Which event sequence a projection observes is a realization concern, not portable behavior. |
| Dynamic dictionary keys such as `counts.$eventContext.eventType.id` or `slots.$eventContent.slot`, and `remove <target>` | The semantic model has no dictionary-keyed target. |

Everything that binds is either executed by the reference evaluator or blocks its execution plan - it is never bound and then skipped. The evaluator does not execute a `remove via join` on a projection's own level (Chronicle's engine wires it as a child removal although these pages promise a delete), a child collection or `remove via join` inside a nested object, a join inside a nested object under children (Chronicle's engine does not wire these combinations), `all` beside removals or child levels, or event-context values other than the event source, which ESM v1 facts carry no occurrence context for. Specification events carry no event source in ESM v1 either, so a specification that builds an event-source-keyed projection from `given` events fails instead of guessing an identity.
