---
title: "Cratis Screenplay queries: read application state"
description: "A Screenplay query reads a model without changing state. Declare its return shape, lookup keys, filters, authorization and snapshot or live delivery."
---

# Queries

A Cratis Screenplay query reads application state without changing it. Use one when a screen or caller needs a [read model](readmodels.md), either as a single instance or a collection written with `[]`.

Choose the result shape first. Add `by` to identify an instance or `filter` to narrow a collection, and declare the policies that authorize the read. A query answers once unless its return type is `observable`, which requests updates as the view changes. That declaration is a contract for the realizing host, not proof that every execution tool can deliver live updates.

For a query over projected state, start without a `performer`. Attach one when the result needs code or an external read; the reference evaluator does not execute that attachment. Execution tools consume a normalized executable semantic model (ESM), whose limits are described below. Once the read is declared, [specify its result](specifications.md#query-results) to check values and missing-instance behavior.

## Syntax

```screenplay
query <Name> => [observable] <ReturnType>[[]] [optional]
  [description "<text>"]
  [by <paramName> <Type> [from <source>]]
  [filter <paramName> <Type> [optional] [from <source>] [matching <Condition>]]
  [compute <field> = days from <date> to <date>]
  [scoped to <scope>]
  [authorize <PolicyName> [or <PolicyName>]*]
  [performer
    file <Path>
    | ```csharp
        <C# returning the result>
        ```
    | ```sql
        <SQL returning the result>
        ```]
```

| Clause | Meaning |
| --- | --- |
| `observable` | The query is a live read — it keeps pushing as the read model changes, instead of answering once. |
| `description` | What the query is trying to accomplish, in prose. |
| `by` | The identifying parameter — the query returns the instance it identifies. |
| `filter` | A caller-supplied equality parameter narrowing the result set. Write `optional` after the type when the caller may omit the filter; otherwise it is required. |
| `compute` | A number of days between two dates, worked out when the query is answered. See [days between two dates](#days-between-two-dates-esm-v91). |
| `from` | Fills the parameter from the query context instead of the caller. |
| `authorize` | The [policies](policies.md) that must pass. |
| `performer` | The code that performs the query — an external file, or an inline block. |

## Description

A query's `description` says what the read is *for*, in the words of the domain. It is the first body line, at most one per query, and takes either the quoted single-line form or a fenced block — the same shape as a [command description](commands.md#description):

```screenplay
query GetOverdueInvoices => OverdueInvoicesReadModel[]
  description "Invoices past their due date, oldest first, for the collections worklist"
  authorize IsAccountant
```

That sentence is what a reader — human or LLM — has to work from when generating or reviewing an implementation, so write the intent, not a restatement of the name.

## Observable queries

Some reads answer once — a report a user asked for, a lookup a screen does when it opens. Others are meant to stay current: a worklist that gains a row the moment an invoice goes overdue, a status a second user changes while the first is looking at it. Those are two different promises to the caller, and without saying which one a query makes, a document leaves the reader — and the implementation — to guess.

`observable` qualifies the return type and settles it:

```screenplay
query LiveOverdueInvoices => observable OverdueInvoicesReadModel[]
  description "Invoices past their due date, kept current on the collections board"
  authorize IsAccountant
```

Read it as the query yields *an observable list of overdue invoices*. Without the marker, the query is one-shot — the default, and what most reads are:

```screenplay
query GetInvoice => InvoiceDetailsReadModel optional
  description "One invoice with its lines, customer and shipping status"
  by invoiceId InvoiceId
```

A lookup of one instance ends with `optional`, because no instance may have the requested key. The query then succeeds with no result. Without `optional`, the lookup is refused with `PLAY0268` when the model is bound. Queries with a [`performer`](#the-performer-block) and queries that [read a graph](projections/graphs.md#reading-a-graph) are not refused for leaving it out.

`observable` qualifies only *how* the result arrives: `observable` composes with `[]` and `optional` (`observable InvoiceDetailsReadModel optional`), with `by` and `filter` parameters, and with `authorize`. A [screen](screens.md) binds to a live query exactly the way it binds to a one-shot one — `data <ReadModel> via query <QueryName>`. For `observable` with a `performer`, Stage admits the live collection shape over a projected read model through the [observable performer contract](#observable-performers). Live performers returning a single or optional read model remain unsupported.

The result `=> observable optional` means an observable result whose type is named `optional`, not an optional result of a type named `observable`. The leading `observable` is read first. To make that result optional, write `=> observable optional optional`.

A one-shot query returning an optional scalar type named `observable` must keep `query Q => observable?`. This is the one place the `?` spelling remains canonical: replacing it with `optional` changes the meaning. It produces no `PLAY0479`, and quick fixes and document migrations leave it unchanged. Collections (`=> observable[] optional`) and live queries (`=> observable observable optional`) still use the keyword.

## Row tone

Add a `tone` block to compute status words and row emphasis on the server:

```screenplay
query ListOpenInvoices => observable InvoiceSummary[]
  tone dueState
    danger "Overdue" when dueDate < today
    warning "Due today" when dueDate < today + 1 days
    otherwise success "Not due"
```

The first matching case wins. Each result row gets `dueState` (the words) and `dueStateTone` (`success`, `warning` or `danger`). Neither field is stored in the read model. Use quoted literal text for the words; ESM v63 rejects localized references (PLAY1186). If no case matches and there is no `otherwise`, both fields are null. OpenAPI describes both fields as nullable and does not require them. Place `otherwise` last.

There is at most one `tone` block because Scene accepts one row `toneField`. A label can repeat only with the same tone because Scene's icon lookup is keyed by the displayed text. Both violations report PLAY1184. A future renderer contract can widen these limits additively.

Compare scalar row fields to literals, combining comparisons with `and` or `or`. Null or missing values do not match except with `== null`. A scalar `Date` field can also be compared to `today` or `today ± N days`. `now`, `date of`, timestamps with clock operands and non-day offsets are not admitted (PLAY0268, #1229). Clock operands in fixed row filters have their own rules below; they are not admitted in query keys or screen actions.

Without a [query calendar](#query-calendars-esm-v72), `today` means today in the application's configured `time zone`, or UTC when none is declared. A snapshot query evaluates once per call; an observable query re-evaluates on data changes and at the next local date change. An Arc host uses `IClockBoundaries.Begin` and `ReevaluateAtBoundaries` with `LocalDateChanges.NextLocalDateChange`. The specification runner uses `given clock` and, when supplied, `given time zone`. The browser never computes these values.

| Query and Scene tone | Components theme |
| --- | --- |
| `success` | positive |
| `warning` | caution |
| `danger` | critical |

Show `column dueState` in the query's [table](screens.md). The words and icon provide a cue beyond row colour. A table that shares a row type across multiple queries on the same screen does not receive a row tint unless the table target identifies one query. Query tones require ESM v63; models without them keep their previous version and bytes.

## Fixed row filters (ESM v71)

`filter <field> <op> <operand>` keeps only rows that satisfy the predicate. It declares no argument and cannot be switched off by callers. Use it on an unkeyed declarative collection query, including an `observable` one, not on a `by` query or a query with a `performer`.

```screenplay
query StaleOverdueInvoices => observable InvoiceListReadModel[]
  filter dueDate < today
  filter lastActivityAt <= now - 7 days
  filter status String optional
```

`==`, `!=`, `<`, `<=`, `>` and `>=` compare a scalar row field to a literal or a clock operand. Combine comparisons with `and`, `or` and parentheses; separate filter lines are ANDed. A missing or null field does not match an ordinary comparison; `field == null` explicitly matches absence.

A fixed filter or tone compares a [`Time`](concepts.md#time-of-day) field with a quoted time of day; `today` and `now` do not apply to it.

`today` is a `Date` in the selected calendar (UTC by default), with optional whole-day offsets. `now` is the evaluation instant, with optional fixed offsets in whole days (24 hours), hours or minutes. Compare `DateTime` fields with `now`, not `today`. `date of`, value offsets and arithmetic are not admitted in fixed filters. `now` remains unavailable in tones.

The host applies fixed filters after authorization, caller filters and narrowing, but before tones, without changing row order. Capture one clock per evaluation and reevaluate observable results when data or the clock boundary can change membership; neither the browser nor a projection should decide membership. The reference runner evaluates on query execution. Specifications fix the instant with `given clock` and may override the zone with `given time zone`. For a trusted per-user zone, use a query calendar. Clock-triggered projection refresh is not part of this contract. Runtimes without v71 support must refuse the form; use a `performer` for host-owned filtering.

## Query calendars (ESM v72)

Set the calendar on a query when its tones, fixed filters or computed fields need to follow a particular local date rather than the application default. Use `calendar "Europe/Oslo"` for a fixed zone, or read a trusted zone:

```screenplay
query ListOverdueInvoices => observable InvoiceListReadModel[]
  calendar from $context.accountantTimeZone
  filter dueDate < today
```

The [Invoicing sample](../../Samples/Invoicing/invoicing.play) declares `accountantTimeZone time zone` in the application `context` block. You can also use the built-in `$context.timeZone`. The host supplies either member; it is not a caller filter. If that member is missing or invalid, the query rejects with `Contract`; it does not fall back to the scenario zone or application calendar. A literal calendar also takes precedence over the scenario and application zones.

The same calendar and captured instant apply to tones, fixed filters and computed fields for that evaluation. The zone determines `today`, not the `now` instant. Observable queries use the selected zone for local-date boundaries. Specifications set the instant with `given clock` and supply a context-backed calendar with `given time zone`.

Declare at most one calendar, with no indented block. Write `tone` and `filter` at the same indentation as `calendar`. A malformed or duplicate declaration reports `PLAY1209`; the executable binder warns with the same code and omits the calendar when the query has no applicable clock operand, including performer-backed queries. Unknown IANA zones and undeclared context members are errors (`PLAY0852`, `PLAY0853`). Models with an effective query calendar select ESM v72; the versions and bytes of other models are unchanged.

## Show how late something is

Choose by what the reader needs. Filters and tones work on an unkeyed declarative collection query:

| The reader needs | Use |
| --- | --- |
| Only overdue items | `filter dueDate < today` |
| Only items more than a week late | `filter dueDate < today - 7 days` |
| A status such as "Late" on each row | A [`tone`](#row-tone) |
| The number of days late, counted up to today | [`compute`](#days-between-two-dates-esm-v91) |
| Days between two dates that never change again, such as due and returned, kept in the read model | A [reducer](readmodels.md#reducers) that stores the difference |

This query lists late loans and marks the ones that are more than a week late:

```screenplay
query OverdueLoans => observable OutstandingLoan[]
  filter dueDate < today
  tone lateness
    danger "More than a week late" when dueDate < today - 7 days
    otherwise warning "Late"
```

Query a read model that holds only open items, or add a filter that excludes closed ones. A returned loan keeps its due date and would otherwise stay in the list.

Do not store a number calculated from today's date in a projection or reducer. It would be wrong the next day, and a replay could give another value. Let the query [compute it](#days-between-two-dates-esm-v91) instead. Do not append an event every day only to refresh the number either. Use a [scheduled reaction](reactions.md) when the business records something, such as a late fee.

## Days between two dates (ESM v91)

`compute` declares a number of days that the query works out when it is answered:

```screenplay
query OverdueLoans => observable OutstandingLoan[]
  compute daysLate = days from dueDate to today
```

- **Operands:** each date is `today` or a scalar `Date` field of the returned read model, and at least one is a field. `DateTime` fields and offsets such as `today - 7 days` are refused.
- **Result:** the second date minus the first, in whole calendar days, as an `Int`. An item due yesterday gives 1, today gives 0 and tomorrow gives -1.
- **Missing dates:** the result is empty when either date is empty, so the field is optional when either date is.
- **Calendar:** `today` follows the [query calendar](#query-calendars-esm-v72), and filters, tones and computed fields of one answer all read the same instant.
- **Live queries:** an observable query that computes with `today` answers again when the local date changes, as well as when its data changes. With two stored dates, only a data change matters.
- **Queries:** declarative collection queries, and keyed queries with an `optional` result. Queries that promise exactly one result, have a `performer` or read a graph are refused.
- **Names:** a query can declare several fields. Each name differs from the read model's fields, the tone fields and the other computed fields.

Show the field in a table column or summary field of a screen that reads the query. The field belongs to the query result and is never stored, so it cannot be used in `filter`, `tone` or another `compute`, and an action that uses it through `item.` reports the unknown-field warning. Filter on the date instead: more than a week late is `filter dueDate < today - 7 days`.

The number keeps growing for an item that is settled but still has its due date. Leave settled items out with a filter, or query a read model that holds only open ones.

In a specification, fix the instant with [`given clock`](clocks-and-calendars.md) and state the field in the expected rows like any other field. A query over two stored dates needs no clock.

A broken rule reports [`PLAY1268`](diagnostics.md). Models with a computed field select ESM v91; the versions and bytes of other models are unchanged.

## What the caller sees

`authorize` says *who may call* a query. In the executable semantic model, declarative gates on optional keyed lookups, unkeyed list queries and keyed list queries run before the lookup. A keyed query compares a supplied caller against the effective `by` argument; an unkeyed list query has no query-key artifact. A missing caller or failed gate yields `Unauthorized`; module and feature gates also apply by AND. If evaluation reaches an opaque ESM v3 policy predicate, the reference evaluator returns `SemanticUnsupported` instead of guessing a decision. Caller-supplied equality filters on collection queries are admitted by ESM v14. Policies still see only the `by` argument, not filters. A policy that names a query filter reports `PLAY0273`; declare that argument with `by` instead to authorize by it. Explicit scopes and context-sourced filters remain authoring syntax and are not admitted into the reference evaluator. A performer-backed query is an opaque read (see [below](#a-query-a-performer-answers-is-an-opaque-read)). It says nothing about *what they get back* — and in a real application those are different questions. `All` and `Mine` may admit exactly the same callers and return entirely different rows, and that difference is the access model a reader needs.

`scoped to` states it:

```screenplay
query Mine => Timesheet[]
  scoped to identity
  authorize Consultant

query Everyones => Timesheet[]
  scoped to global
  authorize Administrator
```

Without it, a query returning only the caller's own rows reads as one returning everyone's — the opposite of what it does.

### The tenant is the default, and stays unstated

A query is scoped to the tenant it runs for unless it says otherwise. That is the overwhelmingly common case, so writing it down would be noise on almost every query in a document:

```screenplay
query ForTenant => Timesheet[]
```

That query is already scoped to the current tenant. Nothing states it, because nothing needs to.

`scoped to global` is how a query *opts out* and reaches past the tenant. Making the narrow case the default means the dangerous case is the one you have to write down, rather than the one you get by forgetting.

### The scope is a name, not a closed set

`identity` and `global` are the two the language documents, but the grammar accepts any name. What scopes exist follows the identity model of whatever runs the document — Screenplay states that a query is scoped and to what, and leaves enforcing it to the runtime. A query declares at most one scope; results are narrowed one way.

## Invalid arguments are rejected

A malformed lookup is not a missing instance. After authorization and argument shape checks, the reference evaluator validates the `by` key and every supplied filter value against the concept's rules, just as it validates command inputs. A rule violation returns `Validation`, carrying the first failure's message (including `$strings` keys) and every validation failure. Failure order is the key first, supplied filters in declaration order, and each concept's rules in declaration order. This applies in every ESM version without changing model bytes.

An omitted optional filter is not validated. A supplied value with the wrong shape, including a null filter, still rejects as `Contract`. Authorization denial remains `Unauthorized` and happens first. An opaque concept rule returns `SemanticUnsupported` with the `Query` capability rather than inventing a result. A valid argument of an optional lookup or a collection query that matches no instance still succeeds with no result.

From ESM v18, use one actionless query and `then error` to [specify a Validation rejection](specifications.md#query-validation-rejections); do not use `then no result` for a malformed concept value.

## Composite lookups

When a read model's identity has several parts, supply those parts together rather than joining them into an untyped string.

A bare `by` header declares at least two `name Type [from source]` children. It cannot combine with the single `by name Type` form. Names are read-model key property names. From ESM v27, an optional single-instance query supplies every flat key part with its required compatible nominal type and value. Collection queries use equality filters or one scalar `by name Type` line, not a `by` block. See the complete example in [Read-model keys](readmodels.md#keys).

Collection `by` blocks and non-optional single-instance returns remain refused with `PLAY0268`. From ESM v83, a block may include [caller-sourced parts](#take-the-key-from-the-authenticated-caller). Missing parts use `PLAY0661`; invalid shapes and parts use `PLAY0662`. Queries have no key-completion repair.

## Reads relative to the caller

Some answers depend on who is asking: whether *I* favorited this article, or whether *I* follow this author. A projection never sees the caller, so record the reader in the event and make the reader part of the read model's key. The query then takes the reader as a `by` part, and a policy holds the caller to their own value:

```screenplay
concept Username : String
concept Slug     : String

policy IsTheReader
  require claim "userName" matches reader

module Blog
  feature Articles
    slice StateChange FavoriteArticle
      command FavoriteArticle
        slug   Slug identifier
        reader Username
        authorize IsTheReader
        produces event ArticleFavorited
          reader Username = reader

    slice StateView Favorites
      readmodel ArticleFavorite
        reader    Username key
        slug      Slug key
        favorited Bool

      projection ArticleFavorites => ArticleFavorite
        from ArticleFavorited
          key
            reader = reader
            slug   = $eventSourceId
          favorited = true

      query IsFavorited => ArticleFavorite optional
        by
          reader Username
          slug   Slug
        authorize IsTheReader

      specification SeeingMyOwnFavorite
        given caller
          authenticated
          claim "userName" = "alice"
        given ArticleFavorited
          for "intro"
          reader = "alice"
        then query IsFavorited
          arguments
            reader = "alice"
            slug   = "intro"
          result
            favorited = true

      specification NotSeeingSomeoneElsesFavorite
        given caller
          authenticated
          claim "userName" = "bob"
        given ArticleFavorited
          for "intro"
          reader = "alice"
        then query IsFavorited
          arguments
            reader = "alice"
            slug   = "intro"
        then denied
```

`claim "userName" matches reader` compares the caller's claim with the `reader` the query was given, so a caller who asks about someone else is refused with `Unauthorized`. The same policy guards the command, so nobody can favorite on another reader's behalf. Both specifications run in the reference evaluator. Following an author has the same shape: a `Following` read model keyed by `follower` and `author`, read by a query whose `by` block names both.

### Take the key from the authenticated caller

Use `from $identity.userName` when the reader is always the signed-in user and does not choose a key. For example, [Invoicing](../../Samples/Invoicing/invoicing.play) declares:

```screenplay
query GetMyBillingProfile => CustomerProfileReadModel optional
  by userName EmailAddress from $identity.userName
```

The reference evaluator fills the key before authorization and selection. It ignores a value sent for the same part and returns `Unauthorized` if the caller is not authenticated or the value is missing. A policy can still compare against the filled key. To test the query, provide `given caller` with `authenticated` and `userName "alice"`, and omit `userName` from the query's arguments.

ESM v83 accepts `$identity.id` and `$identity.userName` (also spelled `$context.identity.id` and `$context.identity.userName`) on `String` parts and concepts based on `String`. Use them in a single `by` line or in a composite `by` block for a single-instance lookup. Other sources and graph query parts with `from` are refused (`PLAY1240`); non-text parts, including Uuid identifiers, are refused (`PLAY1241`). `filter … from` and `scoped to identity` remain unadmitted (`PLAY0268`), and a performer cannot take an identity-sourced argument (`PLAY0810`).

The policy-held pattern above is still useful when the request supplies the key. A `narrow` policy cannot test whether a collection contains the caller: `contains` takes a text constant on its right.

A feed of articles by the authors a reader follows crosses two relationships, so read it from a [graph](#queries-that-read-a-graph) with a two-hop path:

```screenplay
concept Username : String
concept Slug     : String
concept Title    : String

policy IsTheReader
  require claim "userName" matches reader

module Blog
  feature Feed
    slice StateView FollowedFeed
      graph Social
        node User
          userName Username key
        node Article
          slug  Slug key
          title Title
        edge FOLLOWS source User target User
        edge WROTE source User target Article

      readmodel FeedItem
        slug   Slug key
        title  Title
        author Username

      query MyFeed => FeedItem[] graph Social
        by reader Username
        authorize IsTheReader
        match reader:User -FOLLOWS-> author:User -WROTE-> article:Article
        where reader.userName = $reader
        return
          slug   = article.slug
          title  = article.title
          author = author.userName

      specification SeeingMyOwnFeed
        given caller
          authenticated
          claim "userName" = "alice"
        given graph Social
          has node User "alice"
          has node User "bob"
          has node Article "intro"
            title = "Intro"
          has edge FOLLOWS from "alice" to "bob"
          has edge WROTE from "bob" to "intro"
        then query MyFeed
          arguments
            reader = "alice"
          result
            slug   = "intro"
            title  = "Intro"
            author = "bob"

      specification NotSeeingSomeoneElsesFeed
        given caller
          authenticated
          claim "userName" = "mallory"
        given graph Social
          has node User "alice"
          has node User "bob"
          has node Article "intro"
            title = "Intro"
          has edge FOLLOWS from "alice" to "bob"
          has edge WROTE from "bob" to "intro"
        then query MyFeed
          arguments
            reader = "alice"
        then denied
```

A [graph projection](projections/graphs.md) builds the `FOLLOWS` and `WROTE` edges from follow and publish events. When the CLI or MCP runs specifications from `.play` source, `then denied` checks that the policy denies the query, not that the query returns no rows. Hosts pass the same query arguments to `SemanticGraphQueryAuthorization.Refusal` before running the graph query, so the policy can compare the caller's claim with `reader`.

A policy that [reads recorded state](policies.md#policies-that-decide-from-recorded-state) works on a graph query too. Hosts pass the current read model instances to the `Refusal` overload that takes them; without instances such a policy is not evaluated, and the query is refused with a reason that says so, unless another branch of an `or` allows the caller. A graph specification builds that state from its `given` events and its `when append` event, through the projections of the model. `given graph` seeds only the graph, and a `given readmodel` block is refused (`PLAY0268`). When the events cannot be projected, or a reducer that no provider can run builds the read model, the specification fails and says that authorization was not evaluated.

Starting with ESM v83, an exported graph specification carries `given caller` and `then denied`. The reference runner checks graph query authorization the same way from ESM and from `.play` source. Graph queries still take request parameters; they do not accept caller-sourced `by` parts.

## Parameters

Parameter sources describe where values should come from. The ESM supports a narrower set than the syntax; check the equality-filter limits below before relying on a contextual source.

`by` names the identifying parameter; `filter` narrows the result set. Both are supplied by the caller — a screen, an API client — unless they declare a source with `from`:

```screenplay
query ListInvoices => InvoiceListReadModel[]
  description "Every invoice the caller may see, narrowed by status and customer"
  filter status     InvoiceStatus optional
  filter customerId CustomerId optional
  filter tenantId   TenantId from $context.tenant
  authorize IsAuthenticated
```

`status` and `customerId` come from the UI. The declaration assigns `tenantId` to the [query context](context.md), not the caller. The syntax accepts [mapping sources](commands.md#mapping-sources), including `$env.` and constants, but the executable equality-filter contract below refuses filters with `from`; this example records intent rather than an executable reference query.

### Executable equality filters

In ESM v14 each supplied filter matches the read-model property with the same name using value equality. The property must be a scalar primitive, concept or enum, and the filter must have the same nominal type, ignoring optionality. Names must be distinct and cannot duplicate `by`. Filters on single-result queries and filters with a `from` source are refused with `PLAY0268`, naming the query, filter and reason.

`by` and every supplied filter combine with AND. An instance missing the filtered property does not match. A required filter must be supplied; an optional filter may be omitted and then does not narrow. Supplied `null` is refused, even for an optional filter. `T optional` is the canonical spelling; `T?` is legacy.

A [screen data source](screens.md#pass-a-fixed-query-filter) can supply a fixed literal for a caller-supplied filter; the query applies it like any other supplied argument.

Query specifications name `by` and filters in their arguments. Unknown, repeated or missing required arguments report `PLAY0468`. Collection rows compare without regard to order, matched by read model and instance key, with exact row count. See [Query results](specifications.md#query-results).

### Search filters

Use `matching` to search one or more text properties with one query argument. For example, the [Invoicing sample](../../Samples/Invoicing/invoicing.play) searches a list by invoice number:

```screenplay
query ListInvoices => observable InvoiceListReadModel[]
  filter search String optional matching invoiceNumber contains search
```

Each comparison has a read-model property on the left and this filter's name on the right. Both must be scalar `String` or concepts based on `String`. Use `contains` or `starts with`, and combine comparisons with `and`, `or`, or parentheses. A property that is absent or null does not match. The evaluator lowercases each Unicode code point independently before ordinal comparison. The mapping is invariant: it does not expand characters or use locale rules, and it leaves `İ` unchanged. Plain equality filters and policy conditions remain case-sensitive.

Omit the optional argument or pass `""` to leave the rows unfiltered. A supplied `null` is refused, and the query does not trim whitespace. Matching filters combine with `by` and other filters with AND. Matching requires a declarative read-model collection query. It is not admitted with `from`, on single-result queries, or on graph or performer queries (`PLAY0268`). A query using only text `matching` selects ESM v61. See [table search](screens.md#table-search) for wiring a table input to the argument.

### Filter by a value in a child collection

A bare `filter` compares a read-model property of the same name. To match an element in a collection, name the collection explicitly. For a collection of objects, name one direct member of its elements:

```screenplay
concept LabelTitle : String
type TaskLabel
  label LabelTitle
module Tasks
  feature Browsing
    slice StateView Browse
      readmodel TaskRow
        id String key
        labels TaskLabel[]
        tags LabelTitle[]
      query ListTasks => TaskRow[]
        filter label LabelTitle optional matching labels.label contains label
        filter tag LabelTitle optional matching tags contains tag
```

`contains` matches if at least one element (or its member) equals the argument. The collection must be non-optional, and its element or selected member must have the same scalar type as the argument. Only one member level is supported. Unlike text matching, membership uses exact equality: `"urgent"` and `"URGENT"` are different. Missing or null members do not match. Omit an optional argument or supply empty text to leave rows unfiltered. Other filters still apply.

A bare filter that appears to target a child collection reports `PLAY1199` and suggests the explicit form. An unsupported membership expression reports `PLAY1200`. A [table search](screens.md#table-search) needs a text matching filter and cannot bind a membership-only argument (`PLAY1178`). Membership selects ESM v67; existing text filters keep their earlier version.

## Examples

A single-instance query identified by a parameter:

```screenplay
query GetInvoice => InvoiceDetailsReadModel optional
  description "One invoice with its lines, customer and shipping status"
  by invoiceId InvoiceId
  authorize IsAuthenticated
```

An observable list query for a whole screen:

```screenplay
query AllWorkItems => observable WorkItemSummary[]
  description "Every work item on the board, kept current as work changes"
```

An observable list narrowed by a caller-supplied key:

```screenplay
query CommentsForWorkItem => observable CommentView[]
  description "All comments for the selected work item, kept live while the detail screen is open"
  by workItemId WorkItemId
```

A collection query with optional filters:

```screenplay
query ListInvoices => InvoiceListReadModel[]
  description "Every invoice the caller may see, narrowed by status and customer"
  filter status     InvoiceStatus optional
  filter customerId CustomerId optional
  authorize IsAuthenticated
```

The executable semantic model admits unfiltered lists, lists narrowed by one caller-supplied `by` key, and caller-supplied equality filters on collections, including their `observable` forms. A model with filters selects ESM v14; models without filters keep their existing bytes, version and revision. `scoped to` and `filter ... from <source>` remain unadmitted (`PLAY0268`). A declarative read-model query may use a [caller-sourced `by` key](#take-the-key-from-the-authenticated-caller) from ESM v83. A `performer` query is an opaque read, but it refuses `by` and `filter` arguments sourced from `$context` or `$identity` with `PLAY0810`. The reference evaluator answers a live query with a snapshot; live change sets, paging and ordering are not part of v14.

## Executable query shape

The executable semantic model serializes the admitted collection shapes explicitly so Stage can generate the same query, projection and handler routes in every host:

```json
{
  "name": "AllWorkItems",
  "readModel": "<WorkItemSummary semantic id>",
  "cardinality": "many",
  "delivery": "live"
}
```

An unkeyed list query has no `argument` and no `keyProperty`. It routes to the whole read-model collection.

```json
{
  "name": "CommentsForWorkItem",
  "readModel": "<CommentView semantic id>",
  "argument": {
    "name": "workItemId",
    "type": { "kind": "concept", "concept": "<WorkItemId semantic id>" }
  },
  "keyProperty": "<CommentView.workItemId semantic id>",
  "cardinality": "many",
  "delivery": "live"
}
```

A keyed list query routes through its caller-supplied `argument` and matches that value against `keyProperty` on the read model. Stage should map `delivery: "live"` to the native observable query lifecycle. `delivery: "snapshot"` uses the same shape without live updates.

A v14 filtered query writes its `filters` after the `argument`/`keyProperty` group, or after `readModel` when unkeyed, and before `cardinality`. This excerpt shows a required status filter and an optional customer filter:

```json
"filters": [
  { "id": "<status argument id>", "name": "status", "type": { "kind": "concept", "primitive": null, "target": "<InvoiceStatus id>", "collection": false, "optional": false }, "property": "<status property id>" },
  { "id": "<customer argument id>", "name": "customerId", "type": { "kind": "concept", "primitive": null, "target": "<CustomerId id>", "collection": false, "optional": true }, "property": "<customerId property id>" }
]
```

There is no separate optional flag on the filter: its type reference carries optionality. Query requests, returned results and specification query results carry only supplied values, after `key`, in query filter declaration order:

```json
"filters": [
  { "filter": "<status argument id>", "value": { "kind": "string", "value": "issued" } }
]
```

A query call is identified by the query, its `by` key and its supplied filter values. Two calls of one unkeyed query with different filters are distinct. Both arrays are omitted when empty. Consumers must explicitly admit v14 or refuse the model rather than drop its filters.

## Queries that read a graph

A query that ends in `graph <Graph>` follows a path over a declared [graph](graphs.md) and returns its read model, flat or with [nested rows it collects](projections/graphs.md#collect-nested-rows) along an edge. Its `match`, `where` and `return` are described in [reading a graph](projections/graphs.md#reading-a-graph).

## The `performer` block

Most queries need nothing more than their return type — the read model a [projection](projections/index.md) already builds is the answer. When a snapshot query needs its own logic, `performer` is where it goes. Stage loads the read-model collection once as `readModels` and runs a verified synchronous C# body to return the result. It is the query's counterpart to a command's [handler](commands.md#the-handler-block), and it takes the same two shapes: a `file` reference, or an inline block.

An `observable` collection query with a `performer` has its own binding, described under [Observable performers](#observable-performers). An `observable` query that returns one read model, or an optional one, is still an explicit gap in Stage (`STAGE-IMPL-006`, a method throwing `NotImplementedException`, outcome `Partial`).

Delegating to a file:

```screenplay
query GetInvoiceSummary => InvoiceSummaryReadModel
  description "The counters behind the dashboard header"
  performer
    file Queries/InvoiceSummaryPerformer.cs
```

Inline, in a top-level language:

````screenplay
query LargestPayments => PaymentSummary[]
  description "The five largest payments"
  performer
    ```csharp
      return readModels.OrderByDescending(payment => payment.Amount).Take(5);
      ```
````

Or in SQL, when the read is a query against a relational store:

````screenplay
query ListLineItems => InvoiceLineReportReadModel[]
  description "Every invoice line, priced, for the accounting line report"
  filter tenantId TenantId from $context.tenant
  performer
    ```sql
      select   InvoiceId, LineNumber, Quantity, UnitPrice
      from     InvoiceLineReport
      where    TenantId = @tenantId
      order by InvoiceId, LineNumber
      ```
````

Inside a Stage C# performer, `context` supplies `Arguments` (PascalCase argument properties), `Tenant` (string), `Identity` (`ClaimsPrincipal`), and `ReceivedAt` (`DateTimeOffset`). Caller arguments are also available by their camelCase parameter names. There is no command causation, `CausedBy`, or event `Occurred` member. A verified C# `file` body uses the same bindings; other languages, missing or invalid attachments, and body compilation errors render as gaps rather than executable performers.

### Observable performers

The binding is defined by [decision 0120](https://github.com/Cratis/Screenplay/blob/main/decisions/0120-live-performer-binding-contract.md). It applies to an `observable` query that returns a collection (`=> observable Talk[]`); a live query that returns one read model or an optional one has no live contract and stays a host gap.

- **Inputs.** `readModels` is a `LiveReadModels<T>` for the declared read model `T`, `context` is the same performer context as above, and the caller arguments are available by their camelCase names.
- **Result.** The body returns `IObservable<IEnumerable<T>>`. Each emission is the complete answer, never a delta, and nothing guarantees that consecutive emissions differ.
- **Live source.** `LiveReadModels<T>` is an `IObservable<IEnumerable<T>>` with no other members. On subscribe it emits the current collection, then the whole collection after each change. The host declares the type; no package does.
- **Reads.** The body reads only the declared read model, through `readModels`. A host that cannot observe that read model reports a gap; the binder does not refuse it.
- **Lifetime.** The host subscribes once per client subscription and disposes it on unsubscribe, disconnect or shutdown. Disposal is the only cancellation: `context` has no cancellation member. `OnError` and `OnCompleted` end the subscription, and the host does not resubscribe.
- **Capture.** `context` is captured once per subscription, so `ReceivedAt` does not advance.
- **Version.** The `QueryPerformer` requirement carries `ContextVersion` 1 and `ResultVersion` 2. Every other performer stays at 1 and 1.

```csharp
public interface LiveReadModels<T> : IObservable<IEnumerable<T>>
{
}
```

Inline:

````screenplay
query OpenTalks => observable Talk[]
  filter track String
  performer
    ```csharp
      return readModels.Select(talks => talks.Where(talk => talk.Track == track).OrderBy(talk => talk.Title));
      ```
````

Delegating to a file:

```screenplay
query OpenTalks => observable Talk[]
  filter track String
  performer
    file Queries/OpenTalks.cs
```

The content of `Queries/OpenTalks.cs` is the same method body:

```csharp
return readModels.Select(talks => talks.Where(talk => talk.Track == track).OrderBy(talk => talk.Title));
```

### A query a performer answers is an opaque read

The provider seam defines `PerformAsync` for Snapshot Many performers at context and result version 1 (decision 0121); the reference run does not call it while performer queries stay outside the executable model.

The code decides what a performer returns, so no declarative shape can be executed or specified. Binding does not refuse the application merely for having a performer. The query is listed as code the model needs (`QueryPerformer`), reported as `PLAY0270` information (`Query '<name>' is performed by code`), and left out of the executable model: it takes no part in the plan and no specification can assert it. A specification whose `then query` names a performer query is left out of the executable specifications with the same information; every other declaration and specification of the application keeps running with `screenplay specs`. Everything else about the query — its read model, the screen bound to it, its authorization — is unchanged.

The `QueryPerformer` requirement carries the query's shape, so a host can render the query without running it: the read model it returns (name, semantic identity and address), its cardinality (`One`, `ZeroOrOne` or `Many`, as for any other query), whether it is observable (`Live`) or a snapshot, the requirement's `ResultVersion` (2 for an observable collection, otherwise 1), and its caller-supplied arguments — each `by` key and key part, then each filter, with its type and whether it is optional. A performer query with a `by` key, key part, or `filter` argument sourced from `$context` or `$identity` is refused with `PLAY0810`, naming the query and argument. Use caller-supplied arguments instead. Other arguments sourced with `from`, such as literals, remain omitted from the shape. The shape lives only on the requirement: it is not part of the executable model, so it changes neither the canonical model bytes nor its version.

A query with a `performer` cannot declare its own [`available` gate](availability.md) (`PLAY1263`). Put `available` on the enclosing slice, or answer the query without a performer. Gates on the enclosing module, feature and slice are still supported.

A read model a performer composes therefore sits next to projected read models without making the application `unbound`. Specify the declarative part (the events that feed it) as usual; the performer's own logic is realization metadata that a test of the real code covers.

A query is complete without a performer. The `performer` is realization metadata, not a precondition — see [Declarative first](grammar.md#declarative-first--file-is-never-required).

## Guidance

- Name queries as descriptive reads: `GetInvoice`, `ListInvoices`, `GetOverdueInvoices`.
- Mark a read `observable` when the caller is meant to see changes without asking again; leave it off for a one-shot read.
- The return type is a read model built by a [projection](projections/index.md) in the same or another `StateView` slice.
- Anything the caller must not be able to choose — the tenant, the caller's own subject — belongs on a `from` parameter, not on a `filter` the UI supplies.
- [Screens](screens.md) bind to queries with `data <ReadModel> via query <QueryName>`.
