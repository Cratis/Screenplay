---
title: Executable model JSON Schema
description: Download the JSON Schema for each released version of the Screenplay executable model, then validate ESM documents or generate types for them in any language.
---

## Read ESM documents outside .NET

The compiler turns a model into the canonical executable semantic model (ESM): one
JSON document whose shape is frozen per `schemaVersion`. To read, validate or
generate types for those documents in Node, Java, Python, Go or any other stack,
use the JSON Schema published for the version the document declares.

Each schema is a [JSON Schema draft 2020-12](https://json-schema.org/draft/2020-12)
document at a stable address:

```text
https://raw.githubusercontent.com/Cratis/Screenplay/main/Documentation/screenplay/esm/esm-v<major>.schema.json
https://raw.githubusercontent.com/Cratis/Screenplay/main/Documentation/screenplay/esm/esm-v<major>.<minor>.schema.json
```

A `.0` version uses the first form and a released minor the second; the `semanticVersion`
member of a document names the version. For example, a document with
`"semanticVersion": "41.0"` validates against
[`esm-v41.schema.json`](https://raw.githubusercontent.com/Cratis/Screenplay/main/Documentation/screenplay/esm/esm-v41.schema.json),
and one with `"semanticVersion": "37.1"` against
[`esm-v37.1.schema.json`](https://raw.githubusercontent.com/Cratis/Screenplay/main/Documentation/screenplay/esm/esm-v37.1.schema.json).
Each schema's `$id` is its download address. Schemas are published for every
released version from 1.0 on; version 39 was never released.

Projection text templates select [ESM v68](esm/esm-v68.schema.json). The `template` projection value carries an ordered, nonempty `parts` array. Each part contains either `text` or a `value` that reads a scalar event property, source identity, or admitted event context member. Strict readers reject misplaced or malformed templates, date-time holes, and literal interpolation openers. The [projection template contract](projections/semantic-model.md#template-lowering-and-formatting) describes the admission rules. Older schemas do not carry `parts` on projection values.

Clock value offsets select [ESM v69](esm/esm-v69.schema.json). A dynamic `clock.offset` is `{amountFrom: {property, read?}, sign, unit}` rather than the literal `{amount, unit}`. `property` is a semantic identity, `read` is the protected read alias when applicable, and `sign` is `1` or `-1`. An offset contains exactly one of these forms. Older schemas and literal offsets keep their previous shape; older readers must refuse the new version.

Condition arithmetic selects [ESM v70](esm/esm-v70.schema.json). The comparison's `left` is an operand with only `arithmetic`: an ordered array of at least two `{sign, operand}` terms. The first sign is `1`; subsequent signs are `1` or `-1`. Each term is an ordinary numeric property, protected read property (in `require` only), or literal operand. The right side keeps the ordinary single-operand form. Earlier schemas do not admit this member.

Query calendars select [ESM v72](esm/esm-v72.schema.json). A query can carry `calendar`, using the same `CommandCalendar` shape as commands: exactly one of `timeZone` or `contextMember`. It requires a clock operand in a tone or fixed row filter. Strict readers reject it below v72, and v72 requires at least one such calendar.

Interval constraints select [ESM v73](esm/esm-v73.schema.json). `nonOverlappingInterval` uses `target.properties` for the ordered scope key and `target.interval` for `start` and exactly one of `end` or `length`. A length has exactly one positive `amount` or an Int `property`, and a `unit` (`minute`, `hour` or `day`). Optional `constraint.buffer` holds one or both literal `before` and `after` lengths. Earlier readers must refuse these members and the kind. A scoped export requires v73 only while an interval constraint remains.

Chronicle has no append-time interval constraint. A runner must evaluate active claims and concurrency-scope the append to target and release event types, then re-decide or reject as `Concurrency` on conflict. See [interval semantics](constraints.md#intervals-that-must-not-overlap). Stage must realize the contract or refuse with `STAGE-ESM-014`; its sandbox must report the specifications as refused or unsupported, never passed.

Rehearsals select [ESM v74](esm/esm-v74.schema.json). `application.rehearsals` holds one object per declared rehearsal, ordered by name: `name`, an optional `description`, `grants` (the audience names it grants) and `suspends` (the `/`-separated module, feature or slice paths it suspends), both in declaration order. Strict readers reject it below v74. A model without rehearsals keeps its earlier version. The value a system setting has in a rehearsal is realization metadata and is not carried. See [rehearsals](rehearsals.md).

Role declarations select [ESM v78](esm/esm-v78.schema.json). `application.roles` holds one object per declared role, ordered by name: `name`, an optional `description`, `carries` (the names of the roles it carries, in declaration order: declared roles or `prefix:name` roles another system owns) and `operatorOnly`. Strict readers reject it below v78, and v78 requires at least one role. A model without roles keeps its earlier version and bytes. The declarations are metadata a host realizes as its role declarations; they do not change how a policy is decided. See [roles](roles.md).

Operation identities select [ESM v79](esm/esm-v79.schema.json). A slice lists the queries a performer answers in `performedQueries` (`id`, `name`, `readModel`, `cardinality`, `delivery`, `arguments` with `name`, `kind`, `type` and `optional`, and an optional `authorization`); the model never executes them. A graph query carries `id` and `declaringSlice`. The `id` is the operation identity an agent allowlist references. A model with neither kind keeps its earlier version and bytes.

Group declarations and membership policies select [ESM v80](esm/esm-v80.schema.json). `application.groups` is omitted when empty and otherwise contains `name` and optional `description`, ordered by name. A membership condition is `{"kind":"group","group":"<Name>"}`. Earlier versions do not admit either form; applications without either form keep their earlier versions and bytes. See [decision 0203](../../decisions/0203-group-declarations.md) and its canonical vector `full-esm-v80.json`.

An `identity` block selects [ESM v81](esm/esm-v81.schema.json). `application.identity` contains an optional description and details in declaration order. Each detail has `name`, `type` and a tagged `source`: `claim` names a claim, `query` references a declarative keyed query and its literal or token key, and `code` references an application-owned `IdentityDetailValue` requirement. An `identityDetail` expression carries its detail name and type; it is admitted only as a scalar command event mapping. A host that cannot resolve the details a command reads once per request, as the caller, must refuse the model; it must not reuse details from a prior request or from `/.cratis/me`. Earlier models keep their versions and bytes. See [decision 0204](../../decisions/0204-identity-block-admission.md) and `full-esm-v81.json`.

A root `from … key … update only` selects [ESM v82](esm/esm-v82.schema.json). The scoped `From` object adds optional final member `updateOnly`, which is serialized only as `true`. It requires a single event-property key, no parent key, and an existing row for a hit. A miss neither creates a row nor participates in backfill. Earlier readers reject the flag; v82 requires at least one such handler. See [decision 0205](../../decisions/0205-update-only-projection-handlers.md) and `full-esm-v82.json`.

Rehearsal access selects [ESM v77](esm/esm-v77.schema.json). A rehearsal may carry, between `description` and `grants`, `available` (its availability gates, the same requirement shape module and slice gates use), `policy` (the name of a declared policy over the caller alone) and `overrides`: an object with `permission` (`narrow` or `widen`), `available` (at least one gate naming who may override) and an optional `policy`. Each member is written only when declared, so a rehearsal without access keeps its v74 bytes. Strict readers reject them below v77, and v77 requires at least one rehearsal to declare one. See [who may use a rehearsal](rehearsals.md#who-may-use-a-rehearsal).

Fixed query row predicates select [ESM v71](esm/esm-v71.schema.json). A declarative unkeyed collection query may carry `where`, one existing `Condition` tree. Its comparisons read scalar properties of the returned read model; the right operand is a literal or a fixed `today` (`Date`) or `now` (`DateTime`) clock operand. No `amountFrom`, `dateOf` or arithmetic is admitted in `where`. Omit `where` for queries without a predicate. Existing query versions and canonical bytes are unchanged.

## Validate a document

This Node example validates a document with [Ajv](https://ajv.js.org):

```javascript
import Ajv2020 from "ajv/dist/2020.js";
import { readFile } from "node:fs/promises";

const document = JSON.parse(await readFile("model.esm.json", "utf8"));
const [major, minor] = document.semanticVersion.split(".");
const name = minor === "0" ? `esm-v${major}.schema.json` : `esm-v${major}.${minor}.schema.json`;
const schema = await (await fetch(`https://raw.githubusercontent.com/Cratis/Screenplay/main/Documentation/screenplay/esm/${name}`)).json();

const validate = new Ajv2020({ allowUnionTypes: true }).compile(schema);
console.log(validate(document) ? "valid" : validate.errors);
```

The schemas use type unions such as `["string", "null"]`, so Ajv's strict mode needs
`allowUnionTypes`.

## What the schema describes

A schema names every member a version writes, how objects nest, which members hold
arrays, and the JSON type of every value. Every object refuses members the version
does not write, so a document from another version fails rather than being read
partially. The envelope members `schema`, `schemaVersion`, `languageVersion`,
`semanticVersion`, `revision` and `application` are required, and `schemaVersion`
and `semanticVersion` must equal the schema's version.

A schema checks shape, not meaning. It does not check identifier formats, the
semantic revision, references between declarations or any rule the compiler
enforces. A document that validates is well-formed; only the Screenplay reader
admits it. Canonical documents omit members that have no value, so the schema does
not require members inside the application.

## Query row tones in v63

`Query.tones` carries the result field, ordered cases and optional fallback. Each case supplies a label, tone and bound condition; the fallback supplies only the label and tone. Earlier schemas do not accept this member.

## Protected read messages in v64

`Command.reads[].message` carries the authored refusal text, or a `$strings.<key>` reference, returned when no instance of the read model exists. Earlier schemas do not accept this member; a read without a message keeps its previous version and bytes.

## Matching query filters in v61

ESM v61 adds `match` to a query filter. It uses the existing condition shape with `contains` and `startsWith` comparisons joined by `and` or `or`. The filter's `property` is empty; comparisons reference a read-model property and the filter's argument. Match comparisons fold both operands to invariant lower case before comparing ordinally. Existing policy conditions and equality filters are unchanged. See [search filters](queries.md#search-filters).

## Graph projection ownership in v60

ESM v60 adds an optional `declaringSlice` identity to each graph projection,
after `edges` in canonical JSON. The compiler assigns the identity of the slice
that declares the projection, including a slice in a nested feature or the
default module. The slice's ordinary ancestry identifies its feature and module;
no names or separate scope fields are needed.

Newly compiled graph projections select v60. The identity must reference an
existing slice: dangling identities and references to other declarations are
refused. A v60 model contains at least one scoped graph projection. Earlier
models omit the member, read it as absent and round-trip without inventing an
owner. A scoped projection cannot be serialized as v59 or earlier.

Identity-aware comparison normalizes `declaringSlice` as a reference, not a
literal string. Reassigning catalog identities preserves equivalence, while
moving a projection to another slice changes its meaning. An unmapped reference
is refused rather than guessed.

## How the schemas are kept correct

The schemas are generated from the frozen ESM vocabulary the strict reader uses, so
they cannot describe a member the reader does not know. The build fails when:

- a published schema differs from what the generator produces for its version,
- a released version has no published schema, or a schema exists for a version that was not released, or
- any canonical ESM document in the repository, the full goldens and the
  canonical corpus included, does not validate against its version's schema.

In .NET, `EsmJsonSchema` in `Cratis.Screenplay.Semantics.Serialization` generates the
same text: `EsmJsonSchema.Versions` lists the published versions,
`EsmJsonSchema.FileName(version)` names the file and `EsmJsonSchema.For(version)`
returns the schema.

To see which slices changed between two versions of a model, rather than the whole
document, use the [per-slice change summary](model-comparison.md#group-changes-by-slice).

## Screens opened as dialogs (v84)

Navigation with `opens: "screen-dialog"` identifies the destination screen by semantic ID. Its optional `parameters` list carries `name`, the target query’s scalar `argument` ID, and `from`, the authored binding evaluated at open time. A keyed destination must bind each of its keys once. These navigation entries do not carry the page-navigation `by` member.

A renderer must open the target over the active screen without leaving it. `close dialog` dismisses only the innermost dialog and returns nothing. If a renderer cannot honor these semantics, it must refuse the model with a typed reason. Models without screen-dialog navigation keep their previous version and canonical bytes.

## Stream id prefixes (v89)

A model with a [stream id prefix](event-sources.md#stream-id-prefixes) selects
[ESM v89](esm/esm-v89.schema.json). An event stream then carries the optional `streamIdPrefix` string as its
last member. Command routes and specification routes keep their key values; the
stored id is the prefix followed by the canonical key, and the whole id must be
Unicode NFC. Consumers must refuse v89 if they cannot apply the prefix, rather
than store the key alone. Models without a prefix keep their previous version and
canonical bytes.

## Query day differences (v91)

A model with a [computed query field](queries.md#days-between-two-dates-esm-v91) selects
[ESM v91](esm/esm-v91.schema.json). The query then carries `computedFields` as its last member:

```json
"computedFields": [
  { "field": "daysLate", "from": { "property": "<semantic id>" }, "to": { "clock": "today" } }
]
```

Each date has exactly one of `property`, a scalar `Date` property of the returned read
model, and `clock`, whose only value is `today`. The value is `to` minus `from` in whole
calendar days, as an integer, and null when either date is missing. `today` is the local
date in the query's calendar, taken from the same instant as the query's filters and tones.

The field belongs to the answer. It is never part of a stored read model, an event or a
projection. A live query that reads `today` must answer again at each local date change.
Consumers must refuse v91 if they cannot answer the field. Models without a computed
field keep their previous version and canonical bytes.

## Time of day (v86)

A model that uses the [`Time`](concepts.md#time-of-day) primitive selects ESM v86.
The primitive discriminator is `"time"`, and every value is text in the form
`HH:mm:ss.fffffff`. Consumers must keep all seven fraction digits and must
refuse v86 rather than read a `Time` as another type. Models that do not use the
primitive keep their previous version and canonical bytes. The OpenAPI mapping
is `type: string` with a `pattern`, not `format: time`, which requires an offset.

## Caller user name in policy state conditions (v87)

A model with a policy that compares recorded state with `$identity.userName` selects ESM v87. The condition
operand is `{"callerUserName": true}`, beside the `{"callerId": true}` of v49, and carries nothing else.

Consumers must resolve it from the caller's user name, never from the identifier. They must deny a caller
whose user name is missing or empty before they combine the rest of the policy, so neither `!=`, `not` nor an
`or` branch can allow. A consumer that cannot do this must refuse v87. A `userName` on a caller fixture alone
does not select v87, and models without the operand keep their previous version and canonical bytes.

## Presence tests in production conditions (v88)

A model with a command production that tests whether an optional command property was supplied selects ESM
v88. The condition is an ordinary comparison: a property operand on the left, `equal` or `notEqual`, and a
`null` value operand on the right. There is no new member.

Consumers must decide the test before any comparison by type: an omitted value and `null` are both absent,
and `""` and an empty list are present. After a `notEqual` test, joined only by `and` to the rest of the
condition, a direct mapping in that production may fill a required event property from the optional command
property. No marker records this, so consumers derive it from the condition. A consumer that cannot do both
must refuse v88. A comparison with `null` in a production condition is refused below v88, and other
positions do not gain one. Models without the test keep their previous version and canonical bytes.

## Members of query-sourced identity details (v90)

A model with a command event mapping that reads one member of a query-sourced
[identity detail](identity.md#record-a-member-of-a-query-sourced-detail) selects
[ESM v90](esm/esm-v90.schema.json). The mapping source is the `identityDetail` expression of v81 with one more
member, `property`: the semantic id of a read-model property. `detail` still names the identity detail, and
`type` is the member's type, not the detail's.

Consumers must resolve the detail's row for the authenticated caller, once per request, and read that property
from it. An anonymous caller, an absent row or an absent member leaves an optional event property out and
rejects a required one. The reference evaluator refuses the command when a host-supplied row is not a composite
value, holds the mapped member more than once, or holds a property that the read model does not declare. A row
that lacks the mapped member counts as if the member were absent, even when the read model requires it. A
consumer that cannot resolve the row must refuse v90. Models that map no member keep their previous version and
canonical bytes.

## Specification audit identity (v85)

An explicit `given identity` selects [ESM v85](esm/esm-v85.schema.json). A
specification appends an optional `givenIdentity` object containing `subject`,
`name` and `userName` in that order. Fields omitted in source are empty strings
in the object. Without the fixture, `givenIdentity` is omitted and the model
retains its previous version and bytes. `givenCaller` remains independent.

## Declared read-model property order (v94)

Pass `SemanticCompilationOptions` with `RecordReadModelPropertyOrder` set to `true` to
`SemanticModelCompiler.Compile`, `SemanticModelCompiler.CompileAdmissible` or
`ScreenplayWorkspace.Create` to record the order. If the model has no read-model properties,
this option has no effect on the wire version. With the option off, versions, revisions and
bytes stay unchanged.

A read model writes `propertyOrder` after `properties` and before `stream`, if present.
The array contains every semantic property id of that read model exactly once, including its
key, in source declaration order. From v94, either every read model with properties carries
this member or none do. The member is valid even when its order matches the id order of the
canonical `properties` array. An absent member means the order was not recorded, except in
37.1, where absence means declaration order matches id order and writing that order is refused.
Earlier versions other than 37.1 refuse this member.

The member contributes to the canonical bytes and revision but does not affect evaluation.
A model that moves to v94 follows v94 evaluation rules. When a model leaves v1, replayed facts
need an occurrence context, and an allocated event source needs its declared identity type in
the request. The host supplies both.
