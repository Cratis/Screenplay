---
title: "Cratis Screenplay specifications: check modeled behavior"
description: "A Screenplay specification checks a slice's behavior with Given/When/Then scenarios. Set up history, perform an action and assert facts, state or refusals."
---

# Specifications

A Cratis Screenplay specification checks a slice's behavior against a concrete scenario. Use `given` to establish history or state, `when` to perform an action, and `then` to assert the facts, state or refusal you expect. For a read-only check, omit the action and assert the established state.

Keep the `specification` inside the slice it describes, beside its commands, events and projections. Start with one accepted request, then add a refusal or missing-result case. The [example](#example) shows how the steps fit together; [query results](#query-results) covers reads. Each scenario exercises its own slice, not an end-to-end workflow across every slice in the application. To describe an ordered sequence across slices, use a [scenario](scenarios.md). Scenarios are an authoring preview.

The runner consumes an executable semantic model (ESM), the normalized behavior contract produced from the source. Accepted syntax alone does not prove the runner can execute a construct.

Run scenarios with [`screenplay specs`](tool.md#run-the-models-specifications) or the read-only MCP [`run-specifications`](mcp/reference.md#execute-specifications) tool. Both use the in-memory reference evaluator; binding alone does not tell you whether a scenario passes.

## Persona callers

Name a top-level persona instead of repeating its policy witness:

```screenplay
policy IsAccountant
  require role "Accountant"
persona Accountant
  policy IsAccountant
module Billing
  feature Invoices
    slice StateChange RegisterInvoice
      command RegisterInvoice
        invoiceNumber String
        authorize IsAccountant
        produces InvoiceRegistered
          invoiceNumber = invoiceNumber
      event InvoiceRegistered
        invoiceNumber String
      specification RegisteringAsAnAccountant
        given caller as Accountant
        when RegisterInvoice invoiceNumber = "INV-42"
        then InvoiceRegistered invoiceNumber = "INV-42"
```

Unknown or malformed references and body lines report `PLAY0572`. If synthesis is refused, binding reports `PLAY0573` with the persona, policy, refusal reason and explicit-caller remedy. This is not a runtime unsupported outcome. Inspect the selected roles and claims in hover or MCP's persona `caller` view. A persona-backed denial scenario uses the same form with `then denied`.

## Named case tables

Use a table when scenarios share their steps but differ in concrete inputs or expected messages:

```screenplay
specification RecordingAmounts
  parameter amount Int
  case Small amount = 10
  case Large
    amount = 100
  when Record amount = case.amount
  then Recorded amount = case.amount
```

A table declares typed `parameter` values and at least one named `case`. Every case assigns every parameter exactly once, inline or indented. Values are concrete literals, single-line objects or lists; a case cannot name an example, use mapping expressions, `$` values or another case reference. `optional` permits literal `null`, not an omitted assignment or a default. Unused parameters warn with `PLAY0588`.

`case.<parameter>` fills a whole specification value position. It is substituted **after** example resolution and step overrides. Parameter and target types must match, or be a concept and its underlying primitive in either direction. An optional parameter can feed only an optional target. Every row value, including unused parameters, follows ordinary fixture normalization; substituted values still follow the target's ordinary admission rules.

Use references in step assignments, generated fixtures, query arguments and results, `for` values, absent read-model keys, or `streamId = case.<parameter>` inside a restated route. An event's `for` target is inferred from that event's producers (or its declared routed source identifier), not the command under test. Unrouted history without one producer destination type can use a [projected identity type](#event-sources-without-one-producing-command). Outbound event projections count as producers and inherit the source types of the facts they fold; an `every` scope considers all producible facts. Inference requires one distinct type; unknown or ambiguous sources are not guessed. This includes transitive publication and also applies to `when append` without a command action. `when trigger` assignments use the declared trigger's data types. Standalone specification documents retain primitive and structural checks, including known String error-message targets. Concept and composite parameter types whose declarations are unavailable remain unknown, as do declaration-dependent targets; parsing never treats the missing owning application as an empty declaration inventory. `then error case.reason` takes a String parameter; a value such as `"$strings.nameRequired"` retains its symbolic-message meaning. References cannot replace callers, redelivery locators, clocks, declaration names, step kinds or members inside structured literals. Pass the whole object or list instead.

Each row runs independently as `<Specification>_<Case>`, in case order, inheriting the table description. Derived names must not collide with other specifications or derived names in the same scope. The executable bytes and revision match hand-written specifications with those names; the table is authoring syntax, not a new executable-model version. The board titles cards `<Specification> — <Case>`.

A table address selects all rows in `run-specifications` scope and `screenplay specs --filter`; a derived address selects one. Source-bound failures start with `Case '<Case>' of '<Specification>':`. MCP's specification `cases` view pages names, effective addresses, locations and values; `find-fixtures` accepts the table or effective address and an optional `case` filter, with case-parameter provenance.

For C# consumers, `SpecificationExamples.ExpandAll(specification, application, scope)` returns every effective case. The singular `Expand` refuses tables with `PLAY0589`. `EffectiveSpecification.Case`, the `Case` value origin and `CaseParameter` retain source provenance. TypeScript's effective expansion exposes `table` and `case` on each pair.

## Authoring descriptions

Add one `description` to state which rule or case a specification witnesses. Use `description "<text>"` for one line, or a fenced `text` block for several lines. The field is report-only (`PLAY0270`): it does not change execution or executable-model bytes. Specifications do not accept `documentation`; put longer modeling reasoning on the owning slice. See [Descriptions and documentation](slices.md#descriptions-and-documentation).

```screenplay
specification RejectingAnEmptyName
  description "Witnesses that a project must have a name"
  when RenameProject
    name = ""
  then error "A name is required"
```

## Syntax

```screenplay
specification <Name>
  [description "<rule or case>"]
  [file <path>]
  given <EventType>
    [for <event-source-value>]
    <property> = <value>
  given readmodel <ReadModelType>
    <property> = <value>
  given caller
    authenticated
    role "<role>"
    claim "<type>" = "<value>"
  given identity
    subject "<audit subject>"
    name "<audit display name>"
    userName "<audit user name>"
  given clock "<ISO 8601 instant>"
  given capture <Capture>
    <field> = <value>
  when <CommandType>
    [for <event-source-value>]
    <property> = <value>
  when append <EventType>
    [for <event-source-value>]
    <property> = <value>
  when redelivered <EventType> to <Reaction>
    [for <event-source-value>]
    [<property> = <value> ...]
  when clock "<ISO 8601 instant>"
  when trigger <Trigger>
    <value> = <value>
  when capture <Capture>
    <field> = <value>
  when query <Query>
    <argument> = <value>
  then no events
  then events in any order
  then <EventType>
    [for <event-source-value>]
    <property> = <value>
  then readmodel <ReadModelType> [exactly]
    <property> = <value>
  then no readmodel <ReadModelType> for <key>
  then query <Query> [exactly]
    arguments
      <argument> = <value>
    result
      <property> = <value>
  then result [exactly]
    <property> = <value>
  then no result
  then error ["<message>"]
  then denied
```

- `given <EventType>` — zero or more. Establishes prior state by replaying events onto the slice's event source before the command runs. Without `for`, the event belongs to the event source the specification acts on; see [Givens without an event source](#givens-without-an-event-source).
- `given readmodel <ReadModelType>` — zero or more. Establishes prior read model state directly, for scenarios where expressing the state as events would be noise.
- `given caller` or `given caller as <Persona>` — zero or one, never both. The explicit block states authentication, roles, and repeatable claim values. For caller-sourced query keys use `id "subject"` or, from ESM v83, `userName "alice"`. A user name is distinct from the caller id and from claims. Use `claim "groups" = "FinanceTeam"` to supply [group membership](groups.md). The persona form has no body and expands into an authenticated deterministic witness satisfying every persona policy; see [persona synthesis](personas.md#persona-callers-in-specifications). Either form satisfies the caller requirement for an authorized scenario (`PLAY0389`). It supplies no actor to reaction invocations.
- [`given identity`](#given-identity) — zero or one. Supplies synthetic audit values for the action, independently of the caller.
- `when <CommandType>` or `when append <EventType>` — at most one action. Append directly establishes an event occurrence, checks append-time constraints, projects it, then checks read models and queries; it does not run a command. Without `when`, provide at least one `then readmodel`, `then no readmodel`, or `then query`; `then` events require an action (`PLAY0352`). Errors also require an action except for one queried call asserting a Validation rejection from ESM v18.
- `when redelivered <EventType> to <Reaction>` — selects exactly one given event occurrence for one compatible event-trigger reaction. It participates in the same one-action rule and selects ESM v17. See [Redelivery specifications](#redelivery-specifications).
- `then <EventType>` — zero or more. Compares the complete set of new facts, in authored order by default. From ESM v6, `when append` excludes the action's appended fact: asserted events compare the facts its reactions appended. Omit them to check only projected state or queries, or use `then no events` to assert explicitly that nothing followed.
- `then no events` — once per specification, with no children. Selects ESM v17 and asserts that the action and its reaction cascade appended no new facts. After `when append`, it excludes the action's appended fact and asserts that nothing followed it. It counts as a success outcome and can accompany read-model, query or response assertions, but not event expectations, `then events in any order`, errors or denial (`PLAY0545`). An outcome-less specification still does not bind; omission is not an explicit no-event assertion.
- `then events in any order` — once per specification. Compares all asserted events by event type, payload, and optional source without regard to order, still requiring the exact number of new facts. Without it, order matters.
- `then readmodel <ReadModelType> [exactly]` — zero or more. The read model state after projection. By default, only asserted properties need match; `exactly` also disallows unasserted properties.
- `then no readmodel <ReadModelType> for <key>` — zero or more. Asserts that precisely the keyed instance is absent, not that it exists with empty or null properties, and not that a query result is empty. The concrete key is required and type-checked against the view identifier. It has no children or `exactly` qualifier. Presence and absence for the same view and key conflict.
- `then query <Query> [exactly]` — zero or more. The name resolves like other references: the specification's own slice first, then the enclosing feature, module and document, or a qualified name; two queries with the same name elsewhere are an ambiguity (`PLAY0198`) only when this reference cannot pick one. Executes the named query with the authored `arguments` and compares its `result` blocks without regard to order, matching each row by read model and instance key. By default, rows match asserted properties as a subset; `exactly` requires all properties to match. Row count is always exact. No `result` blocks means the query is expected to return nothing, unless the specification asserts `then denied` or a query Validation rejection with `then error`.
- `then denied` — zero or one. Expects the typed `Unauthorized` rejection, not a validation or constraint error. For a read-only query, declare one `then query` with arguments and no `result`, followed by `then denied`; for a command, do not combine it with any success or error outcome.
- `then error ["<message>"]` — zero or one. An expected rejection, with no success outcomes in the same specification. See [Rejections](#rejections).
- `file <path>` — zero or one. The repository relative file the specification is realized by. See [File references](file-references.md).
- `for <event-source-value>` — zero or one inside an event `given`, the command `when`, an event `then`, or an event `when append`. It identifies occurrence context rather than an event payload property.

Without a routing line, a `for` assertion selects ESM v2 (language and semantics `2.0`, canonical JSON `schemaVersion: 2`). `given` establishes a fact on that event source; `then` checks both the event payload and its event source. `when for` asserts the command's destination and supplies a deterministic identity when allocation is needed; `when append` with `for` supplies the occurrence source and selects v2 under the same rule. The value must be a concrete scalar of the event's unambiguous identity type (or the command under test for `when for`). When every producer of an event uses the same type, `given` and `when append` accept that type in every slice. For a command that produces the event `for <property>`, it is the type of that property, whether or not the property is the command's identifier. A `StateView` slice can use `when append … for` to specify an event declared in a different slice when its producers or a root read-model projection supply that type. This lets a constraint specification establish a claim on one source and attempt the same value on another. A consumer pinned to ESM v1 must explicitly opt in to v2 before accepting such a model.

### Event sources without one producing command

An unrouted event does not need a producing command to appear in `given … for` or `when append … for`. When its producers do not supply one distinct destination type, a root read-model projection can supply the identity type instead:

- The projection consumes the event using its own event-source identity: the default key or explicit `$eventSourceId`, not an event payload property.
- Every matching root projection has exactly one required scalar read-model key, and all those keys have the same type. A query's `by` property can identify that key.
- The `for` value is a concrete literal compatible with that type. Protected (`pii` or `secret`), optional, collection, structured, missing or conflicting identity types remain refused.

For example, a view that projects `DayOpened` and `SlotTaken` into a `DayView` keyed by a String day ID can establish both facts with `for "2026-11-10"`, even if neither event has a producing command. Both facts fold into that day's instance, so a `SlotTaken` transition that increments a counter updates the row established by `DayOpened`. Initialize required counter properties when establishing the row.

One existing producer destination type still takes precedence; the projection does not reinterpret it. Named event examples and `for case.<parameter>` use the same inference, including when a case overrides an example. Parameter-target validation checks the projected identity type before substituting concrete case values: an optional parameter cannot supply a required identity, even when a particular row contains non-null text. When no identity type can be determined, `PLAY0273` names the event and asks for a projection keyed on the event source or a producing command with a required scalar destination. This changes neither the `for` syntax nor the selected ESM version. TypeScript preserves the same syntax; execution and semantic identity validation remain the .NET compiler's responsibility.

### Givens without an event source

A `given` event without `for` is fine: specifications assert behavior, and a slice usually has one event source. Such
a given is history of the event source the specification acts on (decision 0101):

- For `when <Command>`, that is the event source each fact the command appends goes to. For
  `when append <Event> for <value>`, it is `<value>`. A sourceless `when append` and sourceless givens share one event
  source.
- A `unique event` constraint counts the given as already on that event source, so the command is refused. A
  `unique <property>` constraint treats the given's value as the command's own claim, so the command may claim it
  again. A given with a different `for` holds its value for that other event source. To test a competing
  `no overlap` claim, use `given <Event> for "<other booking id>"` in the same scope. A sourceless given
  instead shares the candidate's event source and is replaced, not compared.
- No identity is invented. Whenever a projection needs the identity of a sourceless given, regardless of the action,
  the specification is reported as `Unsupported` with capability `Projection`. That is a projection keyed on the
  event source, including the default key. Givens are projected before the action runs, so this holds for
  `when <Command>` and `when append` too, not only without an action.
- A runner that appends givens to real event streams, such as one against Chronicle, appends sourceless givens to
  the action's event source. Without one, it uses any one identity for all sourceless facts in the specification,
  different from every identity the specification states. When a projection needs a sourceless given's identity,
  the reference outcome is `Unsupported`, so there is no outcome to match.
- A projection keyed on a payload property that maps `$eventSourceId` from a sourceless given reads `null` in the
  reference evaluator, while such a runner reads the action's identity. Don't assert that value; state `for` on the
  given when it matters.

State `for` on the given when the command appends to more than one event source or an assertion depends on where the
given is. The executable model carries a sourceless given without an event source; nothing about it changes.

Property values (`<property> = <value>`) accept literals (including `null`) and the same mapping expressions as `produces` and `capture`. An object or a list is a [structured value](structured-values.md): the property name on its own line with the value as an indented block under it, or `<property> none` for an empty list. Screenplay has no JSON; `lines = [{"sku":"A-1"}]` is an error (`PLAY0833`).

```screenplay
when PlaceOrder
  orderId = "0f8fad5b-d9cb-469f-a165-70867728950e"
  lines
    item
      sku      = "A-1"
      quantity = 2
  tags none
```

Structured values are typed, not opaque expressions. Keys must name properties of the target's declared composite `type`; list items are checked against the element type. Unknown or imported shapes remain undecided. A value with the wrong object/list shape is an error.

Executable specification values must be concrete: literals, objects and lists. The ESM binds object members to the declared composite properties and list items to the element type, preserving authored list order. An empty list (`<property> none`) is valid for any collection property. Objects must supply every required member; optional members may be omitted. `null` is valid only for an optional read-model property (including nested properties). `null` in command or event values, even nested ones, is rejected (`PLAY0350`). To specify an omitted optional command input, leave the property out; [`produces when note != null`](commands.md#test-whether-a-property-was-supplied) records a fact only when it is supplied. In Chronicle, an optional fact is a separate event. To assert that an optional event property has no value, leave it out of the `then` event: the assertion passes when the property is absent or null, and fails when the event carries a value for it. Non-literal mapping expressions other than typed objects and lists are not portable specification values in ESM v1.

For example, if `OrderView` declares `lines Line[]`, `tags String[]`, and `note String optional`, and `Line` declares `sku String`, you can seed `lines` with one `item` whose `sku = "A-1"`, `tags none`, and `note = null` in a `given readmodel` block. A `then readmodel` may assert just the identifier and `lines`; the list must match in order.

## Typed specification examples

Use an example when several scenarios repeat the same command input, prior event or read-model state. Keep each scenario's action and outcome visible; an example is one typed instance, not a multi-step setup. Both compilers parse and preserve declarations and inline assignments. C# resolves and expands examples before executable binding. The executable model contains only the merged values, with the same bytes and revision as hand-expanded steps.

`example <Name> : <EventOrCommandOrReadModel>` declares one named, possibly partial fixture. Its body accepts property assignments, an optional `description`, an optional `for` value, and command `generated` fixtures. It cannot contain caller or clock fixtures or Given/When/Then steps. Declare examples at slice, feature, module or document level, or alongside specifications in a specification-only document.

An example may name an imported event, command or read model. Single-document validation defers unresolved imported types; the assembled application resolves them and checks their values, reporting `PLAY0520` if an example type still cannot be resolved.

An example reference occupies the ordinary name slot in `given`, `given readmodel`, `when`, `when append`, `then`, or `then readmodel [exactly]`. Names may be qualified. One concrete assignment may follow the name on the same line, including a structured object or list; other assignments stay indented. There is no `with` keyword.

This excerpt assumes `RegisterInvoice` declares `total` and `currency`, and `InvoiceRegistered` declares `total`. The example is partial: the step must supply any remaining required command inputs.

```screenplay
example AcmeInvoice : RegisterInvoice
  total = 1000
  currency = "EUR"

specification RegisteringAcme
  when AcmeInvoice total = 5000
    currency = "NOK"
  then InvoiceRegistered total = 5000
```

Here, `total = 5000` overrides `1000` inline, and the indented `currency = "NOK"` overrides `"EUR"`. Unchanged example values are inherited. A value supplied only by the step is authored, not an override, including a new `for` destination or `generated` fixture. Override a structured object or list as a whole; there is no recursive member merge. An indented `for` replaces the example's destination, and `generated` fixtures merge by property name. The same assignment spellings also work on ordinary type names without an example.

| Example kind | Supported step slots |
| --- | --- |
| Event | `given <Example>`, `when append <Example>`, `then <Example>` |
| Command | `when <Example>` |
| Read model | `given readmodel <Example>`, `then readmodel <Example> [exactly]` |

Examples share the type namespace: a name colliding with an event, command, read model, type, concept, or import is an error. The underlying type resolves in the example's declaration scope, not where it is used. Examples always use the current event generation and cannot inherit from another example. A step of the wrong kind reports a suggested corrected spelling. At executable binding, a `when` command must belong to the specification's own slice; a qualified command or example from another slice cannot select a same-named local command.

Syntax consumers can call `SpecificationExamples.Expand(application)` in `Cratis.Screenplay.Syntax.Specifications`. The result contains the effective application, authored/effective specification pairs, resolution diagnostics, and each step's effective values with `Authored`, `Example`, or `Override` provenance. Overrides retain the replaced expression; all expressions retain their source locations. Each event step also has an optional init-only `Route` (`EffectiveSpecificationRoute`), carrying the effective stream or no-stream node, its origin and the replaced example route. A missing route has no entry. The authored syntax is not changed. Check diagnostics before consuming the effective view. For a standalone specification, call `SpecificationExamples.Expand(specification, declarations, scope)`, supplying the owning application and its module/feature/slice scope segments; document-scoped examples are included automatically.

MCP `find-fixtures` reports those effective values, their origins and replaced values. Declaration search and details include `Example`; reference queries connect specification steps to the example and the example to its underlying type. Workspace rename proposals update example uses, underlying type references and specification names while preserving proven bindings. See the [MCP reference](mcp/reference.md#typed-specification-examples).

At binding, given events and read models, command inputs other than generated properties, appended events, and expected events must state every required property after expansion. An omitted optional property needs no assignment. Each missing required property reports `PLAY0524` at its step, naming the example when used. Partial examples are allowed, but a step must complete their required properties. No implicit fixture defaults are supplied. Expected read models keep subset matching unless `exactly` is authored; using an example does not change that rule.

Binding validates every stated example value, even in an unused example or one whose invalid value is overridden. Scalar types, enum membership, nested object completeness, null rules, generated UUID fixtures and `for` identities follow ordinary executable fixture admission. An unknown or ambiguous destination type refuses binding rather than inventing one. This does not require all top-level properties of a partial example to be supplied, execute validation rules, or make unsupported application behavior executable. Syntax acceptance alone is not semantic admission.

Source-bound reference execution uses `SemanticSpecificationRunner.Run(compilation, specificationId)`. Failed comparisons retain their original failure text and append the effective fixture values, their authored/example/override origins, and replaced values. The compilation owns the provenance sidecar; no sidecar enters ESM bytes. `Run(plan, specificationId)` remains available for ESM-only consumers, but cannot reconstruct source origins and does not invent them. Unsupported plan admission is a failed result, not a passing scenario.

Event examples may carry `stream Source.Stream` with a scalar id or composite part block, or `no stream`. A step inherits the route unless it states a replacement: the whole route is replaced, never just an id or part. `for` remains independent. A `then` may replace an inherited route with `no stream`; a `given` may replace inherited `no stream` with a route. There is no spelling to restore a wildcard route once an example states one. Command and read-model examples refuse routes with `PLAY0526`; a command's route belongs to its declaration, and read models have none. Top-level `stream = <value>` and `streamId = <value>` are payload assignments.

Declaration checks run once at the example, even if it is unused or every use overrides its route. Its `for` is typed by the route's source identifier, not by other producers of the event. Role checks use the effective route: inherited `no stream` on `given` or `when append` reports `PLAY0547` at the step, naming the example. Missing routed `for`, newly incompatible overridden `for`/route pairs (`PLAY0550`) and effective `then` contradictions (`PLAY0551`) are also reported at the step. An unchanged inherited pair reuses the declaration result without duplicate errors. Routed event examples are semantically admitted from ESM v8, including unused declarations; reference execution remains subject to capability admission.

TypeScript exports `expandSpecificationExamples(application)` from `@cratis/screenplay-compiler` for syntax consumers such as the event model board. It returns application syntax with resolved examples expanded into effective specification values without changing the authored application. For event-step provenance, `expandEffectiveSpecificationExamples(application)` returns the effective application and specification pairs whose event steps retain authored/example/override values and whole-route origins. Route overrides retain the replaced stream or no-stream node. This TypeScript view does not return resolution diagnostics; neither expansion API executes specifications.

Examples cannot supply callers, clocks or whole scenarios, and cannot be used in query results, `then result`, `then returns`, trigger or capture fixtures. Composite-value examples, inheritance and named setups are not supported; named case tables above cover repeated scenario shapes, while pipe-table outlines remain unsupported; structured values inside an event, command or read-model example are supported. There are no implicit defaults or unused/shadowing warnings.

Assign a property only once within each fixture or step. An inline assignment repeated in the indented body reports `PLAY0519`; a malformed example header reports `PLAY0518`. A declaration does not supply implicit defaults or change the step's matching mode. Unlike `seed`, an example declares specification data, not events to append when the application starts.

## Event routes

Specification `stream` and `no stream` statements select executable semantic model **v8**. The reference runner places routed history and appended facts, and compares explicitly stated routes. Specifications without these statements keep their existing semantics.

## Event tags

A `then` event states the tags it must carry with `tag <value>` lines, or states that it carries none with `no tags`:

```screenplay
then InvoiceRegistered
  for "9c858901-8a57-4791-81fe-4c455b099bc9"
  tag invoicing
  tag "billing"
```

The expectation is exact: the event's tags must equal the listed tags in order, duplicates included. `no tags` asserts that the event carries none, and a `then` without either form leaves its tags unspecified. A value is an identifier or a string; a `$context` or `$env` expression is resolved when the event is appended and is not asserted. `tag` and `no tags` appear only under a `then` event, `no tags` cannot repeat or combine with `tag`, and the lines take no children; every violation reports `PLAY1148`. Tag expectations select executable semantic model **v55**; specifications without them keep their existing semantics.

A structured payload property named `tag` uses the existing keyword escape, `@tag`, to keep its value distinct from a tag expectation. For example, `@tag none` is an empty payload list, while `tag none` asserts the tag named `none`. Scalar assignments remain `tag = "value"`. The printer preserves this distinction in specification steps and typed examples, including non-empty structured payloads.

An event occurrence in `given`, `when append` or `then` can name a source-owned stream:

```screenplay
domain Banking
eventsource Account
  identifier String
  stream Transactions
    streamId String
  stream Profile
module Accounts
  feature History
    slice StateView Recording
      event Recorded
        amount Decimal
      specification ReadingAnotherPartition
        given Recorded
          for "other"
          stream Account.Transactions
            streamId = "p-1:2026-10"
          amount = 100
        when append Recorded
          for "other"
          amount = 40
        then Recorded
          no stream
          amount = 40
```

The example seeds routed history, appends an unrouted fact and asserts that its route is absent. `Account` declares an `identifier String`, a keyed `Transactions` stream with `streamId String`, and an unkeyed `Profile` stream. `Source.Stream` resolves by exact names against the complete compilation input; ambiguity is refused rather than guessed.

- Put `stream`, `for` and payload lines in any order. An occurrence takes at most one `stream` or `no stream`, once. The printer places the route after `for` and before payload.
- A scalar keyed stream requires exactly one nested `streamId = <literal>` of its declared type. A composite stream instead requires a bare `streamId` header with every declared `<part> = <literal>` exactly once; unknown and duplicate parts are refused. Scalar and composite forms cannot substitute for each other; an unkeyed stream accepts neither. Text must be nonempty, well-formed Unicode NFC; non-NFC text and lone UTF-16 surrogates are refused, never repaired. Whitespace is accepted. Double-mode integer literals must be within ±9007199254740991; exact-mode integers have no formatter bound. These checks use the shared stream-id formatter for both scalar ids and composite parts. Text such as `"p-1:2026-10"` remains an opaque scalar id, never inferred parts.
- Composite contradiction checks compare each part by name under the same resolved stream using its canonical scalar formatting, not authored spelling or mapping order. UUID case variants compare equal; a difference in any known canonical part proves a contradiction. Command paths and unavailable imported types defer to execution. The executable comparison uses the same rule as the [canonical encoding contract](event-sources.md#canonical-stored-encoding).
- Routed `given` and `when append` require a concrete `for` literal of the named source's `identifier` type. A routed `then` may omit `for`. A source with no identifier needs exactly one known destination type across all event producers; otherwise declare an identifier on the source. Outbound event projections participate through the facts they fold, including all producible facts for an `every` scope. The prebinding check conservatively refuses fallback when a reaction, capture or other producer's destination cannot be determined from syntax.
- Routes belong to occurrences, not event types. Another producer with a different destination does not invalidate history on a source with its own identifier. An expected route or `for` type is refused only if it contradicts the command under test and that command is the event's only producer in the whole model; other producers, including invocation refusal branches, defer the comparison.
- `then`, redelivery locators and event examples accept `no stream`, asserting or selecting an unrouted occurrence. A `then` without either routing line leaves the route unspecified. `given` and `when append` without a route remain unrouted. `when <Command>` refuses both lines: its route belongs to the command declaration. Read-model and query steps do not take routes.
- On a stream with a [prefix](event-sources.md#stream-id-prefixes), state the key, not the stored id: the prefix is added for you.
- `stream = 5` and `streamId = 6` remain payload mappings at event level. Only the nested scalar mapping or named part block is route metadata. Source-only routes have no spelling yet.

See [event sources](event-sources.md) for source and stream declarations and [diagnostics](diagnostics.md) for `PLAY0547`–`PLAY0551`. Specifications without these new lines keep their existing diagnostics and executable semantics. Renaming an event preserves its occurrence routing metadata. MCP `propose-rename` repairs command and specification routes and migrates source/stream catalog entries atomically. Pin a stored name before renaming a declaration with stored events; an unpinned rename changes the stored route classification.

At ESM v8, `then events in any order` finds a one-to-one assignment between expectations and facts, so a wildcard expectation cannot steal the only fact matching an exact routed expectation. Earlier versions retain their existing greedy comparison. An explicit `no stream` requires an absent route, not a route filled with Chronicle defaults. Route comparisons do not change projections, constraint scope or query behavior.

## Rejections

A rejection comes in two forms, and the difference between them is real.

`then error "<message>"` says **rejected, for this reason** — a constraint violation, a validation message the specification is deliberately pinning down:

```screenplay
specification RejectingAnInvoiceWithNoLines
  when RegisterInvoice
    invoiceId = "9c858901-8a57-4791-81fe-4c455b099bc9"
  then error "An invoice must have at least one line"
```

Neither `then error` form asserts a validation severity. A bare `then error` matches a rejection other than authorization denial, and `then error "<message>"` also checks its message, regardless of whether the failed rule was marked `information`, `warning` or `error`. Use `then denied` for authorization denial. The specification grammar has no severity assertion; inspect the reference execution rejection's `ValidationFailures` when testing presentation metadata directly.

A bare `then error` says **rejected for a validation or constraint reason this specification does not name**. It never matches the `Unauthorized` category; use `then denied` for that. Most specifications are this kind — the reason lives in the specification's name, not in an assertion, and there is nothing in the behavior under test that names it:

```screenplay
specification RejectingAnInvoiceWhoseNumberIsAlreadyTaken
  given InvoiceRegistered
    invoiceNumber = "INV-000123"
  when RegisterInvoice
    invoiceNumber = "INV-000123"
  then error
```

An authorized scenario must declare an explicit `given caller` block. A read-only query scenario can assert denial by writing `then query <Query>` with its `arguments`, no `result` block, and `then denied`. The query declaration names the operation and `then denied` names its outcome. For example, a policy requiring role `Reviewer` can be checked with `given caller` containing `authenticated`, `role "Reviewer"`, and repeated `claim "department" = "Finance"` lines, followed by `then denied` when the role or claim does not satisfy the policy. A command or query guarded by an opaque policy predicate returns `SemanticUnsupported` (Authorization capability) naming the policy when its outcome matters. Neither `then denied` nor a successful query/event assertion can pass on that unknown result; a portable `and` denial or `or` allowance can settle a mixed gate without running the opaque predicate. The runner does not invent a caller if the block is absent: binding fails with `PLAY0389`. The one exception is a command or query gated only by an [anonymous policy](policies.md#public-commands-and-queries): it runs without a caller, so its scenario may omit the block. An unauthenticated caller may be stated explicitly with an empty `given caller` block.

To assert a localized rule's rejection, quote the key in the specification: `then error "$strings.invoices.validation.reasonRequired"`. Unlike a validation rule's `message` operand, the `then error` grammar accepts only quoted messages (or a bare `then error`), not `then error $strings.invoices.validation.reasonRequired`. The reference runner compares the symbolic key and requires the rejection's `MessageIsStringKey` marker; it never loads translated text. A realization resolves the key against the active locale's paired `.strings` file before displaying it. See [Internationalization](internationalization.md#executable-semantic-model-and-rejections).

Write the bare form rather than `then error ""`. An empty string reads as a reason someone left blank; the bare form says one was never stated. Choose either the bare or the quoted form for a specification: the executable model accepts exactly one rejection and no success outcomes. Both forms round-trip through the [printer](printing.md) unchanged — which is what keeps generated documents diffable.

## Given identity

Use `given identity` when a specification needs to prove who registered an invoice, appended an event,
or performed another audited action. It can sit alongside `given caller as` and `given clock`:

```screenplay
policy CanRegisterAccounts
  require role "BillingClerk"

persona BillingClerk
  policy CanRegisterAccounts

module Billing
  feature Accounts
    slice StateChange Registration
      command RegisterAccount
        accountNumber String identifier
        authorize CanRegisterAccounts
        produces AccountRegistered
          for accountNumber
          accountNumber = accountNumber
          registeredBy = $context.identity.name

      event AccountRegistered
        accountNumber String
        registeredBy String

      specification RegisteringRecordsTheClerk
        given caller as BillingClerk
        given identity
          subject "clerk-1"
          name "Ada Clerk"
          userName "ada"
        given clock "2026-01-05T09:00:00Z"
        when RegisterAccount
          accountNumber = "A-100"
        then AccountRegistered
          accountNumber = "A-100"
          registeredBy = "Ada Clerk"
```

The fixture may appear once, with at least one of `subject`, `name` or `userName` in any order. Each field is a
quoted string literal and may appear once. Expressions and case references are not allowed. An
omitted field supplies an empty string, not a default from the process or environment.

The audit fixture is not a caller. It never authenticates a scenario or changes authorization;
an unauthenticated scenario can declare it too. Neither the caller's claims nor a persona supply
it. Without the fixture, a clock alone leaves audit reads `Unsupported`; with neither fixture,
the request still has no occurrence data. A clock read still needs a clock.

The identity belongs to the command or `when append` and goes on those facts as `causedBy`. It
is not attached to `given` history and is not an authorization caller for reaction-invoked commands.
The fixture selects [ESM v85](esm/esm-v85.schema.json). See [context paths](context.md#reaching-the-context-declaratively).

## A specification states its own slice only

A specification runs only the slice that declares it. That slice's reactions, captures and outbound publications run; other slices' never do, so their facts cannot appear in `then`, read-model or query assertions, and `PLAY0285` refuses another slice's event as unreachable. A command's specification states the command's own events; the public event an outbound `Translate` slice publishes from them is stated in that slice's own `when append` specification:

```screenplay
specification SettingAPrice
  when SetProductPrice
    productId = "6f1f4a3e-0c0d-4c6a-9a41-3b6a1a0e1001"
    price = 59
  then ProductPriceSet
    price = 59
```

When the slice's reaction invokes a command another slice owns, that command is decided - its refusals reach the reaction's `on refused` branches - but its facts are that slice's and are not kept. The automation states the hand-over with `then invokes`, the command and the values it passes:

```screenplay
specification ClosingAPaidInvoice
  when append InvoicePaid
    invoiceId = "9c858901-8a57-4791-81fe-4c455b099bc9"
  then invokes CloseInvoice
    invoiceId = "9c858901-8a57-4791-81fe-4c455b099bc9"
    reason = "paid"
```

When a specification states at least one `then invokes`, the invocations the slice's reactions made must match them exactly in count and order (any order under `then events in any order`), comparing only the stated values. A refused invocation counts too. A specification that states none does not compare invocations. `then invokes` selects ESM v34. See decision 0115.

## Query results

A read model assertion proves that projected state exists. A query assertion proves that callers can actually retrieve the expected state through the declared read contract. State must not be used as an implicit query assertion because one read model can have several queries with different arguments and filtering.

```screenplay
specification LookingUpARegisteredProject
  when RegisterProject
    projectId = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
    name = "Screenplay"
  then query ProjectById
    arguments
      projectId = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
    result
      projectId = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
      name = "Screenplay"
```

Repeat `result` for a query that returns several items. Rows compare without regard to order, matched by read model and instance key. To assert that an optional or collection query returns nothing, omit `result`:

```screenplay
specification NotFindingAnUnknownProject
  when RegisterProject
    projectId = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
    name = "Screenplay"
  then query ProjectById
    arguments
      projectId = "00000000-0000-0000-0000-000000000000"
```

The query declaration already states its return read model. A `result` block asserts only the properties it states; the key can be omitted when the query `arguments` supply it. Result row count remains exact; collection row order does not matter. A missing asserted property does **not** match an asserted `null`: `null` matches only an explicitly present null value.

## Example

```screenplay
slice StateChange RegisterInvoice

  command RegisterInvoice
    invoiceId  InvoiceId
    customerId CustomerId

  event InvoiceRegistered
    invoiceId  InvoiceId
    customerId CustomerId

  specification RegisteringADraftInvoice
    given CustomerRegistered
      customerId = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
      name       = "Acme Corp"
    when RegisterInvoice
      invoiceId  = "9c858901-8a57-4791-81fe-4c455b099bc9"
      customerId = "3fa85f64-5717-4562-b3fc-2c963f66afa6"
    then InvoiceRegistered
      invoiceId  = "9c858901-8a57-4791-81fe-4c455b099bc9"
      customerId = "3fa85f64-5717-4562-b3fc-2c963f66afa6"

  specification RejectingAnInvoiceWithNoLines
    when RegisterInvoice
      invoiceId = "9c858901-8a57-4791-81fe-4c455b099bc9"
    then error "An invoice must have at least one line"
```

A then-event route assertion uses the producing event's effective route. A production override replaces the whole command route, including its stream id. Omitting a then route leaves routing unasserted. See [Production routes](event-sources.md#production-route-overrides).

## Read model state

When a scenario is really about derived state rather than events, `given readmodel` seeds the read model directly and `then readmodel` asserts what it should look like afterwards:

```screenplay
  specification SendingADraftInvoice
    given readmodel InvoiceListReadModel
      invoiceId = "9c858901-8a57-4791-81fe-4c455b099bc9"
      status    = "draft"
    when ChangeInvoiceStatus
      invoiceId = "9c858901-8a57-4791-81fe-4c455b099bc9"
      status    = "sent"
    then InvoiceSent
      invoiceId = "9c858901-8a57-4791-81fe-4c455b099bc9"
    then readmodel InvoiceListReadModel
      invoiceId = "9c858901-8a57-4791-81fe-4c455b099bc9"
      status = "sent"
```

`given readmodel` seeds a complete instance and must include the identifier property. `then readmodel` also must include the identifier to select the instance, but asserts only its stated properties. Explicit `key` properties replace inference. Without them, the identifier is inferred from the read model's keyed query or one unambiguous `*Id` property (see [Read models](readmodels.md#keys)). Fixtures for a composite key state every key property; omitting any part produces `PLAY0351`. A composite absence assertion uses an object with every named part. Flat composite views and their fixtures are admitted from ESM v27. Single-instance query results may infer omitted key parts from their arguments; collection result rows state every part. A stated result part that disagrees with the argument fails at execution, not binding. Additional properties in actual state do not fail a subset assertion. A missing asserted property is different from a present property with a `null` value.

A projection can remove one instance while another remains. For example, with `InvoiceView` keyed by `invoiceId` through a query `InvoiceById => InvoiceView optional` whose body declares `by invoiceId InvoiceId`, and a projection declaring `remove with InvoiceRemoved key invoiceId`:

```screenplay
specification RemovingOneOfTwoInvoices
  given readmodel InvoiceView
    invoiceId = "first"
  given readmodel InvoiceView
    invoiceId = "second"
  when append InvoiceRemoved
    invoiceId = "first"
  then no readmodel InvoiceView for "first"
  then readmodel InvoiceView
    invoiceId = "second"
```

The absence assertion selects ESM v5 (language and semantics `5.0`, canonical `schemaVersion: 5`); existing v1–v4 models retain their bytes and revisions. The reference runner compares both the view identity and the semantic key, so a surviving instance under another key does not fail the absence check. Opaque reducer-built read models still require a target provider: their absence returns typed `SemanticUnsupported`, not a passing assertion. ESM consumers must explicitly admit v5 before using it.

Typed workspace authoring binds each member of a composite absence key to the identifier type of the read model's keyed query. Safe authoring rejects a new key member that doesn't resolve, keeps existing unresolved members that the edit leaves unchanged, and accepts an explicit repair of a key member, an enclosing member or the keyed query's `by` identifier. Draft authoring accepts new unresolved key members and reports them as reference debt (`PLAY0198`). An edit that would silently change what an existing key member binds to is refused in both modes: a declaration edit, such as changing a property's type or removing the property, can repair an unresolved member but can't retarget or unbind a resolved one, so edit the assertion itself for that. A whole-document replacement in which an unresolved absence assertion can't be matched to exactly one original is also refused in both modes. Renaming a composite-type property also renames the absence-key members bound to it. A rename is refused while any absence key in the workspace is unresolved; repair the key first.

You can omit `when` to check established state without running a command:

```screenplay
specification LookingUpAnExistingInvoice
  given readmodel InvoiceSummary
    invoiceId = "9c858901-8a57-4791-81fe-4c455b099bc9"
    status = "draft"
  then query InvoiceById
    arguments
      invoiceId = "9c858901-8a57-4791-81fe-4c455b099bc9"
    result
      status = "draft"
```

The reference runner establishes `given` events, projects them, applies complete `given readmodel` states, then queries and compares. A when-less specification may also assert `then readmodel` or `then no readmodel`, but not events. From ESM v18, exactly one queried call with one `then error` and no other outcomes asserts a Validation rejection. With a `when`, event, read-model and query assertions can be combined as needed. An appended event can also be rejected by an append-time constraint using `then error`. Before ESM v6, `then` events after `when append` equal the appended fact and nothing reacts to it; since ESM v6, the reactions it sets off run - see [Clocks, triggers and captures](#clocks-triggers-and-captures).

Query arguments name the request-supplied `by` parts and equality filters. Omit caller-sourced parts: supplying one reports `PLAY0468`. Provide `given caller` (`PLAY0389` if missing) with the required identity value, or assert `then denied` for a caller who lacks it. Both `then query … arguments` and `when query` report unknown, repeated or missing required arguments with `PLAY0468`. An optional filter may be omitted and then does not narrow; supplied `null` is refused. `by` and supplied filters combine with AND. The query, key and supplied filter values identify a call, so two unkeyed calls with different values may be asserted in one specification. Filters select ESM v14; see [Executable equality filters](queries.md#executable-equality-filters).

## Specifying a view built from events

A `StateView` slice turns events that already happened into a read model. Its specification says which events happened and what the view shows afterwards. Write the events as `given` lines, in the order they happened, and the outcome as `then readmodel`, with no `when`:

```screenplay
specification AReturnedBookIsBackOnTheShelf
  given BookAdded
    for "0f8fad5b-d9cb-469f-a165-70867728950e"
    title = "Introduction to Algorithms"
  given BookBorrowed
    for "0f8fad5b-d9cb-469f-a165-70867728950e"
  given BookReturned
    for "0f8fad5b-d9cb-469f-a165-70867728950e"
  then readmodel CatalogEntry
    bookId    = "0f8fad5b-d9cb-469f-a165-70867728950e"
    title     = "Introduction to Algorithms"
    available = true
```

This is the event modeling form of a view specification: given these events, then this state. The runner appends the `given` events in authored order, projects them, and compares the read model. Any number of events can be given; nothing runs a command.

To state what someone asking the view gets back, keep the same `given` events and add `when query` with `then result` (see [Performing a query](#performing-a-query)):

```screenplay
specification AskingForAReturnedBook
  given BookAdded
    for "0f8fad5b-d9cb-469f-a165-70867728950e"
    title = "Introduction to Algorithms"
  given BookBorrowed
    for "0f8fad5b-d9cb-469f-a165-70867728950e"
  given BookReturned
    for "0f8fad5b-d9cb-469f-a165-70867728950e"
  when query BookById
    bookId = "0f8fad5b-d9cb-469f-a165-70867728950e"
  then result
    available = true
```

Use `when append` only when the point of the specification is one particular event arriving on top of the history: the `given` events set the scene and the appended event is the one under test, as in the Library sample's `BorrowingTakesABookOffTheShelf`. A specification has at most one `when`, so a sequence of events always belongs in `given`.

## Performing a query

A view nothing builds from events - one a query's `performer` composes from somewhere else - has no command or event to act on. `when query` makes reading the action, and `then result` the outcome:

```screenplay
specification LookingUpTheEuroRate
  given readmodel ExchangeRate
    currency = "EUR"
    rate = 11.52
  when query ExchangeRateFor
    currency = "EUR"
  then result
    rate = 11.52
```

The lines under `when query` are its arguments, each a request-supplied `by` or `filter` parameter of the query (`PLAY0468` otherwise). Repeat `then result` for a query that returns several rows: their order does not matter, but each read-model/key pair and the exact row count must match. Add `exactly` to compare every property. `then no result` asserts a valid query returns nothing, `then denied` that the caller may not perform it, and `then error` that its concept argument rules reject it with Validation (ESM v18). A `when query` must assert an outcome (`PLAY0465`); a query rejection cannot accompany results, `then no result`, denial or other outcomes.

Pass a [matching filter](queries.md#search-filters) by name under `when query`, like any other filter. To specify an unfiltered search, omit the optional argument or pass `""`; both should return the full result set.

This says the same thing as `then query` with `arguments` and `result` blocks, and binds to the same executable model - choose whichever reads better. `when query` is the Given/When/Then reading: given this state, when someone asks, then this is what they get.

## Query validation rejections

A valid invoice number may find no invoice; an out-of-rule number is rejected before selecting any instance. From ESM v18, assert the latter with `then error`, optionally naming its message:

```screenplay
concept InvoiceNumber : String
  validate
    min 2 message "Invoice number is too short"
module Billing
  feature Invoices
    slice StateView Lookup
      readmodel Invoice
        number InvoiceNumber
      query GetInvoice => Invoice optional
        by number InvoiceNumber
      specification RejectingAMalformedNumber
        when query GetInvoice
          number = "A"
        then error "Invoice number is too short"
```

The equivalent spelling uses `then query GetInvoice` with an `arguments` block, no `result` block, and `then error`. There must be no action, exactly one queried call, exactly one error, and no result, no-result, denial or other outcome. Bare actionless `then error` without a query remains invalid. These fixtures are shape-checked while binding, not run against concept rules: the invalid argument is precisely what the scenario exercises.

This shape selects language and semantic `18.0` and `schemaVersion: 18`. It reuses one `thenQueries` entry with `results: []` and the existing `thenErrors` member. A model at v18 must use the shape, and a model below v18 refuses it. The runner requires exactly `Validation`; `Contract`, `Unauthorized`, `SemanticUnsupported` and a successful empty lookup do not pass. The optional message follows the same message and `$strings` comparison as a command error; command error behavior is unchanged. Query concept validation itself applies in every ESM version.

## Clocks, triggers and captures

Reactions run because time passes, because an application trigger fires, and captures run because a source record changes. Each has an action of its own:

```screenplay
specification ChasingAnOverdueInvoiceEveryMorning
  given clock "2026-10-05T07:00:00Z"
  given InvoiceMarkedOverdue
    for "9c858901-8a57-4791-81fe-4c455b099bc9"
    overdueAt = "2026-10-04T00:00:00Z"
  when clock "2026-10-05T08:00:00Z"
  then InvoiceReminderSent
    for "9c858901-8a57-4791-81fe-4c455b099bc9"
    reminderNumber = 2
```

| Form | Means |
| --- | --- |
| `given clock "<instant>"` | The scenario happens at this instant. `$context.occurred` and command `produces` clock mappings use it. At most once. |
| `when clock "<instant>"` | The clock reaches this instant, so every reaction scheduled with `every` or `at` that is due by then runs. |
| `when trigger <Trigger>` | A declared or registered application trigger fires, carrying the values beneath it. A value the trigger does not carry is a warning (`PLAY0466`). |
| `given capture <Capture>` | The last-seen record of a non-event capture's source for its typed key, so field changes and transitions have previous state to compare. Repeatable for different keys. |
| `when capture <Capture>` | A non-event capture sees this record of its source. The lines beneath are the record's fields, named as the source names them. |

An instant is ISO 8601 with an explicit offset or `Z`, such as `2026-10-05T08:00:00Z` (`PLAY0461` otherwise), so the same text means the same moment wherever the specification runs.

These forms, and the automation and translate slices whose reactions and captures they drive, bind to ESM v6 ([decision 0022](https://github.com/Cratis/Screenplay/blob/main/decisions/0022-esm-v6-time-triggers-captures-and-reactions-in-specifications.md)), and the reference runner executes them:

- **A specification runs its own slice only.** After a command, an append, a clock tick, a trigger or a capture record, each new fact runs the reactions, captures and outbound publications that the specification's own slice declares, and what those append runs them again, until nothing is left to react to. Other slices' reactions, captures and publications do not run. A command another slice owns is decided when this slice's reaction invokes it, so refusals and `on refused` branches behave as declared, but its events are that slice's and are not kept; state the hand-over with [`then invokes`](#invocation-expectations). `then` events compare every new fact of the slice, the action's and its reactions' ([decision 0115](https://github.com/Cratis/Screenplay/blob/main/decisions/0115-a-specification-runs-its-own-slice-only.md)).
- **An appended event is the action itself.** After `when append`, `then` events are what followed it - what reactions and captures appended - the way a command's `then` events are what it produced.
- **`given clock` fixes when the scenario happens.** Every command, append and reaction occurs at that instant; an occurrence a clock tick sets off occurs at the instant it fell due. A specification with `when clock` states `given clock` too, the instant the clock moves from. The clock states a time, not an audit identity. Command and append scenarios can state a separate [`given identity`](#given-identity).
- **The clock is UTC and exact.** Each `every` or `at` occurrence due after `given clock` and at or before `when clock` fires exactly once, in time order. An interval counts from the Unix epoch; a schedule's time of day is UTC.
- **Captures compare records.** `given capture` is the record a capture last saw for a key, and `when capture` the record it sees now. Numeric and text keys remain distinct. Nested objects and lists of objects in a record are a capture's `nested` record and `children`. Child identities must be present and unique in each collection; reordering does not create additions or removals.

**First observations are added only.** Without a `given capture` for the same capture and typed key, a record
has no previous state. `when added` holds; field-change guards, `and`/`or` and transitions do not. A given
for another key does not seed this one, and numeric and text keys stay distinct. The same rule applies at
child and nested level: a new child identity or a nested record whose earlier field was missing or null is
added only, even under a known root. Maps, expression guards and unguarded appends keep their meaning on
first records.

This aligns record captures with Chronicle and captures over events
([decision 0080](https://github.com/Cratis/Screenplay/blob/main/decisions/0080-treat-the-first-record-of-a-key-in-a-record-capture-as-added-only.md)).
If an existing specification expected a field-guarded append on a first record, either add a separate
`when added` append for that event and keep the field guard for updates, or supply `given capture` with the
same key's earlier state when the scenario means a modification. The runner reports missing expected events;
there is no new compiler diagnostic. The correction applies from ESM v6 without changing canonical bytes.

**Captures over events use event fixtures.** For `source events` (ESM v9 and later), write `given <Event>` and `when append <Event>` for a declared `from` event. The incoming event's required key identifies per-key state; givens overlay in authored order without appending, and the action overlays its own properties before root capture appends run. Omitted properties keep prior values; a carried null replaces a prior value. An optional `for` is non-empty, opaque text identifying the foreign source, without a local producer type or route. It does not replace the content key.

A first event is `added` only; field and transition guards require a modification, and an identical event appends nothing. Capture maps apply to both states, `$.field` reads mapped merged state and `$context.occurred` requires `given clock`. Reactions settle before delivery in capture semantic-identity order; each append settles its cascade. An empty text key is a contract failure, including before the action for an empty given key. Children/nested event-capture scopes and structured values used as scalars remain Unsupported. See [captures](captures.md#capturing-from-public-events) for the full contract and runtime limits.

`given capture` and `when capture` naming an event capture are compile errors (`PLAY0701`). Only a single-`from` capture has an automatic repair to the corresponding event fixture. Its key must be a required property on every source event (`PLAY0700`). Canonical models already carrying event-capture record fixtures stay valid but execute as Unsupported, including given records.

Reached reactions with a code body (`file` or an inline block) and reactions that never settle return `SemanticUnsupported` rather than a guessed outcome. Unrelated reactions and bodies excluded by `where` do not run. A later reaction failure retains earlier accepted facts; each invoked command remains atomic. The reference permits at most 1,000 new facts per scenario and 10,000 due occurrences per clock advance, failing closed at either limit. Clock occurrences are not fake input events, and capture sources are never contacted. A command a reaction invokes runs through its full pipeline with the reaction's declared system identity, or no caller when none is declared. Without an identity a gated command rejects, ending the scenario. This matches an unmarked Arc reactor: Arc supplies a system principal only to returned commands of a reactor carrying `[ExecuteCommandsAsSystem]`. Declare that path with [`runs as system role`](reactions.md#returned-command-identity), which selects released ESM v10. Its authentication and exact roles can satisfy a gate; claim conditions are unknown, including under `not`, and a final unknown denies. Authorization identity does not supply `$context.causedBy`, which remains unsupported in invocations. `given caller` still supplies no actor to reaction invocations. Without `runs as` or another later construct, these automation forms select language and semantics `6.0` (canonical `schemaVersion: 6`); models without them keep their bytes and revisions.

The compiler's command-outcome check follows the event reactions, invoked commands and outbound publications declared in the specification's own slice; an event only another slice produces is unreachable (`PLAY0285`). It defers an event's values to execution when that reachable chain may produce the event, including another occurrence of a type the initiating command produces. Unreachable reactions do not suppress a provable contradiction. This check does not prove reaction guards or termination; reached opaque effects also defer proof to execution.

In v6, projection arithmetic outside the reference numeric range returns `SemanticUnsupported`, not a contract rejection. The overflowing append contributes no fact or partial projection state, earlier accepted facts remain, and an overflowing command contributes none of its transaction. An unsupported result never satisfies `then error`.

Default `Startup` and `Shutdown` signals carry no values. If a host registration overrides either with values or an unknown shape, semantic binding rejects its use until a typed trigger declaration supplies an admitted shape; a matching name alone does not make it an empty built-in.

### Pinning a clock-mapped value

If `BorrowBook` maps `dueDate = today + 14 days`, pin the occurrence and assert the derived date:

```play
specification BorrowingABook
  given clock "2026-03-01T09:00:00Z"
  when BorrowBook
    for "00112233-4455-7677-8899-aabbccddeeff"
    bookId = "first-edition"
  then BookBorrowed
    dueDate = "2026-03-15"
```

See the [complete clock mapping fixture](fixtures/clock-mapping.play). No `dueDate` is passed to the command.

## Redelivery specifications

Recovery can deliver an existing fact to one reaction without appending another fact. `when redelivered` selects ESM v17. The reference establishes givens without firing reactions, delivers only to the named reaction, then settles the ordinary cascade. This example declares the event and its observer before selecting a given occurrence:

```screenplay
module Billing
  feature Claims
    slice Automation Recovery
      event Approved
        invoice String
      reaction Claimer
        when Approved
      specification Recovery
        given Approved
          invoice = "invoice-1"
        when redelivered Approved to Claimer
          invoice = "invoice-1"
        then no events
```

`to <Reaction>` is required. The reaction must resolve unambiguously and observe the stated event (`PLAY0544` otherwise). The optional `for`, every stated property value and an optional route narrow the effective, example-expanded given occurrences of that event. Duplicate occurrences remain separate candidates. **Exactly one** must match (`PLAY0543` otherwise); an empty body is sufficient when there is exactly one given fact of that event. This is the specification's sole action, not an additional step after a command or append. `then no events` asserts that the delivery produced nothing. A locator without a route treats routes as a wildcard. `stream Source.Stream` requires the same resolved source and stream with canonically equal ids; composite parts compare in declaration order, so mapping order and UUID case do not matter. `no stream` selects only unrouted givens. A locator's `for` stays optional; when stated beside a route it must match the source identifier type (`PLAY0550`). Malformed route lines use `PLAY0547`, and resolution or key-shape errors use `PLAY0549`, never the command-only `PLAY0548`.

Each `for`, payload and route comparison is true, false or unknown. A definite false rules out the candidate even if another comparison is unknown. The locator succeeds only with exactly one definitely true candidate and no unknown candidates. Otherwise `PLAY0543` asks you to use `for`, values, `stream` or `no stream`. Equivalent locators bind to the same reaction identity and zero-based given-event position. A given without `for` retains a null source; its producer supplies a source type, not a concrete locator identity.

[Decision 0030](https://github.com/Cratis/Screenplay/blob/main/decisions/0030-reaction-refusals-and-redelivery.md) defines the execution, admitted under [0074](https://github.com/Cratis/Screenplay/blob/main/decisions/0074-admit-no-event-assertions-and-redelivery-before-refusal-branches.md): establish givens without firing reactions, deliver the selected existing fact only to the named reaction, then settle the ordinary cascade. Do not append the fact again. New effects take the `given clock` instant, and event expectations compare all newly accepted facts. Delivery identity is the reaction paired with the selected given-fact position, not equality of event values as a runtime deduplication guarantee.

A `given caller` supplies no actor to a reaction invocation. Unhandled validation and constraint refusals remain assertable as `then error`; authorization denial uses `then denied`. Recovery redelivery is ordinary observation, not replay, and does not prove once-only external effects. Clock, application-trigger and capture repetition keep their existing action forms. Refusal branches execute from ESM v19; a handled acknowledgement can pass `then no events`, while branch productions and their cascades are new facts. See [Refusal branches](reactions.md#refusal-branches).

## Protected reads and atomic reaction batches

Use `then error` to check missing required decision state when the application declares `command reads protected` (ESM v25). The refusal is `Validation` with message `<ReadModel> '<key value>' does not exist.` unless the read declares `message "<text>"` or `message $strings.<key>`, which you then assert as `then error "<text>"` or `then error $strings.<key>` Authorization and property rules run first; derive/provide, requirements and mappings run after the presence check. If an invoked command rejects, its already accepted triggering fact remains in the world.

Ordinary Given/When/Then scenarios do not prove race handling: there is no specification construct for a competing write between Decide and Commit. The evaluator's [race fixture V1R2](interoperability.md#protected-command-read-race-vectors) covers that boundary separately. A rejected command never commits, and even a command producing no facts must check its dependencies. A settlement rejection with category `Constraint` takes precedence over a protected-read conflict; other settlement outcomes yield to a matching read conflict. A decision refused at decide time keeps that refusal, and an invalid prefix-extension is rejected before settlement.

With application-root `reaction batches atomic` (ESM v22), a failed direct or refusal-branch production batch contributes no facts or projection changes. `then error` checks rejection, not rollback; check resulting world or read-model state to establish what remains. `then no events` means accepted zero outcomes and cannot accompany an error. Use it for acknowledgement or a filtered trigger. Redelivery validates a new batch against the existing world without reappending the given fact; it adds no deduplication guarantee.

## Operation specifications (syntax-only)

Operation fixtures and assertions record intent, but the reference runner cannot execute them. Binding refuses them with `PLAY0268` because no supported ESM version admits them.

For a command producing declared [operations](operations.md), `given operation NotifyAccounting fails` requests a failure fixture, `then operation SendWelcomeEmail` asserts a requested operation with optional partial input values, and `then compensated SendWelcomeEmail` asserts declared compensation. Failure and compensation lines are leaves: they cannot have children. Requested-operation fields must be unique and have compatible concrete values, including quoted enum values. All references must resolve to the operation kind, not an event with the same spelling, and require a command action. Static checks do not prove reachability, rollback success or repeated-invocation matching.

The [complete source fixture](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/fixtures/operations.play) shows success and compensation intent with their declarations and command inputs. These assertions do not represent passing execution.

## Reference execution

Screenplay supplies a framework-neutral reference path for admitted semantic capabilities. It does not start Arc, Chronicle, a database, the filesystem, or a network service. It executes against an immutable in-memory world so Stage and rendered targets have one normalized behavior to match.

```mermaid
flowchart LR
    Source[".play document set"] --> Bind["bind to ESM"]
    Bind --> Plan["capability-admitted plan"]
    Plan --> Execute["validate → facts → projection → query"]
    Execute --> Trace["Accepted / Rejected / Conflict / Unsupported"]
    Trace --> Compare["compare specification outcomes"]
```

The minimum evaluator currently admits the RegisterProject-style vertical: declarative validation rules on command properties and concepts (`not empty`, `max`/`min`, the ordering and equality comparisons, `length ==`, and `all >`/`all >=` — see [what the executable model admits](commands.md#what-the-executable-model-admits)), unconditional and command-property-conditional event production, command-property `require` guards, literal append tags, optional snapshot lookup, collection queries with caller-supplied equality filters (ESM v14), and unordered query rows with subset property assertions. A failed rule rejects the command with the rule's message. Projections run with the reference semantics of Chronicle's projection engine - children, nested objects, update-only joins, `every` and `all`, removals and every mapping kind; see [Projections in the semantic model](projections/semantic-model.md). Unsupported reachable declarative capabilities block plan creation rather than producing a partial or stubbed execution. Opaque ESM v3 reducer transitions, rule predicates, code validations, and policy predicates are admitted to the plan; execution that needs them returns Unsupported instead of guessing their outcome.

```csharp
var semanticCompilation = semanticCompiler.Compile("Projects", documents);
var planCompilation = SemanticExecutionPlan.Compile(semanticCompilation.Value!.Model);
if (planCompilation.Success)
{
    var specificationId = planCompilation.Plan!.Specifications.Keys.First();
    var run = new SemanticSpecificationRunner().Run(planCompilation.Plan, specificationId);
}
```

For scoped work, use `SemanticExecutionPlan.Compile(model, selectedSlices)`, where `selectedSlices` contains the selected slice semantic identities. `Issues` still reports blocking issues; `UnselectedIssues` reports admission issues in other slices without preventing plan creation. Shared application-level issues always block. An empty selection admits only application-level declarations and reports every slice issue as unselected; an unknown slice is refused. The plan keeps the original model and revision. A specification that reaches a deferred command, query, or projection returns `SemanticUnsupported`, not guessed state. See the [execution plan API reference](interoperability.md#execution-plan-compilation).

Tags are append metadata: `then` event assertions compare payload properties and ignore tags unless explicitly asserted by a future tag-aware assertion contract. A command with all production conditions false is accepted with zero facts. A rejected execution returns the unchanged world. An accepted execution commits its facts and projected state once, then evaluates the requested queries against that tentative committed state. The same normalized specification run is the conformance input for Stage and generated applications.

## The specification vocabulary at a glance

| Construct | Meaning |
| --- | --- |
| `given <EventType>` | Prior state, established by one or more events before the command runs. |
| `given readmodel <ReadModelType>` | Prior read model state, established directly. |
| `given caller` | Explicit identity, roles, and repeated claims. |
| `when <CommandType>` | The command under test, with its property values. |
| `when append <EventType>` | Append an event occurrence, enforce constraints and project it; in v6, run its reaction consequences. |
| `when redelivered <EventType> to <Reaction>` | Deliver exactly one given occurrence to one event-trigger reaction, without appending it again (ESM v17). |
| `given clock "<instant>"` | The instant the scenario happens at. |
| `given capture <Capture>` | An earlier record of a non-event capture's source. Event captures use `given <Event>`. |
| `when clock "<instant>"` | The clock reaches an instant; scheduled reactions that are due run. |
| `when trigger <Trigger>` | An application trigger fires with the values it carries. |
| `when capture <Capture>` | A non-event capture sees one record of its source. Event captures use `when append <Event>`. |
| `when query <Query>` | Perform a query with its arguments. |
| `then result [exactly]` | One expected row of the performed query; repeat for several. |
| `then no result` | The performed query returns nothing. |
| `then no events` | Assert no new facts from the action and its cascade; after an append, exclude the action's fact (ESM v17). |
| `then events in any order` | Ignore order, but still require the exact set of new facts. |
| `exactly` on read model or query | Compare every property rather than the default subset. |
| `then <EventType>` | An expected new fact; if asserted, the full new fact set must match. |
| `then readmodel <ReadModelType>` | The read model state expected after the command. |
| `then query <Query>` | Unordered query rows for explicit arguments; no `result` means empty. |
| `arguments` | The values supplied to the query. |
| `result` | One expected query result; repeat for many. |
| `then error "<message>"` | A rejection, for the named reason. |
| `then error` | A validation or constraint rejection without a named reason. |
| `then denied` | A typed authorization denial (`Unauthorized`). |
| `then invokes <CommandType>` | An invocation the slice's own reactions make, with the stated values; when any is stated, every invocation must match (ESM v34). |
| `<property> = <value>` | A property value, using the same expression grammar as `produces`/`capture` mappings. |

## Pinning generated values for a reaction-invoked command

A reaction can invoke a command that generates a value, such as `shipmentId ShipmentId generated identifier`. The specification pins the value the invocation takes with `given generated <Command>.<property> = <value>`. The example's command is declared in the automation's own slice, so its event is one of the slice's facts:

```screenplay
specification ConfirmingAnOrderCreatesAShipment
  given generated CreateShipment.shipmentId = "11111111-1111-4111-8111-111111111111"
  when append OrderConfirmed
    orderId = "o1"
  then ShipmentCreated
    for "11111111-1111-4111-8111-111111111111"
    shipmentId = "11111111-1111-4111-8111-111111111111"
    orderId = "o1"
```

Each invocation of the command by a reaction takes the next value pinned for that command and property, in authored order; two invocations need two lines. The command and property must name a `generated` property, and the value is a concrete literal of its type. An invocation with nothing pinned stays unsupported (`IdentityAllocation`) rather than inventing a value, so a specification never passes by accident. The pinned values select language/semantic `30.0`; commands that a specification invokes directly keep `generated <property> = <value>` inside the `when` block.

## Invocation expectations

A specification runs its own slice only ([decision 0115](https://github.com/Cratis/Screenplay/blob/main/decisions/0115-a-specification-runs-its-own-slice-only.md)). When its reaction invokes a command another slice owns, the command is decided for its outcome but its events are not part of this slice's facts. State the invocation itself with `then invokes <Command>`, with the values it is expected to pass indented beneath it, like the values of a `then <Event>`:

```screenplay
specification ClosingAPaidInvoice
  when append InvoicePaid
    invoiceId = "9c858901-8a57-4791-81fe-4c455b099bc9"
  then invokes CloseInvoice
    invoiceId = "9c858901-8a57-4791-81fe-4c455b099bc9"
    reason = "paid"
```

The run records every invocation the slice's reactions make, in order, whether the command accepted or refused it and whether or not the slice owns the command. Once a specification states one `then invokes`, the recorded invocations must match the stated ones exactly in count and order; with `then events in any order` they match in any order. Only the stated values are compared, so a property left out is not checked. A specification that states no `then invokes` does not compare invocations. A stated invocation is a success outcome.

The command must exist, every value must name one of its non-generated properties with a literal of that property's type, and a reaction declared in the specification's own slice must invoke the command; otherwise the compiler reports `PLAY0816`. The statement selects language/semantic `34.0`.

## Ability answers

A reaction specification scripts what a [system's ability](systems.md#invoke-an-ability) answers while the reaction runs, then asserts the events and the call.

```play
given Carrier.BookPickup returns
  trackingNumber = "TRK-1"
given Carrier.BookPickup answers NoCapacity
given Carrier.BookPickup fails "carrier unavailable"
```

`returns` gives the returned fields, `answers` names a declared outcome and `fails` supplies the failure reason. An answer that names an ability, outcome or returned field the system does not declare is `PLAY1017`. When a branch reads a value the specification did not script, the specification is unsupported rather than guessing. `then invokes <System>.<Ability>` with the inputs asserts the call. Specifications of workflows and state machines assert `then invokes <System>.<Ability>` without values.

## Generated fixtures and return expectations

Generated fixtures and `then returns` select **ESM v7** and execute in the reference runner. They pin [generated values and responses](commands.md#generated-values-and-responses) separately from request inputs and emitted events. See the [complete fixture](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/fixtures/generated-responses.play).

```screenplay
specification RegisteringReturnsIdentifiers
  when RegisterProject
    for "11111111-1111-1111-1111-111111111111"
    generated receiptId = "22222222-2222-2222-2222-222222222222"
    name = "Apollo"
  then ProjectRegistered
    for "11111111-1111-1111-1111-111111111111"
    name = "Apollo"
  then returns
    receiptId = "22222222-2222-2222-2222-222222222222"
```

`for` supplies the generated identifier. An indented `generated <name> = <value>` supplies a nonidentifier generated command property, separately from request mappings. Do not put either on the `when` header. Ordinary `generated = <value>` remains an input mapping for a property named `generated`.

A scalar response uses `then returns <value>`; a record uses `then returns` with a nonempty subset of its named fields. The expectation must match the response shape and types. Values must be concrete literals or structured values, with no raw-expression fallback or trailing tokens. Duplicate, unknown, nongenerated or identifier fixture targets are rejected. A return expectation requires a command action, occurs at most once and cannot accompany `then error` or `then denied`; successful event/state assertions may coexist. The reference runner compares scalar values by semantic equality and records by the asserted subset, reporting differences in response field order. Optional absent sources yield `Null`; composites compare by property identity and arrays in order. `then returns` counts as a success outcome, but it does not relax event comparison: a command specification with no expected events still asserts that no facts were produced.

Missing fixtures are bindable. If execution reaches generation without every generated value supplied, it returns `Unsupported(IdentityAllocation)` and the specification never passes; it does not invent random values. Authorization denial and validation failure happen before generation and keep their own outcomes. A reaction-invoked response-only command runs and discards its response. Pin any generated values it needs with `given generated <Command>.<property> = <value>` (ESM v30); a reached invocation without the required pinned values returns `Unsupported(IdentityAllocation)`.

For a generated identifier, `for` travels in the generated-value channel, not the legacy event-source allocation channel. It does not assert that explicitly routed productions use that identifier; expected events assert their own destinations. For commands without generated identifiers, `when … for` keeps its existing destination assertion. A generated identifier with a reached plain legacy allocated production needs two separate channels, which source specifications cannot supply together, so that combination is `Unsupported(IdentityAllocation)`. Source fixtures and return expectations on generated UUID-backed values normalize accepted UUID spellings to lowercase hyphenated form; existing non-generated values are unchanged. Relational assertions without concrete fixtures remain deferred.

## Specifications inside state machines and workflows

A `specification` inside a `statemachine` or `workflow` states what entering a state or running a node does. `then invokes <Command>` says a command was invoked, in order, and `then starts <Workflow>` says a workflow was started. A workflow `outcome <Node> <outlet>` picks the outlet an action takes: `next`, `failed` or `refused`.

`then sends <Command>` still compiles and raises the deprecation warning `PLAY0397`; printing a document writes `then invokes`. See [State machines](statemachines.md) and [Workflows](workflows.md).

## Compiling specifications

Specifications compile as part of a full application document via `IScreenplayCompiler.Compile`, or standalone — source rooted at a `specification` declaration — via `IScreenplayCompiler.CompileSpecification`, mirroring `CompileProjection` for the [Projection Declaration Language](projections/index.md).
