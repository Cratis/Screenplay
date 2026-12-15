---
title: Cratis Screenplay glossary of language terms
description: One precise line per Screenplay term — the structure of a .play file, its constructs, its sub-languages, and the tools that run and visualize it.
---

The vocabulary of the Screenplay language, defined once. For the underlying event-sourcing terms these build on — event, event source, read model, projection, reducer, reactor, observer — see the shared [Cratis glossary](/glossary/); this page defines what is specific to Screenplay.

## Structure

- **`.play` file** — a Screenplay source file. Describes one bounded context, top to bottom, in one declarative document.
- **Module** — the top-level namespace of a `.play` file; maps to a bounded context. One module per file by convention.
- **Feature** — a vertical grouping of related slices inside a module. Nests arbitrarily deep for sub-features.
- **Slice** — the atomic unit of behavior, aligned with Event Modeling. Has a type and a name and contains the constructs that implement one behavior.
- **Construct** — a declaration inside a slice: `event`, `command`, `query`, `projection`, `capture`, `constraint`, `reaction`, or `screen`.
- **Offside rule** — the indentation rule that defines structure: a construct owns everything indented beneath it. There are no braces.

## Slice types

- **`StateChange`** — a command → events flow; something that changes the system.
- **`StateView`** — a query + projection + screen; something that reads the system.
- **`Automation`** — a reaction or reducer; something that runs when something happens.
- **`Translate`** — a capture; converts external data into events.

## Constructs

- **Concept** — a formalized value type that wraps a primitive (`concept InvoiceId : Uuid`) and carries compliance attributes, optionally with the reason each one applies; every usage inherits them.
- **Type** — a composite value type: a named shape built from several properties (`type InvoiceLine`), referenced by events, commands and other types.
- **Identifier** — the `identifier` modifier on a command property, marking the value a runtime resolves the event source id from. At most one per command.
- **Read-model key**: one or more top-level properties marked with trailing `key`. Explicit marks replace inferred identity. Single-instance lookups supply every part by name.
- **Production route override**: a command event production's `stream Source.Stream` and key mappings. It replaces the whole command route for that event.
- **Observer filter**: a reaction or reducer's `from Source[.Stream]`. It observes matching routed facts, without filtering stream ids.
- **Audience** — a named group of tenants, users or the system that a part of the application is available to. Unrelated to a token's `aud` claim. See [availability](availability.md).
- **Availability** — a reusable rule (`for`, `when`, `with`) deciding whether a part of the model is there at all, applied with an `available` gate before `authorize`. See [availability](availability.md).
- **Rehearsal** — a stage inside the production deployment that an authorized caller selects per request, with its own configuration and data and an availability preset (`grants`, `suspends`) applied on top of production. Not a deployment environment; production is where no rehearsal is selected. See [rehearsals](rehearsals.md).
- **Policy** — a named authorization rule (role-based, claim-based, or custom) that commands and queries reference by name via `authorize`.
- **Command** — an imperative intent with properties, `authorize`, `validate`, and a `produces` block declaring the events it appends.
- **Event** — a past-tense fact declaration: a named type and its properties.
- **Inline event** — a slice-owned generation-1 event declared inside a command with `produces event <Name>`, with each payload property typed and mapped on one line. Extracting it to a standalone declaration in the same slice preserves identity.
- **Event identity pin** — optional `id "<old-name>"` metadata for preserving a previously persisted event name after a rename. New events leave it absent; it does not alter the portable hashed `EventContractId`.
- **Query** — a read-side entry point mapping identifying and filter parameters to a read-model return type (`=> ReadModel[]`), optionally with a `performer` that performs it.
- **Observable query** — a query whose return type is qualified with `observable` (`=> observable ReadModel[]`): a live read that keeps pushing as the read model changes, rather than answering once.
- **Performer** — the code that performs a query — an external `file` or an inline `csharp`/`sql` block. The query's counterpart to a command's `handler`.
- **Projection** — a declaration, written in PDL, that builds a read model by folding events (`from EventType key ...`).
- **Capture** — a declaration, written in CDL, that turns polled or pushed external data into events.
- **Constraint** — a server-side invariant (such as uniqueness) enforced in the Chronicle kernel before an event is committed.
- **Reaction** — behavior that runs when something happens, producing side effects: notifications, follow-up events, or commands. Chronicle's *reactor* is one thing that can perform one.
- **Application trigger** — a declared top-level signal with a payload shape, consumed by `reaction ... when`. `Startup` and `Shutdown` are built in. Written `trigger <Name>`; the bare word *trigger* in a backend context means this one. Not to be confused with an **interaction trigger** below.
- **Trigger data** — the values one occurrence of an application trigger hands the reaction.
- **Screen** — an instance: a UI declaration inside a `StateView` slice that names the template it fills and provides the content, expressible at three levels from pure intent to inline React.
- **Layout** — the application's base navigational look: the shell with its top bar, navigation, content and footer. An application has one, declared at the top level and selected by a `ui profile`.
- **Screen template** — a reusable shape with named slots that goes inside the shell, declared at module level and referenced by screens. An application has many; `fits slot` says which slot of its parent each one fills — matched by slot name, to any depth.
- **Dialog template** — a screen template for content that opens over the application. It declares no `fits slot`, because it occupies no slot.
- **Slot** — a named region a layout or template declares, which one parent fills.
- **Outlet** — a named list of items a layout or template offers (`outlet <name> of actions|filters|tabs|stats|navigation`). Modules, features and screens inherit, extend or override it; `contribute to` adds to it from anywhere.
- **Arrangement** — how a layout or template positions the slots it declares: responsive `flow` or pixel-precise `freeform`.
- **Contribution point** — a named many-to-one extension point, declared as a navigation outlet placed in a slot: `outlet <Point> of navigation in <slot>`. Screenplay 5's `<slot> contributes <Point>` is an error (`PLAY0895`).
- **Contribution** — items or an entry added to an outlet, declared with `contribute to`. It attaches to the nearest enclosing structure declaring a matching outlet.
- **UI profile** — a build's selections: `target platform`, `target size`, `layout`, `theme` and `packages`. Names artifacts; does not contain them.
- **Design system** — the one design contract of an application: modes, tokens, components, words and contrast rules, with no values. See [Design system](design-system.md).
- **Theme** — an implementation of the design system: a palette and the values of its tokens per mode. A profile selects one; the design system names the default. See [Theme](theme.md).
- **Package** — a named set of components a profile draws from, in override-priority order. `core` is the final fallback.
- **System** — a named external system the model can ask for something. It declares abilities. See [Systems and abilities](systems.md).
- **Ability** — one typed thing a system can be asked to do: inputs, an optional `returns` block, named outcomes, an effect class (`safe`, `idempotent` or `once`) and optionally `answers later`. See [Systems and abilities](systems.md).
- **Outcome** — a named business result of an ability other than success, such as a refusal the external system gives. It carries no payload.
- **Effect class** — `safe`, `idempotent` or `once`, written after an ability's name. It says what a retry may do when an attempt's result is unknown; `once` is the default and is never retried. See [Choose the effect class](systems.md#choose-the-effect-class).
- **Extension** — the realization of a system: the code and assets that carry its abilities out, chosen by an `extension` line on the system rather than written into the model. See [Extensions](extensions.md).
- **Extension package** — the distributable unit of an extension, an OCI artifact or an npm package. Its `contract.play` declares what it contributes and is the only part the compiler reads. See [Extension contracts](extension-contracts.md).
- **Invocation** — one durable request to perform an ability, started by `invokes <System>.<Ability>`. It has an identity, is retried according to the effect class and ends in a recorded outcome. See [Invoke an ability](systems.md#invoke-an-ability).
- **Activation** — when an extension's backend starts and stops: `always`, or `on demand` with an idle timeout. A system's `activation` line overrides the package's default. See [System settings and named secrets](environments.md#system-settings-and-named-secrets).
- **Placeholder** — the static HTML file an extension component declares, drawn by design tools in place of the component. It has no script and no external references. See [Components](extension-contracts.md#components).
- **Lock** — `screenplay.lock`, the committed plain-text file that pins each `extension` reference to a version, a package digest, a contract hash and a publisher. See [The lock](extension-contracts.md#the-lock).
- **Size class** — `compact`, `regular` or `expanded`, on the width and height axes. A class, not a pixel breakpoint.

### Interaction

- **Interaction trigger** — what starts an interaction: the `on <thing>` clause of a behavior binding — `on click`, `on submit`, `on enter`, `on event <Event>`, `on interval <duration>`, or `on <ApplicationTrigger>`. Never declared, and never a top-level construct; it exists only inside a behavior. The counterpart to an **application trigger**, which is declared.
- **Action** — one declarative effect: `execute`, `navigate to`, `navigate back`, `open dialog`, `close dialog`, `refresh`, `set`, `notify`, `confirm`, `raise`. Every operand is a model reference, so an action that names nothing real is a diagnostic rather than a dead control.
- **Guarded action** — one labeled screen button selecting the first matching `when … execute` command over its data item or selected row, with an optional fallback; no subject hides it and authorization never falls through. See [Screens](screens.md#one-action-several-commands).
- **Continuation** — the `on success` / `on failure` / `on result` block of an action, holding the actions that run after it. Only actions that can fail carry one.
- **Behavior** — a bundle of interaction-trigger-to-action bindings, attachable to an element, form, screen, template, layout, module or feature. Written inline as an anonymous `on` block, or declared as `behavior <Name>` with `parameter`s and attached with `uses`. Attachments are additive: a template's behavior and an element's both run.
- **Route** — the concrete address a renderer gives a screen. The document says `navigate to <Screen>`; the renderer decides that means `/invoicing/invoices`. Screen navigation passes the target's key with `by <parameter>` (for example `on row-click navigate to InvoiceDetail by invoiceId`) and further values with `parameter <name> from <binding>`; navigation actions inside an interaction block pass values with `with <name> from <binding>`. A screen dialog opens over the current screen rather than moving to its route.

## Sub-languages

- **Sub-language** — a named grammar embedded inside a construct's body, parsed by a registered sub-parser. PDL and CDL are the built-ins; more can be registered.
- **PDL (Projection Declaration Language)** — the embedded sub-language for `projection` bodies.
- **CDL (Change Data Capture Language)** — the embedded sub-language for `capture` bodies.
- **Embedded code block** — an inline `csharp`, `java`, `typescript`, `react`, `html`, or `sql` block (between triple backticks) or a `file` reference — the escape hatch any construct can drop into.
- **Realization metadata** — a `file` reference or inline code block attached to a construct once it is implemented. Always optional: a document must be meaningful with none of it.
- **Context variables** — values the runtime supplies inside expressions: `$context` (the command or query context), `$env` (environment), `$eventContext`, and `$.` (the current capture item).
- **Context** — what a block of inline or file-referenced code is given, in scope as `context`. There is one per job: a **command context** and a **query context** (the command or arguments, the tenant, the caller, the causation, and when it was received — reachable declaratively through `$context.`), a **rule context** (what is under validation and who is calling), and a **policy context** (the caller and what the decision is about).
- **Identity** — the authorization view of the caller: identifier, display name, user name, whether authenticated, roles and claims. What a policy decides on.
- **Caused by** — the audit view of the same caller: subject, name and user name — the three values that travel with an appended event and that a projection reads through `$eventContext.causedBy` (the short form `$causedBy` parses, but Chronicle cannot yet evaluate it - Cratis/Chronicle#4119).

## Tools and runtime

- **Stage** — the runtime that interprets a `.play` file and runs it as a live application.
- **Studio** — the optional commercial workspace for collaborative event modeling in Cratis Platform, with screen design, supported modeled behavior through Play powered by Stage, and implementation code generation for review.
- **`@cratis/screenplay-language`** — the Monaco language service: highlighting, completions, hover, and diagnostics for `.play` files.
- **Screenplay editor** — the standalone browser editor host that embeds the language service.
- **Screenplay VS Code extension** — the extension bringing the same language support to VS Code.
