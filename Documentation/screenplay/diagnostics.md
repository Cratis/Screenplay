---
title: "Compiler diagnostics in Cratis Screenplay"
description: "Cratis Screenplay compiler diagnostics report severity, stable codes and source locations so tools can match and group problems without parsing messages."
---

# Diagnostics

Every problem the compiler finds is reported as a **diagnostic**: a severity, a stable code, a message, and the line and column it came from. This page is the catalogue of those codes.

A message is written for a person and gets reworded whenever a clearer wording is found. A **code never changes**. So a code is what you match on, suppress on, and group by - anything reading the message text breaks the next time the message is improved.

## Valid forms

Some diagnostics include a form you can adapt to your declarations, an explanatory hint, or both. The examples below are excerpts: names such as `LoanView` and `LoanId` refer to declarations in the surrounding model. For an unknown name, the compiler can suggest a nearby declaration or field. An unrecognized construct in a slice, specification, projection or screen lists the expected keywords and can suggest a spelling correction. When the editor can verify an event name replacement, it prefers that quick fix to declaring a new event.

Every error code the editors surface has a hint or an example; a specification fails when a surfaced error has neither.

### PLAY0101

```play
name = "Ada Lovelace"
quantity = 3
```

### PLAY0104

```play
data LoanView[] via query ListLoans
data LoanView via query GetLoan by loanId
```

### PLAY0141

```play
name not empty message "Name is required"
quantity > 0 message "Quantity must be positive"
```

### PLAY0158

When `message` is written on the same line as a `require` condition, move it into the body:

```play
require quantity > 0
  message "Quantity must be positive"
```

After `now +`, `now -`, `today +` or `today -`, write a whole number, a command property or a read value, then minutes, hours or days. For example, write `now + minimumNotice minutes`, not `now + 2.5 minutes` or `now + first + second minutes`. The [clock operand rules](commands.md#calendar-and-clock-operands) describe which forms bind in each position.

### PLAY0268

This code covers several constructs that Screenplay can compile but the executable model cannot run. You can still visualize the compiled model. Follow the issue named in the diagnostic if there is one. Some forms have a supported alternative: for example, arithmetic on `$context.occurred` in an event mapping is not supported; map `occurredAt = $context.occurred` directly to a `DateTime` field instead.

A command condition cannot compare the value of an optional property. In `produces when`, you can instead [test whether it was supplied](commands.md#test-whether-a-property-was-supplied):

```play
produces when note != null
  InvoiceNoteAdded
    note = note
```

A required property cannot be tested against `null`, because it is always present, and `require` does not admit the test.

### PLAY0273

An unsupported read-model member type may suggest a primitive. For example, replace `Boolean` with `Bool`:

```play
returned Bool
```

Primitive types are Uuid, String, Int, Decimal, Bool, Date, DateTime and Time; declare other types with `concept <Name> : <Primitive>` or a top-level `type`.

A command cannot map an optional property to a required event property. To record the event only when the value is supplied, guard the production with [`produces when <property> != null`](commands.md#test-whether-a-property-was-supplied).

### PLAY0351

```play
then readmodel LoanView
  loanId = "9c858901-8a57-4791-81fe-4c455b099bc9"
```

### PLAY0483

```play
loanId LoanId generated identifier
```

A generated property needs a Uuid concept or a concept with a `generate` strategy; take dates and computed values as command properties.

### PLAY0523

```play
example AdaLoan : LendBook
  name = "Ada Lovelace"
```

### PLAY1245

The `InvoiceDetails` screen reads a query `by invoiceId`. Supply that key when opening it from an invoice row:

```play
open dialog screen InvoiceDetails
  with invoiceId from item.invoiceId
```

## Action subject diagnostics

Decision 0110 adds the following catalog entries:

| Code | Severity | Meaning |
|---|---|---|
| `PLAY0817` | Error | <a id="play0817"></a>An action subject clause is malformed, duplicated, or attached to a non-action toolbar item. Use one `for item` or `for screen` before the inline label. |
| `PLAY0818` | Information | <a id="play0818"></a>An omitted plain/toolbar action subject is inferred from its declared data and identifier types. |
| `PLAY0819` | Warning | <a id="play0819"></a>Effective row binding differs from legacy case-insensitive name matching. Make intent explicit; a safe repair may retain legacy mappings. |
| `PLAY0820` | Warning | <a id="play0820"></a>Several declared nominal keys could fill an input. Write an explicit binding. |
| `PLAY0821` | Warning | <a id="play0821"></a>A guarded action `for screen` cannot choose an item from collection-valued data. |
| `PLAY0822` | Error | <a id="play0822"></a>A handler `may produce` declaration is malformed: an entry is not `<Event>`, `<Event> for <property>` or `<Event> for one of <collection property>`, an event is declared twice, or the command also declares `produces`. |
| `PLAY0823` | Error | <a id="play0823"></a>A handler possible-event set violates its result contract: it is empty, sits beside `produces`, has no body, names an event outside the command's scope, repeats an event, or omits or misdirects an event's destination. |
| `PLAY0824` | Information | <a id="play0824"></a>A composite key is written with braces (`key {` ... `}`) that the indented parts already make redundant. A repair removes the braces. |
| `PLAY0825` | Information | <a id="play0825"></a>An `authorize` declaration writes adjacent policies without the `and` they mean. A repair writes the `and`. |
| `PLAY0826` | Error | <a id="play0826"></a>An `onboarding` line carries anything beyond the keyword. See [onboarding](onboarding.md). |
| `PLAY0827` | Error | <a id="play0827"></a>An application declares more than one `onboarding` block; it has at most one. |
| `PLAY0828` | Error | <a id="play0828"></a>An `onboarding` block is declared by an application with no `authentication` block. Draft authoring reports it as a warning until the folder is assembled. |
| `PLAY0829` | Error | <a id="play0829"></a>A line of an `onboarding` block is not one of its directives, or a directive is malformed or incomplete (a member invitation without `by` or `grant`, empty `legal terms`, a bad `offering` name). |
| `PLAY0830` | Error | <a id="play0830"></a>An `onboarding` block states the same thing twice: a second `signup`, `legal terms`, `offering`, `emails` or `images`, a second invitation of one kind, or a second template for one email. |
| `PLAY0831` | Error | <a id="play0831"></a>An invitation's `as`, `by` or `grant` names a persona nothing declares. Draft authoring reports it as a warning. |
| `PLAY0832` | Error | <a id="play0832"></a>The `emails` block names an email onboarding does not send; the emails are `invitation`, `welcome` and `signupDeclined`. |
| `PLAY0833` | Error | <a id="play0833"></a>A value is written as inline JSON (`{...}` or `[...]`). Screenplay has no JSON: write the object or list as an indented block - one `member = value` line per member, one `item` line per list element, and `<name> none` for an empty list. The editors offer a quick fix that writes the block; printing the document converts every occurrence. See [structured values](structured-values.md). |
| `PLAY0834` | Error | <a id="play0834"></a>A `statemachine` declaration is malformed: a bad header or unexpected line, a missing or repeated `follows`, a malformed `state`, `entering` or `on` line, a repeated state, or a malformed specification inside it. |
| `PLAY0835` | Error | <a id="play0835"></a>A state machine has no `initial` state, or more than one. |
| `PLAY0836` | Warning | <a id="play0836"></a>A state can never be reached from the initial state by the transitions written under the states. |
| `PLAY0837` | Warning | <a id="play0837"></a>A state that is not `final` has no transition out. |
| `PLAY0838` | Error | <a id="play0838"></a>A `final` state declares transitions out. |
| `PLAY0839` | Error | <a id="play0839"></a>A transition targets a state the state machine does not declare, or a workflow trigger waits for a state its state machine does not declare. |
| `PLAY0840` | Error | <a id="play0840"></a>A state machine names an event, read model, command or workflow that is not declared. |
| `PLAY0841` | Error | <a id="play0841"></a>A state machine or workflow condition (or a `foreach` list) reads a property the subject read model does not have. |
| `PLAY0842` | Error | <a id="play0842"></a>Two unguarded transitions on the same event leave one state, so the second can never be taken. |
| `PLAY1275` | Warning | <a id="play1275"></a>A state's `entering starts <Workflow>` names a workflow that has no trigger for that start. Add `trigger when <StateMachine> enters <State>` for that state, or a `manual` trigger, to the workflow. |
| `PLAY0843` | Error | <a id="play0843"></a>A `workflow` declaration is malformed: a bad header, `for`, node or edge line, a missing `for`, a repeated node name, a malformed duration, or a malformed specification inside it. |
| `PLAY0844` | Error | <a id="play0844"></a>A workflow declares no `trigger` node, so nothing starts a run. |
| `PLAY0845` | Warning | <a id="play0845"></a>A workflow node can never be reached from a trigger. |
| `PLAY0846` | Error | <a id="play0846"></a>A workflow edge points at a node the workflow does not declare. |
| `PLAY0847` | Error | <a id="play0847"></a>A workflow edge leaves a node by an outlet its node kind does not have, or a `decide` node uses a reserved outlet name. |
| `PLAY0848` | Error | <a id="play0848"></a>A `decide` node does not name exactly two outlets, or one of its outlets leads nowhere. |
| `PLAY0849` | Warning | <a id="play0849"></a>A `wait` for an event, or an `approval`, has no `expires after`, so a run can wait forever. |
| `PLAY0850` | Information | <a id="play0850"></a>A `join` has a single incoming branch, so it joins nothing. |
| `PLAY0851` | Error | <a id="play0851"></a>A workflow names a command, event, persona or policy, state machine, read model or collection property that is not declared, or follows a different read model than its state machine. |
| `PLAY0852` | Error | <a id="play0852"></a>An application `time zone`, a command or query `calendar` or a specification `given time zone` names an id that is not a known IANA time zone. Ids are checked, case-sensitively, against an embedded tzdata registry, so the verdict does not depend on the machine. There is no fallback to UTC. |
| `PLAY0853` | Error | <a id="play0853"></a>A command or query `calendar from $context.<member>` names a member other than `timeZone` or a declared `context` time-zone member, the members the host supplies. |
| `PLAY0854` | Error | <a id="play0854"></a>A `context` header or member is malformed, a member has a body, the block is repeated in one file, or it is outside the application root. |
| `PLAY0855` | Error | <a id="play0855"></a>A context member uses an unsupported type. Only `time zone` is supported. |
| `PLAY0856` | Error | <a id="play0856"></a>A context member name is repeated after removing its `@` escape. The first declaration is retained. |
| `PLAY0857` | Error | <a id="play0857"></a>A context member uses reserved `timeZone` or a built-in `$context` root. The member is not retained. |
| `PLAY0858` | Warning | <a id="play0858"></a>A read model repeats the bare `passive` directive; it is idempotent. Keep one directive. Both parsers report this warning. |
| `PLAY0859` | Error | <a id="play0859"></a>A query or screen consumes a passive read model. Remove `passive` if the model is a read surface, or keep it private to command reads. C# only. |
| `PLAY0860` | Warning | <a id="play0860"></a>No command reads a passive read model. Add the intended command read or remove `passive`; passivity is never inferred. C# only. |
| `PLAY0861` | Error | <a id="play0861"></a>A condition exceeds the supported nesting or constructed expression depth of 128. Simplify the condition or split the requirement into named policies. |
| `PLAY0862` | Error | <a id="play0862"></a>A `graph`, its `node` or `edge` declaration, or one of their body lines is malformed. Expected `graph <Name>`, `node <Label>` and `edge <TYPE> source <Label> target <Label> [identified by <property>]`, with typed properties underneath. |
| `PLAY0863` | Error | <a id="play0863"></a>A graph node or edge property has a type that is not a primitive, a concept over a primitive, or an array of those. Nested objects, types and read models are not property values of a graph element. |
| `PLAY0864` | Error | <a id="play0864"></a>A graph node declares no `key` property or more than one. Mark exactly one property `key`; it identifies the node. |
| `PLAY0865` | Error | <a id="play0865"></a>A graph edge names a `source` or `target` label that the graph does not declare as a node. |
| `PLAY0866` | Error | <a id="play0866"></a>A `projection <Name> => graph <Graph>` names a graph that is not declared. |
| `PLAY0867` | Error | <a id="play0867"></a>A graph projection has a `node` or `edge` block for a label or type its graph does not declare. |
| `PLAY0868` | Error | <a id="play0868"></a>A graph projection maps a property, or an `identified by` expression names one, that the declared node or edge does not have; or a specification asserts one. |
| `PLAY0869` | Error | <a id="play0869"></a>`remove with ... detach` appears on an edge. `detach` removes the edges attached to a node and only applies to a node block. |
| `PLAY0870` | Warning | <a id="play0870"></a>A node removal has no `detach` although the graph declares edges that attach to that label. Without `detach` the removal leaves dangling edges; add `detach` or remove the edges first. |
| `PLAY0871` | Error | <a id="play0871"></a>An edge's `identified by` names a property the edge does not declare. |
| `PLAY0872` | Error | <a id="play0872"></a>A graph projection uses a read-model-only construct: `children`, `nested`, `join`, `all`, `clear with`, `remove via join`, `variant`, a projection-level `key`, `sequence` or `automap` block. A graph projection holds `node` and `edge` blocks only. |
| `PLAY0873` | Error | <a id="play0873"></a>A graph projection block is malformed: a `node` or `edge` header, a `from` or `remove with` handler, or a missing `key` (node) or `source` and `target` (edge) expression. |
| `PLAY0874` | Error | <a id="play0874"></a>A graph, node label, edge type or element property is declared twice, or a graph projection builds the same node or edge twice. |
| `PLAY0875` | Error | <a id="play0875"></a>A `given graph` or `then graph` step is malformed. Expected `has node <Label> <key>`, `has edge <TYPE> from <source> to <target> [identified by <identity>]`, and in `then graph` also `no node` and `no edge`, with property assertions underneath. |
| `PLAY0876` | Error | <a id="play0876"></a>A `given graph` or `then graph` step names a graph, node label or edge type that is not declared. |
| `PLAY0877` | Error | <a id="play0877"></a>A graph projection is declared outside a slice, for example in a standalone projection document. Declare it in a slice next to its graph. |
| `PLAY0878` | Error | <a id="play0878"></a>A graph query is malformed: its header, a `match` pattern, a `where` condition or its `return` block. |
| `PLAY0879` | Error | <a id="play0879"></a>A graph query names a graph, node label, edge type, alias or property that is not declared. |
| `PLAY0880` | Error | <a id="play0880"></a>A graph query hop uses an edge that does not connect those two labels in that direction. |
| `PLAY0881` | Error | <a id="play0881"></a>A graph query does not return exactly the properties its read model requires, or returns a property of a different type. |
| `PLAY0882` | Error | <a id="play0882"></a>A graph query condition uses an argument the query does not declare, or compares values of different types. |
| `PLAY0883` | Error | <a id="play0883"></a>A property returned from an `optional match` is assigned to a read-model property that is not optional. |
| `PLAY0884` | Error | <a id="play0884"></a>A graph query uses the same alias twice. |
| `PLAY0885` | Error | <a id="play0885"></a>A graph query uses a construct this version does not have: variable-length paths, `or`, ranges, functions or aggregates. |
| `PLAY0886` | Error | <a id="play0886"></a>A graph handler's `foreach` names a collection inside another, or something that is not a list of a composite type of the event. |
| `PLAY0887` | Error | <a id="play0887"></a>A `user` declaration is not `user <name> ["<display name>"] [as <Persona>, ...]`, or has a line nested under it. |
| `PLAY0888` | Error | <a id="play0888"></a>A `user` plays a persona that no `persona` declaration names. |
| `PLAY0889` | Error | <a id="play0889"></a>Two `user` declarations carry the same name. |
 See [action subjects](action-subjects.md#diagnostics-and-migration)
for triggers and safe fixes. PLAY0319, PLAY0345 and PLAY0346 keep their existing meanings.

## Reading a diagnostic

The CLI prints a diagnostic in the format editors and build servers already parse - the file, the position, the severity, the code, and the message - followed by the offending line and a caret:

```text
nested/broken.play(3,5): error PLAY0028: Unknown slice type 'Wat' - expected StateChange, StateView, Automation or Translate
    3 |     slice Wat DoIt
      |     ^
```

There are three severities. **Error** means the document does not compile. **Warning** means the document compiles but something is very likely wrong - almost always a name nothing declares. **Information** means something worth knowing that changes nothing.

## Why the codes read `PLAY`

The prefix is `PLAY`, after the `.play` documents this compiler reads.

Cratis Arc has its own catalogue, the `SP` codes, for *generating* a `.play` document from C# source. The two run one after the other - Arc generates a document and hands it straight to this compiler to read back - so both sets of diagnostics land in the same build log. A shared prefix would make `SP0034` and a compiler code of the same number indistinguishable at a glance and identical to a `SP\d{4}` filter, which is why the prefixes deliberately have nothing in common. Arc's codes describe what the *generator* could not express; the codes here describe what the *compiler* could not read.

## Codes are permanent

A code is an identifier, not a position in a list.

- A number is **never reused**. When a diagnostic is retired, its number is retired with it and left behind as a gap in the sequence. Handing that number to something else would silently change what an existing suppression means.
- A number is **never renumbered**. Inserting a code in the middle of the catalogue would change the meaning of every code after it.
- A new code is **appended at the end** of the sequence whatever it is about, so the number says when a code was added rather than where it belongs. Use this page, not the numbering, to find the codes for an area.
- A code **outlives its message**. Two constructs hitting the same condition share one code - a property line the parser cannot read reports `PLAY0016` whether it sits in a `type` or in an `event`.

## Reacting to a code

`Diagnostic` carries the code alongside the severity, the message and the location, so a consumer filters on it directly:

```csharp
using Cratis.Screenplay;
using Cratis.Screenplay.Diagnostics;

var result = new ScreenplayCompiler().Compile(source);

// A document assembled a piece at a time refers to events the pieces have not introduced yet,
// so that one warning is expected here and everything else is not.
var unexpected = result.Diagnostics
    .Where(diagnostic => diagnostic.Code != DiagnosticCodes.UnknownEvent)
    .ToList();
```

`DiagnosticCodes` declares every code in this catalogue as a named constant, so the compiler catches a typo that a string literal would not.

## In the editor

The language service behind the VS Code extension and the Monaco editor checks a subset of what the compiler
checks, and it reports **the compiler's code** for every condition in that subset. So the `Unknown type 'Foo'`
you get as a squiggle and the one the CLI prints are the same `PLAY0165`. Click the code in the VS Code
Problems panel or in the Monaco diagnostic hover to open its entry in this reference. The same code is also
available when filtering diagnostics or matching them against a build log:

```typescript
import { diagnosticCodes, validateLines } from '@cratis/screenplay-language';

const unknownTypes = validateLines(lines).filter((issue) => issue.code === diagnosticCodes.unknownType);
```

`diagnosticCodes` names the codes the editor reports, the same way `DiagnosticCodes` names them for the
compiler. A `ValidationIssue` carries the code as `code`, and it reaches the editor: a Monaco marker gets it as
`code`, a VS Code diagnostic as `Diagnostic.code`.

**A few editor checks carry no code, deliberately.** The capture and projection validators enforce structural
rules that no compiler run reports - a capture must include a `source` block, an `append` block must include a
`when` clause - and there is no `PLAY` number for something the compiler never emits. Minting one would make
this catalogue describe two different tools, which is the thing the `PLAY` prefix was chosen to avoid. Those
conditions are reported without a code until the compiler checks them too.

## For tool authors

Use the code and its **declared arguments**, never message text, to identify a diagnostic's subjects. Messages are for people and may be reworded. The C# API exposes `Diagnostic.Arguments`; MCP diagnostic views and this repository's Screenplay tool JSON output serialize it as `arguments`. Text output is unchanged.

Each argument is `{ "kind": "text", "value": "amount" }`, keyed by its declared name. The kinds are `text` (verbatim authored text), `keyword` (stable, never-localized language spelling), `index` (zero-based number), and `declaration` (`{ "kind": "specification", "path": ["Billing", "Invoices", "SendReminder", "Overdue"] }`). A declaration path contains the module if present, features outermost first, the slice if present, then the declaration name. A slice's own name is not repeated. Specification paths use authored names; a separate `case` argument identifies an expanded case.

Published argument names, kinds, meanings and optionality are permanent. Additions are optional arguments or new keyword values; tolerate unknown names and keyword values. Old diagnostics without the field remain readable; diagnostics without subjects use an empty object, `{}`.

### Argument declarations

Codes not listed in this table currently declare no arguments, including `PLAY0198`. Optional arguments are omitted when the reporting site has no such subject. Keyword values below are the closed set the compiler emits, not localized labels.

For `PLAY0524`, `stepIndex` counts each authored `given`, `when` or `then` clause once, in source order, across all forms. Nested lines are part of their step. Synthesized callers and defaults do not count; example and case expansion retain the authored position.

For `PLAY0268` and `PLAY1202`–`PLAY1206`, `subject` is attached by the binder after it finishes, from source position, so a reporting site does not need to know its enclosing declaration. It is the innermost declaration whose node sits at the diagnostic's exact location, else one on the same line of the same file; a refusal with neither, such as a document-level one, carries no `subject`. A value a reporting site already passed is kept. The declaration kinds are `module`, `feature`, `slice`, `command`, `query`, `operation`, `system`, `eventsource`, `event`, `readmodel`, `screen`, `concept`, `type`, `policy`, `persona`, `trigger`, `reaction`, `projection`, `reducer`, `capture`, `specification` and `example`; the path follows the declaration-path rule above. `PLAY0367` and `PLAY0699` name a `command` or `concept` subject, and `PLAY0787` follows them.

| Code | Argument | Kind | Optional | Meaning | Keyword values |
|---|---|---|---|---|---|
| `PLAY0044` | `text` | text | no | The authored mapping line that could not be read. | — |
| `PLAY0075` | `text` | text | no | The authored projection mapping line that could not be read. | — |
| `PLAY0101` | `text` | text | no | The authored mapping line or concrete value that could not be read. | — |
| `PLAY0268` | `subject` | declaration | yes | The innermost declaration that contains the refused construct; absent for document-level refusals. | — |
| `PLAY0268` | `issue` | text | yes | The tracking issue named by the refusal, such as Cratis/Screenplay#600, when it cites one. | — |
| `PLAY0351` | `readmodel` | text | no | The read model named by the fixture. | — |
| `PLAY0351` | `property` | text | no | The missing identifier or key-part property. | — |
| `PLAY0367` | `subject` | declaration | no | The command or concept that owns the match rule. | — |
| `PLAY0367` | `property` | text | yes | The constrained command property; absent for a concept's own value. | — |
| `PLAY0367` | `pattern` | text | no | The decoded match pattern. | — |
| `PLAY0367` | `offset` | index | no | The zero-based UTF-16 offset in the pattern where the problem starts. | — |
| `PLAY0468` | `query` | text | yes | The query reference when known at the reporting site. | — |
| `PLAY0468` | `argument` | text | no | The unknown, repeated or missing argument name. | — |
| `PLAY0514` | `property` | text | no | The authored projection target path. | — |
| `PLAY0518` | `text` | text | no | The authored example declaration line. | — |
| `PLAY0519` | `property` | text | no | The property assigned more than once. | — |
| `PLAY0520` | `example` | text | no | The example declaration name or authored example reference. | — |
| `PLAY0520` | `type` | text | yes | The example's authored type reference when resolving its declaration. | — |
| `PLAY0520` | `kind` | keyword | yes | The resolved but unsupported declaration kind. | event, command, readmodel, concept, type, example |
| `PLAY0521` | `example` | text | no | The colliding example name. | — |
| `PLAY0522` | `example` | text | no | The authored example reference. | — |
| `PLAY0522` | `kind` | keyword | no | The example's actual declaration kind. | event, command, readmodel |
| `PLAY0522` | `expectedKind` | keyword | no | The declaration kind required by the step. | event, command, readmodel |
| `PLAY0523` | `example` | text | no | The example declaration name. | — |
| `PLAY0523` | `type` | text | no | The example's authored type reference. | — |
| `PLAY0523` | `property` | text | yes | The invalid property when the failure concerns a property. | — |
| `PLAY0524` | `specification` | declaration | no | The authored specification declaration, before case expansion. | — |
| `PLAY0524` | `step` | keyword | no | The step's language keyword spelling. | given, given readmodel, when, when append, then |
| `PLAY0524` | `stepIndex` | index | no | The zero-based position among all authored step clauses in source order. | — |
| `PLAY0524` | `property` | text | no | The required property missing from the effective fixture. | — |
| `PLAY0524` | `type` | text | no | The effective step's type reference. | — |
| `PLAY0524` | `example` | text | yes | The example used by the step. | — |
| `PLAY0524` | `case` | text | yes | The named case supplying this expanded specification. | — |
| `PLAY0524` | `parameter` | text | yes | The case parameter supplying the failing value when known. | — |
| `PLAY0525` | `example` | text | no | The example whose value or destination cannot be admitted. | — |
| `PLAY0526` | `example` | text | no | The non-event example declaring a route. | — |
| `PLAY0583` | `case` | text | yes | The named case when known at the reporting site. | — |
| `PLAY0583` | `parameter` | text | yes | The parameter assigned by the case when known. | — |
| `PLAY0583` | `type` | text | yes | The declared parameter type when available. | — |
| `PLAY0583` | `text` | text | yes | The authored value or nested line that could not be read. | — |
| `PLAY0699` | `subject` | declaration | no | The command or concept that owns the match rule. | — |
| `PLAY0699` | `property` | text | yes | The constrained command property; absent for a concept's own value. | — |
| `PLAY0699` | `pattern` | text | no | The decoded match pattern. | — |
| `PLAY0699` | `offset` | index | no | The zero-based UTF-16 offset in the pattern where the problem starts. | — |
| `PLAY0803` | `subject` | declaration | no | The command or concept that owns the match rule. | — |
| `PLAY0803` | `property` | text | yes | The constrained command property; absent for a concept's own value. | — |
| `PLAY0803` | `pattern` | text | no | The decoded match pattern. | — |
| `PLAY0803` | `offset` | index | no | The zero-based UTF-16 offset of the ambiguous subexpression. | — |
| `PLAY0781` | `command` | declaration | no | The command declaring the read. | — |
| `PLAY0781` | `read` | text | no | The read model name or alias as the command reads it. | — |
| `PLAY0781` | `readModel` | declaration | no | The read model declaration that cannot be protected. | — |
| `PLAY0781` | `reason` | keyword | no | The closed refusal reason, the name of the decision-read refusal. | reducer, join, children, open-subscription, payload-key, by-parts, no-removal, empty-handled-set, named-source-or-stream, singleton, key-type, generated-key, optional-key, collection-key, stream-scope-required, all-streams, stream-id-required, stream-scope-mismatch, reducer-dependencies, reducer-filters, stream-reducer |
| `PLAY0782` | `command` | declaration | no | The command declaring the read. | — |
| `PLAY0782` | `read` | text | no | The read model name or alias as the command reads it. | — |
| `PLAY0783` | `command` | declaration | no | The command declaring both reads and concurrency. | — |
| `PLAY0784` | `path` | text | no | The authored read path that resolves to no declared read and view property. | — |
| `PLAY0784` | `read` | text | no | The first path segment, the read name or alias that resolves to no declared read. | — |
| `PLAY0784` | `command` | declaration | no | The command whose read path is unknown. | — |
| `PLAY0785` | `path` | text | no | The authored read path that names a repeated read model. | — |
| `PLAY0785` | `read` | text | no | The read model name read more than once. | — |
| `PLAY0785` | `command` | declaration | no | The command whose read path is ambiguous. | — |
| `PLAY0787` | `subject` | declaration | no | The command or concept that owns the match rule. | — |
| `PLAY0787` | `property` | text | yes | The constrained command property; absent for a concept's own value. | — |
| `PLAY0787` | `pattern` | text | no | The decoded match pattern. | — |
| `PLAY0790` | `profile` | text | no | The ui profile that names the template. | — |
| `PLAY0790` | `template` | text | no | The template name that nothing declares, or the blueprint does not ship. | — |
| `PLAY0790` | `blueprint` | text | yes | The blueprint a template was expected from. | — |
| `PLAY0791` | `profile` | text | no | The ui profile that uses the legacy `layout` line. | — |
| `PLAY0791` | `template` | text | no | The layout name the line selects. | — |
| `PLAY0792` | `profile` | text | no | The ui profile that names the blueprint. | — |
| `PLAY0792` | `template` | text | no | The template that was taken from the blueprint. | — |
| `PLAY0792` | `blueprint` | text | no | The blueprint the profile does not list or the host has not installed. | — |
| `PLAY0793` | `profile` | text | no | The ui profile that names the root template. | — |
| `PLAY0793` | `template` | text | no | The root template. | — |
| `PLAY0793` | `blueprint` | text | no | The blueprint whose installed version does not satisfy the pin. | — |
| `PLAY0793` | `version` | text | no | The version range that is pinned, or the default `^` pin of the installed version. | — |
| `PLAY0794` | `profile` | text | no | The ui profile that names the root template. | — |
| `PLAY0794` | `template` | text | no | The template that cannot be the application's shell. | — |
| `PLAY0794` | `blueprint` | text | yes | The blueprint the template comes from. | — |
| `PLAY0795` | `profile` | text | no | The ui profile that names the root template. | — |
| `PLAY0795` | `template` | text | no | The root template that has no content slot. | — |
| `PLAY0795` | `blueprint` | text | yes | The blueprint the template comes from. | — |
| `PLAY0795` | `slot` | text | no | The slot the screens' content is placed in. | — |
| `PLAY0796` | `profile` | text | no | The ui profile that sets the option. | — |
| `PLAY0796` | `template` | text | no | The root template that does not expose the option. | — |
| `PLAY0796` | `blueprint` | text | yes | The blueprint the template comes from. | — |
| `PLAY0796` | `option` | text | no | The option name. | — |
| `PLAY0797` | `profile` | text | no | The ui profile whose appearance is invalid. | — |
| `PLAY0797` | `value` | text | no | The color scheme, accent, corners or identity value as authored. | — |
| `PLAY0799` | `profile` | text | no | The ui profile that names the template. | — |
| `PLAY0799` | `template` | text | no | The template that cannot start a screen in a feature. | — |
| `PLAY0799` | `blueprint` | text | yes | The blueprint the template comes from. | — |
| `PLAY0800` | `subject` | declaration | no | The command whose handler requires a constrained implementation attachment. | — |
| `PLAY0810` | `query` | text | no | The performer query that declares the argument. | — |
| `PLAY0810` | `argument` | text | no | The context-sourced argument that cannot be supplied to the performer. | — |
| `PLAY1167` | `count` | text | no | The number of distinct resolved exposed operations, in decimal. | — |
| `PLAY1167` | `recommendedMaximum` | text | no | The recommended maximum number of exposed operations, in decimal. | — |
| `PLAY1181` | `property` | text | no | The mapped event property. | — |
| `PLAY1181` | `clock` | text | no | The authored clock form. | — |
| `PLAY1181` | `expected` | text | no | The required scalar primitive. | — |
| `PLAY1187` | `key` | text | no | The key the catalog lacks. | — |
| `PLAY1187` | `locale` | text | no | The locale of the catalog that lacks the key. | — |
| `PLAY1187` | `definedIn` | text | no | The locale of the first catalog in the family, in ordinal locale order, that defines the key. | — |
| `PLAY1188` | `key` | text | no | The translated key. | — |
| `PLAY1188` | `locale` | text | no | The locale whose value differs. | — |
| `PLAY1188` | `reference` | text | no | The locale the placeholders are compared with. | — |
| `PLAY1188` | `missing` | text | yes | Comma-separated placeholder names the reference uses and this value does not. | — |
| `PLAY1188` | `extra` | text | yes | Comma-separated placeholder names this value uses and the reference does not. | — |
| `PLAY1189` | `key` | text | no | The key whose value is invalid. | — |
| `PLAY1189` | `locale` | text | yes | The catalog's locale, when its file name has one. | — |
| `PLAY1189` | `offset` | index | no | The zero-based UTF-16 offset in the value where the problem starts. | — |
| `PLAY1189` | `reason` | text | no | What is wrong at that offset. | — |
| `PLAY1190` | `locale` | text | yes | The catalog's locale, when its file name has one. | — |
| `PLAY1190` | `key` | text | yes | The key the line starts with, when it starts with a key and '='. | — |
| `PLAY1190` | `text` | text | no | The trimmed line. | — |
| `PLAY1202` | `subject` | declaration | yes | The projection that contains the template. | — |
| `PLAY1203` | `subject` | declaration | yes | The projection that contains the template. | — |
| `PLAY1204` | `subject` | declaration | yes | The projection that contains the template. | — |
| `PLAY1205` | `subject` | declaration | yes | The projection that contains the template. | — |
| `PLAY1206` | `subject` | declaration | yes | The projection that contains the template. | — |
| `PLAY1237` | `detail` | text | no | The declared identity detail. | — |
| `PLAY1237` | `position` | text | no | The authorization or availability position. | — |
| `PLAY1240` | `query` | text | no | The query name. | — |
| `PLAY1240` | `part` | text | no | The query key part. | — |
| `PLAY1240` | `source` | text | no | The authored value source. | — |
| `PLAY1241` | `query` | text | no | The query name. | — |
| `PLAY1241` | `part` | text | no | The query key part. | — |
| `PLAY1241` | `type` | text | no | The authored part type. | — |
| `PLAY1256` | `issue` | text | no | The tracking issue for command approval. | — |

## The catalogue

### The document and its top level

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0001` | Error | <a id="play0001"></a>A line at the top level of a document opens with a word nothing at that level is declared by. |
| `PLAY0002` | Error | <a id="play0002"></a>A `domain` line is not `domain <Qualified.Name>`. |
| `PLAY0003` | Error | <a id="play0003"></a>A document declares a domain more than once, and a document has at most one. |
| `PLAY0004` | Error | <a id="play0004"></a>`domain` is declared after another construct, and it names what the whole document is about. |
| `PLAY0005` | Error | <a id="play0005"></a>An `import` line is not `import <Qualified.Name> [from "<origin>"]`, or its origin metadata is invalid. |
| `PLAY0006` | Warning | <a id="play0006"></a>A line is indented with tabs, and Screenplay decides nesting from spaces. |

### Event sources and command streams

Event-source declarations and command stream routes are admitted by ESM v8.
Property-path mappings remain refused with `PLAY0268`; unconstrained or unresolved file/inline handler commands retain `PLAY0800`. Binding reports `PLAY0273`
for generated mappings, stored-name collisions (including pin-versus-name), the reserved stored source name
`Default`, the reserved stored stream name `All` (including `id "All"`), or a routed fixture whose source identifier type cannot be resolved. Reserved-name checks are binding-only; authoring validation still accepts the declarations. For `All`, [rename the stream without retaining that stored-name pin](event-sources.md#rename-a-source-or-stream).
A stream reference selects a classification, never the identity destination supplied by `for`.
Handler commands may author routes without declaring their returned events.

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0503` | Error | <a id="play0503"></a>An event source or its source-owned stream has invalid syntax, a repeated directive or physical declaration, an invalid rename pin, or an optional, collection or known composite identifier type. Composite stream-id blocks also refuse fewer than two parts, duplicate names, modifiers, children, empty/repeated headers and mixed scalar/block forms. Duplicate physical sources make their child ownership ambiguous. |
| `PLAY0504` | Error | <a id="play0504"></a>A known source's stream does not resolve uniquely, or a command route or stream-id mapping is invalid, missing or incompatible, including missing, unknown, duplicated or mismatched-shape composite parts. Scalar literals and composite literal parts refuse empty, non-NFC or ill-formed text and integers outside ±9007199254740991 in Double numeric mode. A command identifier or known production destination type differing from the source's nominal identifier type is refused, never silently retargeted. |
| `PLAY0505` | Error | <a id="play0505"></a>An exact `stream Source.Stream` header resolves both to one source-owned stream and to a viable imported value type. Both candidates remain visible; neither is selected automatically. |
| `PLAY0506` | Error | <a id="play0506"></a>A known scalar stream-id or composite part type falls outside text and UUID values and their nominal concepts, plus integer-backed concepts. Bare Int is rejected. Other types need a future portable formatting contract. Unavailable imported shapes remain unresolved. |
| `PLAY0507` | Information | <a id="play0507"></a>A source or stream's rename-only `id` pin repeats its current name. New declarations omit the pin. |
| `PLAY0547` | Error | <a id="play0547"></a>A specification routing directive or composite part block is malformed, empty, repeated, conflicting, has invalid children, or leaves effective `no stream` on a `given` or `when append` event. Event examples and redelivery locators may carry `no stream`. |
| `PLAY0548` | Error | <a id="play0548"></a>A `when <Command>` occurrence declares `stream` or `no stream`; the route belongs to the command declaration. |
| `PLAY0549` | Error | <a id="play0549"></a>A specification stream reference is missing or ambiguous, its key mapping is missing or superfluous, or the scalar stream id or composite part is nonliteral or incompatible, or contains empty, non-NFC or ill-formed text or an integer outside ±9007199254740991 in Double numeric mode. Composite routes require every declared part exactly once and refuse unknown/duplicate names and mismatched scalar/block forms. |
| `PLAY0550` | Error | <a id="play0550"></a>A routed `given` or `when append` lacks `for`, a routed identity is not a compatible concrete literal, or a source without `identifier` has no unambiguous known producer destination type. |
| `PLAY0551` | Error | <a id="play0551"></a>A `then` route or destination type contradicts the command under test, which is the event's only producer in the whole model. Other producers defer the comparison. |

Command headers are classified against the complete immutable compilation input, including resolved file
imports. `@stream Qualified.Type`, `stream String` and modified property forms remain properties;
production `stream = value` and `stream String = value` remain payload mappings. When neither a source
nor a property type resolves, the header keeps its legacy property interpretation and unknown-type
evidence, including deeper legacy command members. A misspelled source name cannot be distinguished
from an unresolved qualified property by spelling alone. Stream-id children do not override this rule.
Candidate discovery uses the same inline-language registry as the committed parse; registered code
payloads cannot declare sources or property types.

Syntax JSON retains every ambiguous or duplicate header in `CommandSyntax.streamCandidates`, including
its property interpretation when ambiguous. `stream` holds at most one unambiguous route. Deeper legacy
properties remain command members, without duplicating the candidate property. Such invalid drafts
cannot be printed or expanded into `.play` files: export throws `InvalidSyntaxJson` rather than selecting
an interpretation or dropping a header. Retain syntax JSON until you repair the draft. Use `@stream`
for an intended qualified property, or remove the competing type interpretation for an intended route;
remove duplicate route headers before export.

### Concepts

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0007` | Error | <a id="play0007"></a>A `concept` line is not `concept <Name> : <Type>`. |
| `PLAY0008` | Error | <a id="play0008"></a>A concept is declared over a primitive the language does not have. |
| `PLAY0009` | Error | <a id="play0009"></a>A value of an enumeration concept is not an identifier. |
| `PLAY0010` | Error | <a id="play0010"></a>A line in a concept body opens with a word a concept declares nothing by. |
| `PLAY0011` | Warning | <a id="play0011"></a>A value of an enumeration is called `validate`, which the concept body reads as an empty validate block. |
| `PLAY0012` | Error | <a id="play0012"></a>A concept gives a reason, scope or personal-data qualifier for a marker it does not carry. |
| `PLAY0013` | Error | <a id="play0013"></a>A concept gives the reason for one attribute more than once. |
| `PLAY0515` | Error | <a id="play0515"></a>A concept marked `pii` or `secret` is used as a command identifier, an explicit `for` destination, an event source identifier, a scalar stream id type, a composite stream id part type, or a command route mapping source (including nested property paths). The message names the attribute and position, never a value. A mapping using the same protected concept already reported at its resolved stream-id declaration is not reported again; a different protected source concept is still reported. Specification route literals rely on their declaration's check. Use a surrogate `Uuid` identifier and keep personal data or operational secrets as properties. Reaction destinations also check values typed directly in the trigger clause, even for an undeclared or registered trigger. When a reaction source names both an event and a declared trigger, a protected destination in the resolved event shape or the trigger clause is rejected. |
| `PLAY0653` | Warning | <a id="play0653"></a>A concept header repeats a compliance marker, including `pii personal`. Both compilers keep the first marker for each wire identity and attach body settings to it; canonical printing writes one marker. The concept-line repair removes later tokens with `PreserveTrivia`. |
| `PLAY0565` | Information | <a id="play0565"></a>Legacy `@pii`, `sensitive` or `@sensitive` spelling. Use bare `pii`/`secret`; per-line and document repairs preserve notes and trivia. |
| `PLAY0566` | Error | <a id="play0566"></a>Unknown concept compliance marker; expected `pii`, `personal` or `secret`. |
| `PLAY0567` | Error | <a id="play0567"></a>Scope belongs to `secret` and must be `subject`, `namespace` or `global`. |
| `PLAY0568` | Error | <a id="play0568"></a>A concept declares secret scope more than once. |
| `PLAY0569` | Warning | <a id="play0569"></a>Explicit secret scope on `pii secret` is ignored because only Chronicle `[PII]` renders. |
| `PLAY0570` | Error | <a id="play0570"></a>Invalid personal-data qualifier or unknown Art. 9(1) category. |
| `PLAY0571` | Error | <a id="play0571"></a>A concept declares more than one `pii special` category. |
| `PLAY0590` | Error | <a id="play0590"></a>An event marks more than one data-subject property; each extra mark names the first. Choose one; no automatic repair is safe. |
| `PLAY0591` | Error | <a id="play0591"></a>A subject must be a required scalar String, Uuid or their concepts, or an Int-backed concept. Optional values, collections, composites, bare Int, enums, Decimal, Bool, Date, DateTime and Time are refused. |
| `PLAY0592` | Error | <a id="play0592"></a>A subject concept is pii or secret; EventContext.Subject is plaintext. Use a surrogate identity. |
| `PLAY0593` | Error | <a id="play0593"></a>The subject modifier belongs only to event properties, not commands, types, operation inputs, trigger or reaction data or response fields (decision 0008). |
| `PLAY0594` | Error | <a id="play0594"></a>Read model subject marks are not yet supported (decision 0209, #559). |
| `PLAY0595` | Error | <a id="play0595"></a>Subject is duplicated or out of modifier order. Write each modifier once: Type optional generated identifier subject. |

### Processing purposes

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0596` | Error | <a id="play0596"></a>Invalid purpose declaration, reference or field syntax. |
| `PLAY0597` | Error | <a id="play0597"></a>Unknown basis, condition or erasure-exception value. |
| `PLAY0598` | Error | <a id="play0598"></a>A purpose repeats a singleton field. |
| `PLAY0599` | Error | <a id="play0599"></a>A purpose name is declared more than once. |
| `PLAY0600` | Warning | <a id="play0600"></a>A purpose reference does not resolve. |
| `PLAY0601` | Warning | <a id="play0601"></a>Interest is declared without basis legitimateInterests, or that basis has no nonblank interest statement. |
| `PLAY0602` | Warning | <a id="play0602"></a>Opt-in purposes check: a slice carries pii without a declared purpose in scope. |
| `PLAY0603` | Warning | <a id="play0603"></a>Opt-in purposes check: special-category data lacks a purpose's condition. |
| `PLAY0604` | Warning | <a id="play0604"></a>Opt-in purposes check: criminal data lacks a purpose's authorization. |
| `PLAY0605` | Warning | <a id="play0605"></a>Opt-in purposes check: a purpose has no basis. |
| `PLAY0606` | Warning | <a id="play0606"></a>Opt-in purposes check: a purpose is never referenced. |

These are structural findings, not legal verdicts. See [Processing purposes](purposes.md).

### Types

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0014` | Error | <a id="play0014"></a>A `type` line is not `type <Name>`. |
| `PLAY0015` | Error | <a id="play0015"></a>A type declares no properties, and a type is the properties it holds. |
| `PLAY0016` | Error | <a id="play0016"></a>A property line is not `<name> <Type>`. |
| `PLAY0017` | Error | <a id="play0017"></a>A property outside a command is marked as the identifier, which only a command property can be. |

### Events

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0018` | Error | <a id="play0018"></a>An `event` line is not `[public] event <Name> [generation <N>] [from "<origin>"]`, or its visibility/origin metadata is invalid. |
| `PLAY0019` | Error | <a id="play0019"></a>A property of an event is marked as the identifier, and an event never carries its event source id. |
| `PLAY0020` | Warning | <a id="play0020"></a>A property called `tag` is read by the event body as a static tag rather than as a property. |
| `PLAY0446` | Error | <a id="play0446"></a>An event generation is zero, exceeds the 32-bit generation range, or uses Chronicle's reserved unspecified value (4294967295). |
| `PLAY0447` | Error | <a id="play0447"></a>The same event in one slice declares a generation twice; two unmarked declarations are both generation 1 and therefore duplicate. |
| `PLAY0448` | Error | <a id="play0448"></a>An event in one slice omits a generation between 1 and its latest generation. |

### Modules, features, slices and layouts

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0021` | Error | <a id="play0021"></a>A `module` line is not `module <Name>`. |
| `PLAY0022` | Error | <a id="play0022"></a>A line in a module body opens with a word a module declares nothing by. |
| `PLAY0023` | Error | <a id="play0023"></a>A `feature` line is not `feature <Name>`. |
| `PLAY0024` | Error | <a id="play0024"></a>A line in a feature body opens with a word a feature declares nothing by. |
| `PLAY0025` | Error | <a id="play0025"></a>A slot declared by a layout, screen template or dialog template is not an identifier optionally followed by `contributes`. |
| `PLAY0026` | Error | <a id="play0026"></a>A line in a layout, screen template or dialog template body opens a block none of them declares anything by. |
| `PLAY0027` | Error | <a id="play0027"></a>A `slice` line is not `slice <Type> <Name>`, or direction is malformed, repeated or declared outside Translate. Legacy directionless translations remain accepted. |
| `PLAY0028` | Error | <a id="play0028"></a>A slice is declared with a type the language does not have. |
| `PLAY0029` | Warning | <a id="play0029"></a>A line in a slice body opens with a word a slice declares nothing by. This includes a slice-local `type`: its block is skipped, not registered as a reusable type. |

### Personas

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0030` | Error | <a id="play0030"></a>A `persona` line is not `persona <Name>`. |
| `PLAY0031` | Error | <a id="play0031"></a>A policy line in a persona body is not `policy <Name>`. |
| `PLAY0032` | Error | <a id="play0032"></a>A line in a persona body opens with a word a persona declares nothing by. |

### Commands

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0033` | Error | <a id="play0033"></a>A `command` line is not `command <Name>`. |
| `PLAY0034` | Error | <a id="play0034"></a>A line in a command body opens with a word a command declares nothing by. |
| `PLAY0035` | Retired | <a id="play0035"></a>No longer reported. Pending and attached command handlers may declare unconditional `produces` as result contract v1. This code remains reserved forever. |
| `PLAY0800` | Error | <a id="play0800"></a>A file/inline command handler lacks a constrained result contract or resolved nonempty language-tagged body. Unconditional `produces` (result contract v1) or a handler `may produce` set (result contract v2, ESM v35) plus a resolved attachment binds without this diagnostic. The `subject` argument identifies the command; hosts switch on this code rather than matching message text. The message names the failed condition when the command declares a `produces` (a conditional `produces ... when`, or an empty, unresolved or hinted body); the fix is an unconditional `produces <Event>` or a handler `may produce` set beside a resolved handler body, or separate commands for conditional outcomes. A command with no `produces` and no `may produce` keeps the short message. See [what a handler body can and cannot do](commands.md#what-a-handler-body-can-and-cannot-do). |
| `PLAY0695` | Information | <a id="play0695"></a>A described command is admitted in ESM v23 but its pending payload implementation needs a target. The message names the command and RequirementId. |
| `PLAY0696` | Error | <a id="play0696"></a>A pending command handler has no productions, including response-only commands. Source remains valid; executable binding requires at least one production. |
| `PLAY0697` | Error | <a id="play0697"></a>A pending command handler has conditional productions (`produces when`). Result contract v1 requires unconditional productions. |
| `PLAY0698` | Error | <a id="play0698"></a>A pending command handler intent coexists with another `handler` occurrence, including another pending intent. Keep one handler; the error is located at the second occurrence. |
| `PLAY0036` | Error | <a id="play0036"></a>A command marks more than one property as its identifier. |
| `PLAY0037` | Error | <a id="play0037"></a>A `concurrency` line carries anything beyond the keyword. |
| `PLAY0038` | Error | <a id="play0038"></a>A command declares more than one concurrency block, and a command has at most one. |
| `PLAY0039` | Error | <a id="play0039"></a>A line in a concurrency block names a dimension the block does not have. |
| `PLAY0040` | Error | <a id="play0040"></a>A dimension of a concurrency block is not written the way that dimension is written. |
| `PLAY0041` | Error | <a id="play0041"></a>A concurrency block states one dimension more than once. |
| `PLAY0042` | Error | <a id="play0042"></a>A `produces` line is neither `produces <EventType>` nor `produces when <condition>`. |
| `PLAY0043` | Error | <a id="play0043"></a>A `produces when` condition is followed by no event to produce. |
| `PLAY0044` | Error | <a id="play0044"></a>A mapping line is not `<property> = <source>`. |
| `PLAY0045` | Error | <a id="play0045"></a>A handler names neither a `file`, an inline code block nor an explicit `implementation` wrapper. |
| `PLAY0046` | Error | <a id="play0046"></a>A line in a handler body opens with a word a handler declares nothing by. |

### Queries

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0047` | Error | <a id="play0047"></a>A `query` line is not `query <Name> => [observable] <ReadModel>`. |
| `PLAY0048` | Error | <a id="play0048"></a>A line in a query body opens with a word a query declares nothing by. |
| `PLAY0049` | Error | <a id="play0049"></a>A `by` or `filter` parameter is not `<keyword> <name> <Type> [from <source>]`. |
| `PLAY0050` | Error | <a id="play0050"></a>A `performer` line carries anything beyond the keyword. |
| `PLAY0051` | Error | <a id="play0051"></a>A query declares more than one performer, and a query has at most one. |
| `PLAY0052` | Error | <a id="play0052"></a>A performer names neither a `file` nor an inline code block. |
| `PLAY0053` | Error | <a id="play0053"></a>A line in a performer body opens with a word a performer declares nothing by. |
| `PLAY0810` | Error | <a id="play0810"></a>A performer query declares a `by` key, key part, or `filter` argument sourced from `$context` or `$identity`. The message and arguments name the query and argument. Use a caller-supplied argument instead. Both compilers report `$identity`; only native binding reports `$context`. |
| `PLAY1263` | Error | <a id="play1263"></a>A query with a `performer` declares its own `available` gate. Put `available` on the enclosing slice, or answer the query without a performer. |

### Projections

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0054` | Error | <a id="play0054"></a>A projection document holds a top level line that does not open a `projection`. |
| `PLAY0055` | Error | <a id="play0055"></a>A projection document declares no projection at all. |
| `PLAY0056` | Error | <a id="play0056"></a>A `projection` line is not `projection <Name> [=> <ReadModel>]`. |
| `PLAY0057` | Error | <a id="play0057"></a>A projection declares no directives, so it builds nothing. |
| `PLAY0058` | Error | <a id="play0058"></a>A line in a projection body opens with a word a projection declares nothing by. |
| `PLAY0059` | Error | <a id="play0059"></a>A projection declares more than one key. |
| `PLAY0060` | Error | <a id="play0060"></a>A `from` block declares more than one key. |
| `PLAY0061` | Error | <a id="play0061"></a>A `from` line names no event to read from. |
| `PLAY0062` | Error | <a id="play0062"></a>An event reference is not a name the language can read as one. |
| `PLAY0063` | Error | <a id="play0063"></a>A `join` line is not `join <property> on <key>`. |
| `PLAY0064` | Error | <a id="play0064"></a>A join block holds a line that is not `with <EventType>`. |
| `PLAY0065` | Error | <a id="play0065"></a>A `children` line is not `children <collection> identified by <key>`. |
| `PLAY0066` | Error | <a id="play0066"></a>A `nested` line is not `nested <property>`. |
| `PLAY0067` | Error | <a id="play0067"></a>A nested block reads from no event, so nothing ever fills it. |
| `PLAY0068` | Error | <a id="play0068"></a>A `remove` line is neither `remove with <EventType>` nor `remove via join on <EventType>`. |
| `PLAY0069` | Error | <a id="play0069"></a>A remove block holds a line other than `parent`. |
| `PLAY0070` | Error | <a id="play0070"></a>A `clear` line is not `clear with <EventType>`. |
| `PLAY0071` | Error | <a id="play0071"></a>`clear with` is written where there is nothing to clear. |
| `PLAY0072` | Error | <a id="play0072"></a>A part of a composite key is not `<property> = <expression>`. |
| `PLAY0073` | Error | <a id="play0073"></a>A composite key part is a template expression, which a key cannot be. |
| `PLAY0074` | Error | <a id="play0074"></a>A composite key declares no parts. |
| `PLAY0075` | Error | <a id="play0075"></a>A mapping line in a projection is not one the language can read. |
| `PLAY0452` | Warning | <a id="play0452"></a>More than one `automap` or `no automap` appears in the same projection scope. The last setting wins; printing preserves the authored settings and their individual comments. |
| `PLAY0514` | Warning | <a id="play0514"></a>A projection mapping, `children`, or `nested` target is absent from the declared read-model or element shape. Unknown or imported shapes are not guessed. |
| `PLAY1142` | Warning | <a id="play1142"></a>A projection or reducer copies a value whose concept is marked `secret` (including `pii secret`) into a read-model property, so the value becomes part of the read model and its query results. Reported for an explicit mapping whose target or source event property has a secret concept, for a property AutoMap fills from a same-named secret event property, and for a reducer that builds a read-model property with a secret concept. Metadata, literal and aggregate sources are not reported. The message names the projection or reducer, the concept and the read-model property path. There is no automatic repair: decide whether the read model needs the value at all. |
| `PLAY1143` | Warning | <a id="play1143"></a>Opt-in `personas` check: every command and query a screen binds is definitely denied to every declared persona's synthesized caller, so the screen offers them nothing. |
| `PLAY1264` | Error | <a id="play1264"></a>`include unmatched joins` appears more than once in an `all` block or in an `all` block below the root of a projection. There is no automated repair: removing or moving it would change which instances receive the mappings. |
| `PLAY1268` | Error | <a id="play1268"></a>A query day difference is malformed, uses unsupported operands or a conflicting name, is declared on an unsupported query, or is used in a query filter, tone or another computed field. |
| `PLAY1269` | Error | <a id="play1269"></a>A stream id prefix must be one nonempty Unicode NFC string without control characters, with no child lines, on a stream that declares `streamId`. |

### Reducer instance identity

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0690` | Warning | <a id="play0690"></a>A fully known observed event has only nominal event-source identity domains different from a reducer-backed scalar instance query's `by` type, or complete producer provenance across a reducer's events contains several nominal identity domains. The latter emits one reducer warning instead of repeating query warnings. Native C# compilation only; editors preserve supplied native findings. |

For example, this authoring model queries a month while its reducer's instances follow resource identities:

```screenplay
concept ResourceId : String
concept Month : String
module Work
  feature Reporting
    slice StateView Totals
      event Recorded
        resource ResourceId
        month Month
      readmodel Totals
        month Month key
      reducer Fold => Totals
        on Recorded
      query ByMonth => Totals
        by month Month
    slice StateChange Record
      command Record
        resource ResourceId identifier
        month Month
        produces Recorded
          for resource
          resource = resource
          month = month
```

`ByMonth` reports `PLAY0690`: `Month` and `ResourceId` are distinct nominal concepts even though both wrap text. The declared read-model key does not reroute a reducer. A stream partition keyed by month would not do so either. Use a [projection property key](projections/keys.md) on each relevant `from` to aggregate by a payload value, or a [join](projections/joins.md) to update related existing instances. A join never creates them; there is no automatic reducer-to-projection repair.

The analysis examines every producer across the assembled application, not just the first command or the reducer's slice. It applies source/stream filters before comparing destinations, including production routes overriding command routes. It compares required scalar nominal declarations, not property spelling, primitive backing, stream ids, source catalog ids or fixture values. Equal types do not prove equal runtime IDs, and distinct concepts can encode equal values: this is a likely modeling mistake, not proof that an instance can never exist.

Known destinations are command `for` paths, implicit inline identifiers, a plain production's generated command identifier, and explicitly typed reaction/refusal `for` destinations. Any other plain production without `for` lands on an identity the request allocates, not on the command's identifier (see [Where an event lands](commands.md#where-an-event-lands)), so it remains unknown; fixture-typing UUID fallbacks are not identity evidence either. Events appended by top-level `seed` blocks also retain unknown provenance. Ambiguous command routes remain unknown when applying an observer filter. **Events produced by reactions without an explicit `for`, captures or code are not compared.** Foreign/public-origin events and unresolved, ambiguous, nullable or collection destination types remain unknown. An unknown producer suppresses a query comparison for that event, but a different fully known event may still warn; a multi-domain reducer warning requires complete provenance across its feasible events. No producer is unknown evidence, not an empty successful comparison. Code with undeclared outputs conservatively leaves potential event provenance unknown. The check does not read or execute reducer attachments.

Collection queries, performer-served or unbuilt views, projection-backed views, public-event reducer targets and invalid/composite lookup shapes do not trigger the query warning. The ordinary native CLI check and MCP `diagnostics` report it without executable binding or opt-in completeness checks; `--warnaserror` on the standalone tool treats it like other warnings. Local TypeScript validation does not perform this analysis; see [Editor diagnostics](editor-diagnostics.md).

### Captures

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0076` | Error | <a id="play0076"></a>A capture document holds a top level line that does not open a `capture`. |
| `PLAY0077` | Error | <a id="play0077"></a>A capture document declares no capture at all. |
| `PLAY0078` | Error | <a id="play0078"></a>A `capture` line is not `capture <Name>`. |
| `PLAY0079` | Error | <a id="play0079"></a>A line in a capture body opens with a word a capture declares nothing by. |
| `PLAY0080` | Error | <a id="play0080"></a>A map entry is not `<property> = <source> [translate]`. |
| `PLAY0081` | Error | <a id="play0081"></a>A translation is not `"<source>" => <target>`. |
| `PLAY0082` | Error | <a id="play0082"></a>A `split` line is not `split <property> by "<separator>"`. |
| `PLAY0083` | Error | <a id="play0083"></a>A target of a split is not a property path. |
| `PLAY0084` | Error | <a id="play0084"></a>An `append` line is not `append <EventType>`. |
| `PLAY0085` | Error | <a id="play0085"></a>A line in an append body opens with a word an append declares nothing by. |
| `PLAY0086` | Error | <a id="play0086"></a>A `when` line names no trigger. |
| `PLAY0087` | Error | <a id="play0087"></a>A `when` clause is not one of the shapes a trigger is written in. |
| `PLAY0088` | Error | <a id="play0088"></a>A value transition is not `when <Path> from <value> to <value>`. |
| `PLAY0089` | Error | <a id="play0089"></a>A `when` clause combines properties with both `and` and `or`. |
| `PLAY0090` | Error | <a id="play0090"></a>A `when` combinator is followed by no property. |
| `PLAY0091` | Error | <a id="play0091"></a>A line in a children or nested block is neither `map` nor `append`. |

### Specifications

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0092` | Error | <a id="play0092"></a>A specification document holds a top level line that opens neither a `specification` nor an `example`. |
| `PLAY0093` | Error | <a id="play0093"></a>A specification document declares no specification at all. |
| `PLAY0094` | Error | <a id="play0094"></a>A `specification` line is not `specification <Name>`. |
| `PLAY0095` | Error | <a id="play0095"></a>A line in a specification body opens with a word a specification declares nothing by. |
| `PLAY0096` | Error | <a id="play0096"></a>A `when` line is not `when <CommandType>`. |
| `PLAY0097` | Error | <a id="play0097"></a>A specification issues more than one command, and a specification is one example. |
| `PLAY0098` | Error | <a id="play0098"></a>A `then error` line is neither `then error` nor `then error "<reason>"`. |
| `PLAY0099` | Error | <a id="play0099"></a>A `given readmodel` or `then readmodel` line does not name a read model type. |
| `PLAY0100` | Error | <a id="play0100"></a>A `given` or `then` line does not name an event type. |
| `PLAY0101` | Error | A value a specification step states is not `<property> = <value>`. |
| `PLAY0453` | Error | <a id="play0453"></a>A `then no readmodel` line lacks a view or key, uses `exactly`, or has child mappings. |
| `PLAY0518` | Error | <a id="play0518"></a>An example declaration is not `example <Name> : <EventOrCommandOrReadModel>`. |
| `PLAY0519` | Error | <a id="play0519"></a>A fixture assigns the same property more than once, including across a step's inline assignment and indented body. Assign it once; overriding a value from an example is a separate operation. |
| `PLAY0520` | Error | <a id="play0520"></a>An example's type or reference is unknown, ambiguous, or not an event, command, or read model. Qualify the declaration; example inheritance is not supported. |
| `PLAY0521` | Error | <a id="play0521"></a>An example name collides with a type name or repeats in the same scope. Choose a distinct example name. |
| `PLAY0522` | Error | <a id="play0522"></a>A step references an example of another kind. Use the corrected step spelling suggested by the diagnostic. |
| `PLAY0523` | Error | An example supplies an undeclared current-generation property, an invalid generated fixture, or `for` on a read model. Use only the current type's allowed fixture lines. |
| `PLAY0524` | Error | <a id="play0524"></a>Binding an exact-shape specification step found a missing required property after expansion. The diagnostic names the step, property, and example when used. Supply the property in the example or step; no defaults are assumed. |
| `PLAY0525` | Error | <a id="play0525"></a>Semantic admission found a stated example value incompatible with its type, or `for` without one unambiguous required scalar destination type. Fix the value or its destination contract, even if the example is unused or that value is overridden. Partial top-level examples remain allowed. Ordinary fixture diagnostics also apply to null, nonconcrete, structured and generated values. |
| `PLAY0526` | Error | <a id="play0526"></a>A command or read-model example states a route. Only event examples carry routes; a command's route comes from its declaration, and read models have none. Top-level `streamId = value` is payload, not route metadata. |

### Screens

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0102` | Error | <a id="play0102"></a>A `screen` line is not `screen <Name>`. |
| `PLAY0103` | Error | <a id="play0103"></a>A line in a screen body opens with a word a screen declares nothing by. Under a toolbar action item it also means a malformed or repeated `choose` line, or one on a toolbar item that is not an action. |
| `PLAY0104` | Error | A `data` line is not `data <ReadModel> via query <Query> [by <param>]`. |
| `PLAY0105` | Error | <a id="play0105"></a>An `action` line is not `action <Command>`. |
| `PLAY0106` | Error | <a id="play0106"></a>A line in an action body is neither `label` nor `navigate to`. |
| `PLAY0107` | Error | <a id="play0107"></a>A navigation is not `navigate to <Screen> [by <param>]`. |
| `PLAY0108` | Error | <a id="play0108"></a>A line under a screen layout does not name a slot. |
| `PLAY0109` | Error | <a id="play0109"></a>A `title` line is not `title "<text>"`. |
| `PLAY0110` | Error | <a id="play0110"></a>A line in a table body is neither `column` nor `on row-click navigate to`. |
| `PLAY0111` | Error | <a id="play0111"></a>A line in a summary body is not `field <property> label "<text>"`. |

### Policies and authorization

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0112` | Error | <a id="play0112"></a>A `policy` line is not `policy <Name>`. |
| `PLAY0113` | Error | <a id="play0113"></a>A line in a policy body is neither `require` nor an inline code block. |
| `PLAY0114` | Error | <a id="play0114"></a>A policy states nothing it requires of the caller. |
| `PLAY0115` | Error | <a id="play0115"></a>A policy condition holds a token the language has no reading for. |
| `PLAY0116` | Error | <a id="play0116"></a>A policy requirement states no condition. |
| `PLAY0117` | Error | <a id="play0117"></a>A group opened in a policy condition is never closed. |
| `PLAY0118` | Error | <a id="play0118"></a>A `role` requirement names no role. |
| `PLAY0119` | Error | <a id="play0119"></a>A `claim` requirement names no claim. |
| `PLAY0120` | Error | <a id="play0120"></a>A claim requirement does not say what the claim is matched against. |
| `PLAY0121` | Error | <a id="play0121"></a>A claim match states nothing to match the claim to. |
| `PLAY0122` | Error | <a id="play0122"></a>An `authorize` clause names no policy. |
| `PLAY0123` | Error | <a id="play0123"></a>A policy is referred to by something that is not a policy name. |
| `PLAY0440` | Error | <a id="play0440"></a>A policy combines `require` with an inline code block or a file implementation. Choose one form. |
| `PLAY0441` | Error | <a id="play0441"></a>A policy has more than one `require` line; combine the conditions with `and`/`or` in one `require`. |
| `PLAY0804` | Error | <a id="play0804"></a>A policy combines `anonymous` with another condition in its `require` line. `anonymous` admits every caller, so it must be the whole condition. |
| `PLAY0805` | Error | <a id="play0805"></a>A policy negates `anonymous`. Write `require authenticated` for a policy that refuses callers without an identity. |
| `PLAY0806` | Error | <a id="play0806"></a>An `authorize` line combines an anonymous policy with another policy. An anonymous policy is the whole authorization of what it gates. |
| `PLAY0807` | Error | <a id="play0807"></a>A command or query, including a graph query, is gated by an anonymous policy and by another `authorize` on its module, its feature or itself. The reference semantics combine gates with `and`, while a generated `[AllowAnonymous]` overrides `[Authorize]`; refusing the mix keeps them in agreement. Move the anonymous gate to the commands and queries that are public. |

### Authentication

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0124` | Error | <a id="play0124"></a>An `authentication` line carries anything beyond the keyword. |
| `PLAY0125` | Error | <a id="play0125"></a>A document declares more than one authentication block, and a document has at most one. |
| `PLAY0126` | Error | <a id="play0126"></a>A `provider` line is not `provider <Name>`. |
| `PLAY0127` | Retired | <a id="play0127"></a>No longer reported. An authentication provider with a configuration body is reported as `PLAY0183`. |

### Event seeding

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0128` | Error | <a id="play0128"></a>A `seed` line carries anything beyond the keyword. |
| `PLAY0129` | Error | <a id="play0129"></a>A seed group is not `for "<event source id>"`. |
| `PLAY0130` | Error | <a id="play0130"></a>A line in a seed group does not name an event type. |
| `PLAY0131` | Error | <a id="play0131"></a>A value a seeded event carries is not `<property> = <value>`. |

### Constraints

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0132` | Error | <a id="play0132"></a>A `constraint` line is not `constraint <Name>`. |
| `PLAY0133` | Error | <a id="play0133"></a>A constraint states nothing it holds the application to. |
| `PLAY0134` | Error | <a id="play0134"></a>A line in a constraint body is not one the language can read. |
| `PLAY0135` | Error | <a id="play0135"></a>A constraint mixes unique event and unique property rules, combines a file rule with another rule, repeats a singular option, or repeats a target, release, or property. An event cannot both claim and release the same constraint. Several distinct unique rules of the same kind are allowed. |

### Reactions

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0136` | Error | <a id="play0136"></a>A `reaction` line is not `reaction <Name>`. |
| `PLAY0137` | Error | <a id="play0137"></a>A line in a reaction body is not a trigger the language reads. |
| `PLAY0138` | Error | <a id="play0138"></a>A reaction states no trigger, so nothing ever sets it off. |
| `PLAY0139` | Retired | <a id="play0139"></a>No longer reported. This code was never emitted and remains reserved. |

### Validation rules

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0140` | Error | <a id="play0140"></a>A `validate` line is neither `validate` nor the deprecated `validate csharp` form. |
| `PLAY0141` | Error | A validation rule is not one the language can read. |
| `PLAY0142` | Error | <a id="play0142"></a>A validation rule names a rule the language does not have. |
| `PLAY0143` | Error | <a id="play0143"></a>A `rule` line does not name the rule with an identifier. |
| `PLAY0144` | Error | <a id="play0144"></a>A named rule names neither a `file` nor an inline code block. |

### Descriptions and tags

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0145` | Error | <a id="play0145"></a>A `description` line is not `description "<text>"`. |
| `PLAY0146` | Error | <a id="play0146"></a>A fenced description holds no text. |
| `PLAY0147` | Error | <a id="play0147"></a>Something is described more than once, and a description is given once. |
| `PLAY0148` | Error | <a id="play0148"></a>A `tag` line carries no value. |
| `PLAY0149` | Error | <a id="play0149"></a>A tag value is neither an identifier, a string literal nor a context expression. |

### Expressions

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0150` | Error | <a id="play0150"></a>A `literal` expression carries no value. |
| `PLAY0151` | Error | <a id="play0151"></a>A `$causedBy` expression names a property the cause does not carry. The short form admits what the [event context catalog](projections/event-context.md#available-properties) lists below `causedBy`: `subject`, `name`, `userName` and `onBehalfOf`, which is itself an identity with the same members. |
| `PLAY0152` | Error | <a id="play0152"></a>An expression is not one the language can read. |
| `PLAY0153` | Warning | <a id="play0153"></a>A $context path opens with a root the context does not have. |
| `PLAY0154` | Warning | <a id="play0154"></a>A $context.causedBy path names a property the cause does not carry. |
| `PLAY0155` | Warning | <a id="play0155"></a>A $identity or $context.identity path names a property the caller identity does not carry. |
| `PLAY0156` | Error | <a id="play0156"></a>A template expression is never closed. |
| `PLAY0157` | Error | <a id="play0157"></a>An interpolation inside a template expression is never closed. |

### Conditions

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0158` | Error | A condition holds a token the language has no reading for. |
| `PLAY0159` | Error | <a id="play0159"></a>A condition is expected and nothing is written. |
| `PLAY0160` | Error | <a id="play0160"></a>A group opened in a condition is never closed. |
| `PLAY0161` | Error | <a id="play0161"></a>Expected a comparison operator. In command requirements and production guards, only the left side may add or subtract numeric values. |
| `PLAY0162` | Error | <a id="play0162"></a>A comparison states nothing to compare against. |

### Inline code

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0163` | Error | <a id="play0163"></a>A construct opening an inline code block is followed by no fence. |
| `PLAY0164` | Error | <a id="play0164"></a>An inline code block is never closed. |

### Names the document does not resolve

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0165` | Warning | <a id="play0165"></a>A property names a type nothing in the document or its imports declares. |
| `PLAY0166` | Warning or error | <a id="play0166"></a>An event is referred to that nothing in the document or its imports declares, including projection `remove with`, `remove via join on`, and capture `append`. An unresolved qualified `from` input of a `source events` capture is an error; unknown bare inputs and other event usages remain warnings. |
| `PLAY0167` | Warning or error | <a id="play0167"></a>A policy is referred to that nothing in the document declares. A persona's unknown policy is an error during compilation, Safe authoring, and executable binding. Draft authoring retains it as a warning with explicit unresolved-reference debt; other unresolved policy references are warnings. |
| `PLAY0168` | Error | <a id="play0168"></a>A concept and a type, two of either, or two policies are declared under one name in a document; also reused when an inline event repeats a typed payload property name. |
| `PLAY0169` | Error | <a id="play0169"></a>An authentication block declares two providers under one name. |
| `PLAY0170` | Error | <a id="play0170"></a>A seed block seeds nothing. |
| `PLAY0171` | Error | <a id="play0171"></a>A concurrency block narrows nothing. |

### A folder compiled as one application

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0172` | Error | <a id="play0172"></a>Two files of a folder each declare something the application has at most one of. |
| `PLAY0173` | Error | <a id="play0173"></a>Two files of a folder declare the same name. |
| `PLAY0174` | Warning | <a id="play0174"></a>Two files of a folder describe the same thing differently, and the first description is kept. |

### What a command or reaction trigger reads to decide

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0175` | Error | <a id="play0175"></a>A `reads` line is not `reads <ReadModel> [as <alias>] [by <value>]` (or the header of a child `by` mapping block), or uses `as`, `by`, or `reads` as an alias. An alias starts with a lowercase letter: write `reads Account as other`, not `reads Account as Other`. Under a reaction trigger, a bare `reads` line suggests `@reads` for a value named `reads`. |
| `PLAY0177` | Warning | <a id="play0177"></a>A command or reaction trigger reads a read model no projection in the document produces. |
| `PLAY0178` | Warning | <a id="play0178"></a>The `by` of a command's `reads` declaration does not name a property of the command. |
| `PLAY0442` | Warning | <a id="play0442"></a>A reaction trigger reads by a value it does not take. |
| `PLAY0443` | Error | <a id="play0443"></a>A clock trigger reads by a value, but clock triggers take no values. |
| `PLAY0444` | Warning | <a id="play0444"></a>A reaction trigger reads a primitive type name as a view; use `@reads <PrimitiveType>` if `reads` is a trigger value. |
| `PLAY0451` | Error | <a id="play0451"></a>A `reads` line in a command or reaction trigger has children other than one `by` block, or combines that block with a single `by` value. Invalid children are skipped, not parsed as owner values or properties. |

### Protected command reads

`PLAY0781`–`PLAY0785` are binder refusals under `command reads protected`. `PLAY0786` is reported once per legacy model, at its first command read, only when every read is admissible. Protected reads bind and execute in the reference evaluator under ESM v25. Missing required state rejects with `Validation` before requirements/mappings. A commit-time settlement rejection with category `Constraint` takes precedence over a protected-read conflict; for every other settlement outcome, matching intervening facts yield `Conflict` / `DecisionStateChanged`. A refused decision keeps its captured refusal, and an invalid prefix-extension rejects with `Contract` before settlement. Target realization requires separate version admission.

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0780` | Error | <a id="play0780"></a>A `command reads` preamble is duplicate, conflicting or outside the application root; declare `command reads protected` once for the composed application. |
| `PLAY0781` | Error | <a id="play0781"></a>The binder refuses a decision read whose view shape or lookup key cannot be protected, naming the closed refusal reason. |
| `PLAY0782` | Error | <a id="play0782"></a>The binder finds a protected read with no `by` property and no declared command identifier to use as its key. |
| `PLAY0783` | Error | <a id="play0783"></a>The binder finds both `reads` and `concurrency` on a command, leaving its consistency boundary ambiguous. |
| `PLAY0784` | Error | <a id="play0784"></a>The binder finds a read path that names no declared read or alias. |
| `PLAY0785` | Error | <a id="play0785"></a>The binder finds a read path naming a view read more than once instead of a distinguishing alias. |
| `PLAY0786` | Information | <a id="play0786"></a>The binder identifies an eligible legacy model at its first command `reads`; the typed repair adds the preamble to the application root (domain document) or sole document after preview, revision checks and explicit acceptance. It requires individual review, not fix-all. |

The `PLAY0781` reasons are listed below. Both `every` and `all` map to `open-subscription`. There is no derivative construct or reserved derivative reason. `reads … via query` retains its parser refusal, `PLAY0175`; it has no binder refusal enum value.

The `PLAY0781` message names the reason keyword and quotes its meaning and fix from the table below. Hosts read the refusal from the `reason` argument instead of the message text. Its values are the lowercase, hyphenated keywords above, which are published and never change; they are not the names of the C# `SemanticDecisionReadRefusal` enum. A host must tolerate values it does not know. A refused read reports `PLAY0781` once; its `read.property` paths do not add `PLAY0784`, which stays for reads never declared. `PLAY0784` and `PLAY0785` always carry the `command` that declares the read path. The `read` argument is the alias when the command gives one, otherwise the read model name.

| Reason | Meaning | How to fix |
|---|---|---|
| `reducer` | A reducer-built view does not have exactly one builder. | Read a view built by one unfiltered reducer or by a protectable projection. |
| `join` | The projection joins, including a removal join. | A protected read is filled from the events of its own instance only. Remove `join` and `remove via join` from this read model, or read a separate read model without the join and keep the join in a list or view read model. |
| `children` | The projection has children or nested scopes. | Read a flat view; keep the nested shape in a separate read model. |
| `open-subscription` | The projection declares `every` or `all`. | Replace it with explicit `from <Event>` subscriptions. |
| `payload-key` | An instance is routed by event payload instead of event-source identity, so a competing change to it cannot be detected. | Append a fact to the event source the view is keyed by and build the view from that fact, or key the view by `$eventSourceId`. See [Limit a count across many event sources](commands.md#limit-a-count-across-many-event-sources). |
| `by-parts` | The lookup or projection uses composite key parts. | Use one single-part key. |
| `no-removal` | No removal event is declared for the view. | Add `remove with <Event>`. |
| `empty-handled-set` | The view handles no finite, nonempty set of events. | Declare at least one `from <Event>`. |
| `named-source-or-stream` | The projection or a handled event is routed through a named source, stream or sequence, or the reading command declares its own `stream` route. | Remove the routing, and the command's own `stream` route, so events reach the view by event-source identity. |
| `singleton` | The view has no event-source instance key. | Give the view a `key` property. |
| `key-type` | The lookup key is not text or a canonical UUID identity, does not match the command input, or the view's own key is optional or a collection. | Use a `String`, a String concept or a canonical `Uuid` key of a compatible type. |
| `generated-key` | The key is generated after reads must run. | Take the key as a caller-supplied input, not a `generated` one. |
| `optional-key` | The lookup key is optional. | Make the key required. |
| `collection-key` | The lookup key is a collection. | Use a scalar key. |
| `stream-scope-required` | A per-stream model requires a stream scope. | Give the read a `stream <Source>.<Stream>` route. |
| `all-streams` | A read cannot span all stream types of a source. | Select one stream type. |
| `stream-id-required` | A stream id mapping is missing. | Supply the declared scalar mapping or all its named parts. |
| `stream-scope-mismatch` | The read's source or stream kind differs from the model's declaration or a producer of a handled event. | Use one source and stream type throughout. |
| `reducer-dependencies` | A reducer has non-infrastructure dependencies. Published for parity but unreachable in Screenplay, which cannot declare those dependencies. | Use a dependency-free reducer. |
| `reducer-filters` | A reducer has a source filter. | Remove the `from` filter or read a different view. |
| `stream-reducer` | A reducer or a read of its view is stream-scoped. | Use an unfiltered reducer and a key-only read, or a stream-scoped projection read. |

### Rules about the whole artifact

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0179` | Error | <a id="play0179"></a>A `require` rule carries no condition. |
| `PLAY0180` | Error | <a id="play0180"></a>The body of a `require` rule holds something other than its `message`. |
| `PLAY0181` | Warning | <a id="play0181"></a>A `require` operand is qualified by something the command does not read. |
| `PLAY0182` | Warning | <a id="play0182"></a>A `require` operand names neither a property of the artifact nor state it reads. |

<a id="authentication-1"></a>

### Authentication provider configuration

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0183` | Error | <a id="play0183"></a>An authentication provider carries a configuration body, which belongs where the application runs. |

### Authorize

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0184` | Error | <a id="play0184"></a>Tokens are left over after the requirement of an `authorize`. |
| `PLAY0185` | Error | <a id="play0185"></a>A parenthesised group in an `authorize` is never closed. |

### Read models and reducers

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0186` | Error | <a id="play0186"></a>A `readmodel` line is not `readmodel <Name>`. |
| `PLAY0187` | Error | <a id="play0187"></a>A `reducer` line is not `reducer <Name> => <ReadModel>`. |
| `PLAY0188` | Error | <a id="play0188"></a>A line in a reducer body is not an `on <EventType>` rule. |
| `PLAY0189` | Error | <a id="play0189"></a>A reducer declares no rule, so nothing it observes is stated. |
| `PLAY0190` | Error | <a id="play0190"></a>The body of a reducer rule holds something other than a description, a file or inline code. |
| `PLAY0191` | Error | <a id="play0191"></a>More than one projection or reducer builds the same read model. |
| `PLAY0192` | Error | <a id="play0192"></a>A document declares the same read model more than once. |
| `PLAY0398` | Error | <a id="play0398"></a>A reducer has some `on` rules with transition bodies and others without them. Give every rule an inline or file body. |
| `PLAY0399` | Error | <a id="play0399"></a>A reducer observes the same resolved event in more than one `on` rule. |
| `PLAY1257` | Error | <a id="play1257"></a>A read-model property is named `_subject`, `__subject` or `__subjects`, which Chronicle reserves for compliance-subject tracking (CHR0035). Rename it; matching is exact and case-sensitive. |

### Where a produced event lands, and what a reaction sets off

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0193` | Error | <a id="play0193"></a>A `produces` declares more than one `for`, and an event is appended to one event source. |
| `PLAY0194` | Error | <a id="play0194"></a>An `invokes` line is not `invokes <Command>`. |
| `PLAY0195` | Warning | <a id="play0195"></a>A reactor invokes a command the document does not declare. |

### What a screen binds to

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0196` | Warning | <a id="play0196"></a>A screen binds data to a query nothing in scope declares. A form field or toolbar `choose from query` naming an undeclared query is an error. |
| `PLAY0197` | Warning | <a id="play0197"></a>A screen navigates to a screen nothing in scope declares. |
| `PLAY0198` | Warning | <a id="play0198"></a>A bare name matches more than one declaration at the same depth, or a qualified name matches more than one trailing container path, so which one it means is undecided. See [declared dependency targets](#declared-dependencies). |

### What a query's results are narrowed to

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0199` | Error | <a id="play0199"></a>A `scoped` line is not `scoped to <scope>`. |
| `PLAY0200` | Error | <a id="play0200"></a>A query declares more than one scope, and results are narrowed one way. |

### UI profiles

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0201` | Error | <a id="play0201"></a>A `ui profile` line is not `ui profile <Name>`. |
| `PLAY0202` | Error | <a id="play0202"></a>Two `ui profile` blocks in the same document declare the same name. |
| `PLAY0203` | Error | <a id="play0203"></a>A `target` line under a `ui profile` is neither `target platform ...` nor `target size ...`. |
| `PLAY0204` | Error | <a id="play0204"></a>A `ui profile` declares `target platform` or `target size` more than once. |
| `PLAY0205` | Error | <a id="play0205"></a>A line under a `packages` block is not a valid package name. |
| `PLAY0206` | Error | <a id="play0206"></a>A `ui profile`'s `packages` block lists the same package more than once. |
| `PLAY0207` | Error | <a id="play0207"></a>A line in a `ui profile` body is not `target` or `packages`, or `packages` is declared more than once. |

### Forms

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0208` | Error | <a id="play0208"></a>A `form` line is not `form <Name> for <Command>`. |
| `PLAY0209` | Error | <a id="play0209"></a>Two `form` blocks in the same document declare the same name. |
| `PLAY0210` | Error | <a id="play0210"></a>A line in a `form` body is not `populate`, `field` or `on submit`. |
| `PLAY0211` | Error | <a id="play0211"></a>A `populate` line is neither `populate via query ...` nor `populate from item`. |
| `PLAY0212` | Error | <a id="play0212"></a>A `form` declares `populate` more than once. |
| `PLAY0213` | Error | <a id="play0213"></a>A `field` line is not `field <property> [from <source>\|compose using <Callback>] [label "..."]`. |
| `PLAY0214` | Error | <a id="play0214"></a>An `on submit` line is not `on submit navigate to <Screen> [by <param>]`. |
| `PLAY0215` | Error | <a id="play0215"></a>A `form` declares `on submit` more than once. |
| `PLAY0216` | Warning | <a id="play0216"></a>A `field` binds to a property its form's command does not declare. |

### Contributions

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0217` | Error | <a id="play0217"></a>A `contribute` line is not `contribute to <ContributionPoint>`. |
| `PLAY0218` | Error | <a id="play0218"></a>A line in a `contribute to` body is not `navigate`, `label` or `order`. |
| `PLAY0219` | Error | <a id="play0219"></a>A contribution declares `navigate to` more than once. |
| `PLAY0220` | Error | <a id="play0220"></a>A contribution declares `label` more than once. |
| `PLAY0221` | Error | <a id="play0221"></a>A contribution declares `order` more than once. |
| `PLAY0222` | Error | <a id="play0222"></a>A contribution's `label` line is not `label "..."` or `label $strings....`. |
| `PLAY0223` | Error | <a id="play0223"></a>A contribution's `order` line is not `order <number>`. |

### Themes

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0225` | Error | <a id="play0225"></a>A `theme` line is not `theme <Name>`. |
| `PLAY0226` | Error | <a id="play0226"></a>Two `theme` blocks in the same document declare the same name. |
| `PLAY0227` | Error | <a id="play0227"></a>A line in a `theme` body is not `compatible with <Package>`. |
| `PLAY0228` | Error | <a id="play0228"></a>A `theme` declares compatibility with the same package more than once. |
| `PLAY0229` | Error | <a id="play0229"></a>A `ui profile`'s `theme` line is not `theme <Name>`. |
| `PLAY0230` | Error | <a id="play0230"></a>A `ui profile` declares `theme` more than once. |
| `PLAY0231` | Warning | <a id="play0231"></a>A `ui profile` selects a theme nothing in the document declares. A quoted name that is not an identifier refers to a package-provided theme and is never reported. |
| `PLAY0232` | Warning | <a id="play0232"></a>A `ui profile` selects a theme not declared compatible with one of the profile's own packages. |

### Sample data

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0702` | Error | <a id="play0702"></a>A `sample data` line is not `sample data <Name>`. |
| `PLAY0703` | Error | <a id="play0703"></a>Two `sample data` blocks in the same document declare the same pack name. |
| `PLAY0704` | Error | <a id="play0704"></a>A line in a `sample data` block is not `title`, `locale` or `shape`, a line in a `shape` block is not `row`, or `title` or `locale` is repeated. |
| `PLAY0705` | Error | <a id="play0705"></a>A `locale` line in a `sample data` block is not `locale <BCP 47 tag>` such as `nb-NO`. |
| `PLAY0706` | Error | <a id="play0706"></a>A line in a `row` is not `<field> = <literal>`, or the value is not a string, number, `true`, `false` or `null` literal. |
| `PLAY0707` | Error | <a id="play0707"></a>A `sample data` pack declares the same `shape` more than once. |
| `PLAY0708` | Error | <a id="play0708"></a>A `row` sets the same field more than once. |
| `PLAY0709` | Warning | <a id="play0709"></a>A pack `shape` names no read model, neither by name nor through a `shape ... maps to ...` line of a `ui profile`. A warning, because a blueprint may supply the read model. |
| `PLAY0710` | Error | <a id="play0710"></a>A `row` field is not a property of the read model its shape supplies rows for. |
| `PLAY0711` | Error | <a id="play0711"></a>A `row` literal does not fit the type of the read model property: a string for a number, a number for text, `null` for a property that is not optional. |
| `PLAY0712` | Error | <a id="play0712"></a>A line in a `ui profile` `sample data` block is not `active <pack>`, `active blueprint <id>`, `shape <Shape> maps to <ReadModel>` or `bind <ReadModel> to <pack>`. |
| `PLAY0713` | Error | <a id="play0713"></a>A `ui profile` declares more than one `sample data` block or more than one `active` line, or repeats a `shape ... maps to ...` or `bind ... to ...` line. |
| `PLAY0714` | Error | <a id="play0714"></a>A `ui profile` `sample data` block names a pack the document does not declare. A `blueprint <id>` pack is resolved by the build against its packages and is not checked here. |
| `PLAY0715` | Error | <a id="play0715"></a>A `shape ... maps to ...` or `bind ... to ...` line names a read model the document does not declare. |

Sample data is design and preview time only: it has no repair, and binding reports it as deferred (`PLAY0269`) rather than executable. See [Sample data](sample-data.md).

### Application shell

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0788` | Error | <a id="play0788"></a>A `root template` or `new screens use template` line is not `[blueprint <Blueprint>] <Name> [version "<range>"]` (a version range on an own template is reported here), has a block under a `new screens use template`, a line under `root template` is not `option <name> <value>`, an option is set twice, or a profile declares `new screens use template` more than once. |
| `PLAY0789` | Error | <a id="play0789"></a>A line in a `ui profile` `identity` or `appearance` block is not one the block accepts (`color scheme <word>`, `accent "<colour>"`, `corners <word>`, `font <id>`, `name "<text>"`, `logo initials|icon|image <value>`, `show name <true|false>`), a line is repeated, or a profile declares more than one `identity` or `appearance` block. |
| `PLAY0798` | Error | <a id="play0798"></a>A `ui profile` declares more than one `root template`. |
| `PLAY0790` | Error | <a id="play0790"></a>A `ui profile`'s `root template` or `new screens use template` names an own template the document does not declare - or, checked against the installed catalog, a template its blueprint does not ship. |
| `PLAY0791` | Warning | <a id="play0791"></a>A `ui profile` selects its shell with the legacy `layout <Name>` line. Write `root template <Name>`; the quick fix rewrites it. When a `root template` is also present the `layout` line is ignored. |
| `PLAY0792` | Error | <a id="play0792"></a>The root template (or the new screens default) comes from a blueprint the profile does not list in `packages` - or, checked against the installed catalog, one that is not installed. |
| `PLAY0793` | Warning | <a id="play0793"></a>The `version` range the root template pins is not satisfied by the installed blueprint. Reported only against the installed catalog. |
| `PLAY0794` | Error | <a id="play0794"></a>The root template cannot be the application's shell: it is a dialog template, a screen template that does not declare `scopes application`, a screen template that fits a slot, a layout whose `scopes` leave out `application`, or a layout of a content `type`. |
| `PLAY0795` | Error | <a id="play0795"></a>The root template declares no `content` slot, so no screen can be placed in it. |
| `PLAY0796` | Warning | <a id="play0796"></a>A `root template` sets an `option` the shell does not expose. An own shell exposes the properties of its `exposure for <Shell>`; a shell that exposes nothing has no options. A blueprint's options are checked against the installed catalog. |
| `PLAY0797` | Error | <a id="play0797"></a>The `appearance` `color scheme` is not `light`, `dark` or `system`, the `accent` is not a `#RGB`, `#RRGGBB` or `#RRGGBBAA` colour, the `corners` are not `sharp`, `default` or `round`, or an `identity` value is outside Scene's rules (a blank name, a logo of initials longer than two characters, an unknown logo icon, or an image that is not a PNG, JPG, SVG or WebP data URI of at most 400 KB). |
| `PLAY0799` | Error | <a id="play0799"></a>The `new screens use template` default cannot start a screen in a feature: it is a layout, an application-scope root template, or a template (a dialog template included) whose `scopes` leave out `feature`. |

A `version` range that is not one Scene understands is `PLAY0721`, as for any template reference. Whether the root template exists, can be the shell and exposes its options is checked by the validator (`PLAY0790` to `PLAY0799`); what a blueprint ships is checked by `UiProfileShellBinder.Bind` against the host's installed catalog.

### Arrangement

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0233` | Error | <a id="play0233"></a>An `arrangement` line is not `arrangement flow` or `arrangement freeform`. |
| `PLAY0234` | Error | <a id="play0234"></a>A layout, screen template or dialog template declares `arrangement` more than once. |
| `PLAY0235` | Error | <a id="play0235"></a>A `row`, `column` or `grid` line in an arrangement is malformed. |
| `PLAY0236` | Error | <a id="play0236"></a>A slot leaf within an arrangement tree has malformed sizing attributes. |
| `PLAY0237` | Error | <a id="play0237"></a>A `when` override line in an arrangement is not a valid width/height size-class condition. |
| `PLAY0238` | Error | <a id="play0238"></a>An arrangement declares more than one `when` override for the same width/height size-class combination. |
| `PLAY0239` | Error | <a id="play0239"></a>An `arrangement` block's body does not match its mode - a `flow` arrangement declares a `variant`, or a `freeform` arrangement declares anything other than one. |
| `PLAY0240` | Error | <a id="play0240"></a>A `variant` line is not `variant width <compact\|regular>, height <compact\|regular>`. |
| `PLAY0241` | Error | <a id="play0241"></a>An arrangement declares more than one `variant` for the same width/height size-class combination. |
| `PLAY0242` | Error | <a id="play0242"></a>A `place` line is not `place <Slot> hidden` or `place <Slot> at x,y size w,h`. |
| `PLAY0243` | Error | <a id="play0243"></a>A `variant` places (or hides) the same slot more than once. |
| `PLAY0244` | Warning | <a id="play0244"></a>A `freeform` arrangement's `variant` does not mention (place or hide) a slot another variant of the same arrangement places. |
| `PLAY1274` | Warning | <a id="play1274"></a>A screen template fits, or a screen fills, a slot that the arrangement of its layout or template never places, so the content is not shown. Place the slot in the arrangement or use a slot it places. A slot that a variant hides is not reported. |

### Public event boundaries

These whole-model C# checks run after file assembly and also on programmatic syntax passed to the semantic binder.
Public metadata and explicit direction select ESM v9 once these checks pass; a model that fails them never binds.
Unknown and ambiguous references retain `PLAY0166` and `PLAY0198`, rather than being guessed private/local.
Private origins continue to use the existing invalid event/import declaration diagnostics.

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0607` | Error | <a id="play0607"></a>A command produces a public event. Move publication to an outbound Translate slice. |
| `PLAY0608` | Error | <a id="play0608"></a>A local public event is produced outside an explicitly outbound Translate slice. |
| `PLAY0609` | Error | <a id="play0609"></a>An outbound Translate slice produces zero or multiple distinct local public event types. Repeated productions of the same type count once. |
| `PLAY0610` | Error | <a id="play0610"></a>A foreign public event is consumed outside an explicitly inbound Translate slice. |
| `PLAY0611` | Error | <a id="play0611"></a>An outbound translation consumes a public or foreign event rather than a private local event. |
| `PLAY0612` | Error | <a id="play0612"></a>An inbound translation produces a public or foreign event rather than a private local event. |
| `PLAY0613` | Error | <a id="play0613"></a>A foreign public event is produced locally. Translate it to a private event instead. |
| `PLAY0614` | Error | <a id="play0614"></a>A Translate slice declares or uses public event metadata without explicit direction. Legacy translations without public metadata remain historically inbound. C# and the editors repair it when exactly one direction fits. |
| `PLAY0615` | Error | <a id="play0615"></a>An outbound translation contains an external-data capture instead of consuming private local events. |
| `PLAY0616` | Error | <a id="play0616"></a>An explicitly inbound translation consumes a private or local event instead of a foreign public event. |
| `PLAY0617` | Error | <a id="play0617"></a>An outbound translation produces a private event instead of its one local public event. |
| `PLAY0618` | Error | <a id="play0618"></a>A projection or reducer targets an event (`projection X => SomeEvent`) outside an explicitly outbound Translate slice. |
| `PLAY0619` | Error | <a id="play0619"></a>A capture reads `source events` outside an explicitly inbound Translate slice. |
| `PLAY0620` | Error | <a id="play0620"></a>A `source events` block has no `from <Event>` line, a line that is not `from <Event>`, an invalid event name or a repeated event. |
| `PLAY0687` | Error | <a id="play0687"></a>A capture's `source events` originate from several event stores; split it into one capture per origin. |
| `PLAY0694` | Warning | <a id="play0694"></a>An unrouted reaction in a directionless Translate slice consumes an event a capture in that same slice appends. Keep the capture here and move the reaction to an Automation slice. |
| `PLAY0700` | Error | <a id="play0700"></a>A capture over events names a key that is not a required property of every declared `from` event, including a `$`-context key. |
| `PLAY0701` | Error | <a id="play0701"></a>`given capture` or `when capture` names a capture over events; present the typed source event with `given <Event>` or `when append <Event>`. |

The operational edges checked are seed appends, command and reaction productions (including refusal branches), capture appends,
projection event sources and joins/removals, reducers and constraints. Projection `all` includes every declared
contract; `every` only maps the projection's existing inputs. Specification fixtures are not operational edges.
A projection or reducer whose `=>` target resolves to an event (and not to a declared read model) is an event-target
projection: its target counts as an output of the slice and its `from`/`on` events as inputs, so `PLAY0609`, `PLAY0611`,
`PLAY0613` and `PLAY0617` apply to it, and `PLAY0618` reports one outside an explicit outbound translation. Each
`from <Event>` under `source events` counts as an input of the capture, so `PLAY0610`, `PLAY0614` and `PLAY0616` apply,
and `PLAY0619` reports `source events` outside an explicit inbound translation. Both forms bind and select ESM v9.
Existing syntax restrictions remain: qualified reaction triggers do not parse, and qualified event productions
still report `PLAY0497`. Programmatic qualified references are resolved and checked, not treated as private.
The TypeScript compiler and both editors report the same codes (see [editor diagnostics](editor-diagnostics.md)).

Repairs: `PLAY0701` has a compiler-authored MCP repair when the capture has exactly one `from` event. It rewrites the record step to `given <Event>` or `when append <Event>` with the same fields; multiple source events are ambiguous and have no repair. The subject is the specification, canonical formatting and individual review are required, and pinned evidence and fix-all are not supported. `PLAY0700` has no automatic repair: choose a required key carried by every source event or change those contracts deliberately.

`PLAY0614` also has a repair. It declares `direction inbound` or `direction outbound` on the slice, and is offered
only when exactly one direction is consistent with the slice's events and constructs (C# `propose-repair` and
`read-workspace` view `repairs` over MCP; the TypeScript quick fix in Monaco and VS Code). The remaining codes in this
section have no automatic repair because each one is a contract decision for the author, not a spelling:
`PLAY0607`, `PLAY0608`, `PLAY0613` and `PLAY0617` would change which events a slice publishes or produces;
`PLAY0609`, `PLAY0611`, `PLAY0612` and `PLAY0616` would change which events a translation consumes or produces, or its
direction; `PLAY0610`, `PLAY0615`, `PLAY0618` and `PLAY0619` would move a construct between slices or change its direction;
`PLAY0620` is malformed `source events` input with no single intended correction. `PLAY0687` requires splitting a capture by origin, with no single intended correction.

### Directionless translation doing two jobs

`PLAY0694` reports one warning at each reaction, listing the distinct matching events, even in a purely private
model. For example, `FollowUp` below reacts to the fact that `Feed` just captured:

```screenplay
module Orders
  feature Importing
    slice Translate ReceiveOrder
      event OrderReceived
      capture Feed
        append OrderReceived
      reaction FollowUp
        when OrderReceived
```

The check compares resolved event declarations across the assembled model, including imports and generations, not
name strings. Child and nested capture appends count; specification fixtures and captures in other slices do not.
Other producers elsewhere do not suppress the warning. Reactions with a `from` filter, reactions to other events,
Automation slices and slices with an explicit `direction` are unchanged (`PLAY0616` still checks explicit inbound).
Unresolved or ambiguous references never establish a match.

Ordinary compilation still succeeds; `--warnaserror` fails until the slice is split. Use the
[manual Translate/Automation split](slices.md#one-slice-one-job). There is no automatic repair: creating the new slice
requires an author to choose its name, placement and specifications. No executable-model or binding behavior changes.

### Production routes and observer filters

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0663` | Error | <a id="play0663"></a>A reaction or refusal-branch production declares a `stream` route. Only command event productions can override a route. |
| `PLAY0664` | Warning | <a id="play0664"></a>A production repeats its command's source, stream and stream-id mappings. The typed workspace repair removes the override. |
| `PLAY0665` | Error | <a id="play0665"></a>An observer filter is malformed, duplicated, has children, names an unresolved or ambiguous source/stream, or a filtered reaction has a non-event trigger. |
| `PLAY0666` | Warning | <a id="play0666"></a>A reaction or reducer filter excludes every statically known producer's effective route. Handlers and foreign origins are unknown and suppress this C#-only warning. |
| `PLAY0667` | Error | <a id="play0667"></a>Enum members mix explicit numbers with unnumbered members. Number all members or none. |
| `PLAY0668` | Error | <a id="play0668"></a>An enum declares the same number more than once; aliases are not supported. |
| `PLAY0669` | Error | <a id="play0669"></a>An enum member number is outside the int32 range. |
| `PLAY0670` | Error | <a id="play0670"></a>An enum member number is malformed: use decimal digits with an optional minus, no leading zero, fraction, exponent or plus. |
| `PLAY0671` | Information | <a id="play0671"></a>Opt-in completeness hint (`enum-pinning` or `PLAY0671`; also included in `all`) for an unnumbered enum used by an event property. Ordinary compilation does not report it. The numbering refactoring pins each member's current position; this is not a correctness repair. |
| `PLAY0672` | Error | <a id="play0672"></a>Unknown generation strategy; use the closed strategy set. |
| `PLAY0673` | Error | <a id="play0673"></a>Missing or malformed generation argument or modifier value. |
| `PLAY0674` | Error | <a id="play0674"></a>Generation modifier not allowed for this strategy or primitive. |
| `PLAY0675` | Error | <a id="play0675"></a>Generation modifier repeated; write each at most once. |
| `PLAY0676` | Error | <a id="play0676"></a>Concept declares generation more than once. |
| `PLAY0677` | Error | <a id="play0677"></a>Generation strategy incompatible with the concept primitive. |
| `PLAY0678` | Error | <a id="play0678"></a>Prefix modifier is not printable ASCII or exceeds 32 characters. |
| `PLAY0679` | Error | <a id="play0679"></a>NanoID alphabet must be distinct printable ASCII of size 2..256. |
| `PLAY0680` | Error | <a id="play0680"></a>TypeID prefix is not empty or 1..63 lowercase letters/underscores starting and ending with a letter. |
| `PLAY0681` | Error | <a id="play0681"></a>NanoID size outside 1..256 or bytes count outside 1..512. |
| `PLAY0682` | Error | <a id="play0682"></a>Binding refuses reserved sequence generation until #619. |
| `PLAY0683` | Warning | <a id="play0683"></a>Generated property has fewer than 64 random bits; names the approximate 1% collision draw count. Suppressed when a unique constraint covers its mapped event property. |
| `PLAY0684` | Error | <a id="play0684"></a>Generated identifier has fewer than 64 random bits. |
| `PLAY0685` | Error | <a id="play0685"></a>A returned name is used under the returning command's `on failure`. Use it in `on success` instead; form fields and behavior parameters keep their existing meaning, and an outer successful response remains available. |
| `PLAY0688` | Error | <a id="play0688"></a>A generated concept's strategy can violate a rule. The diagnostic is on the rule and names the strategy and a quoted witness, regardless of the rule's severity. Review the strategy-derived `matches` replacement repair; it also changes validation of input and stored values. |
| `PLAY0689` | Warning | <a id="play0689"></a>Consistency is Unproven for a generated concept rule; names the opaque/outside-fragment/budget/timeout reason. Passing samples are not proof. |
| `PLAY0691` | Error | <a id="play0691"></a>Generation support exceeds 2,048 automaton positions, 10,000 distinct states, or 100,000,000 inspected edges/counting transitions/assessed UTC dates. Reduce the pattern or conditioned support complexity; exhaustion never admits an unknown generator. |
| `PLAY0692` | Error | <a id="play0692"></a>A pattern has no admissible support after checksum conditioning, including on an assessed UTC date in the complete 101-year horizon. Change the digit payload or pattern; the diagnostic identifies the offending date when applicable. |
| `PLAY0693` | Error | <a id="play0693"></a>A `reaction batches` declaration is duplicate, conflicting or invalid for the application root. Declare `reaction batches atomic` once for the composed application; imported reactions inherit it. There is no automatic repair because removing the declaration changes production semantics. |

Overrides reuse `PLAY0504` for route shape, mapping, destination type and duplicate-route errors. Protected sources reuse `PLAY0515`. Property paths remain refused at binding with `PLAY0268` (#574), and generated route inputs with `PLAY0273`.

### Screen composition

These checks run on the assembled model. The source stays in the syntax tree, so an authoring tool can still show and repair it.

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0621` | Error | <a id="play0621"></a>An `exposure for <Owner>` header or one of its `property` lines is malformed, or names an unknown collection operation. |
| `PLAY0622` | Error | <a id="play0622"></a>An exposure's owner is not a layout, screen template or dialog template. |
| `PLAY0623` | Error | <a id="play0623"></a>Re-exposures of one component property form a cycle. |
| `PLAY0624` | Error | <a id="play0624"></a>A `reexposes <Owner>` names an owner that does not expose the same component property. |
| `PLAY0625` | Error | <a id="play0625"></a>An `instance` header or one of its `set`, `items`, `item` or item value lines is malformed. |
| `PLAY0626` | Error | <a id="play0626"></a>An instance is not a screen, screen template or dialog template. |
| `PLAY0627` | Error | <a id="play0627"></a>An instance stores a value for a component property no exposure exposes. |
| `PLAY0628` | Error | <a id="play0628"></a>An instance uses `set` on a collection exposure, or `items` on a single-value exposure. |
| `PLAY0629` | Error | <a id="play0629"></a>A template's `content <slot>` names a slot the template does not declare. |
| `PLAY0630` | Error | <a id="play0630"></a>A navigation's `slot <name>` names a slot no layout, template or component declares. |
| `PLAY0631` | Error | <a id="play0631"></a>A screen or scoped `template` assignment uses a template whose `scopes` exclude that scope, or - at `slice` scope - whose slice kinds (`scopes slice statechange`) exclude the slice's kind. |
| `PLAY0632` | Error | <a id="play0632"></a>A component comes from a package no `ui profile` declares. Only checked when at least one profile declares packages. |
| `PLAY0654` | Error | <a id="play0654"></a>A navigation contribution's `destination slot` or `destination dialog` names a slot or dialog template nothing declares. |
| `PLAY0655` | Error | <a id="play0655"></a>A screen's `contribute to <Point>` names an outlet no layout or template declares. A module or feature `contribute to` reports `PLAY0903` instead; screen contributions belong to the screen-composition checks. |
| `PLAY0656` | Error | <a id="play0656"></a>Template content nests templates in a cycle: a template's `content` uses itself, directly or through other templates. |
| `PLAY0720` | Warning | <a id="play0720"></a>A `layout`, `screen template` or `dialog template` declares no `category`. A template picker groups by category, so every template needs one. A blueprint package build runs with warnings as errors, so there a missing category fails the build; an own template only warns. See [Layouts and templates](templates.md#category-and-picker-metadata). |
| `PLAY0721` | Error | <a id="play0721"></a>A template reference's `version` is not a range Scene understands: `*`, an exact version, or a `^`, `~`, `>=`, `>`, `<=` or `<` range over `major[.minor[.patch]]`. |
| `PLAY0722` | Error | <a id="play0722"></a>A `template blueprint <Blueprint> <Name>` reference names a blueprint no `ui profile` lists under `packages`. Only checked when at least one profile declares packages. |

## Identity details

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0633` | Error | <a id="play0633"></a>Invalid identity header; write the bare `identity` keyword. |
| `PLAY0634` | Error | <a id="play0634"></a>More than one identity block in a document. A second file's block uses the existing folder singular-declaration diagnostic. |
| `PLAY0635` | Error | <a id="play0635"></a>Invalid typed detail line or escape source; each detail has exactly one source. |
| `PLAY0636` | Error | <a id="play0636"></a>Unknown identity source kind; use `from claim`, `from query`, inline code or a file. |
| `PLAY0637` | Error | <a id="play0637"></a>Identity detail has neither a declarative source nor an implementation. |
| `PLAY0638` | Error | <a id="play0638"></a>A claim/query detail has a body; refresh and caching belong to the runtime. |
| `PLAY0639` | Error | <a id="play0639"></a>Duplicate identity detail name. |
| `PLAY0640` | Error | <a id="play0640"></a>Detail redeclares `id`, `name`, `userName`, `isAuthenticated`, `roles` or `claims`. |
| `PLAY0641` | Error | <a id="play0641"></a>Identity query source names an unknown or ambiguous query. |
| `PLAY0642` | Error | <a id="play0642"></a>Identity source query is unkeyed or returns a list rather than one result. |
| `PLAY0643` | Error | <a id="play0643"></a>Identity query source omits `by <expression>`. |
| `PLAY0644` | Error | <a id="play0644"></a>Identity query key is not a scalar token built-in, named claim or literal compatible with the query argument. |
| `PLAY0645` | Error | <a id="play0645"></a>Source query's authorization depends on additional identity details. |
| `PLAY0646` | Error | <a id="play0646"></a>Query result type or optionality does not match the declared detail type. |

Unknown detail types reuse `PLAY0165`; unknown caller properties reuse `PLAY0155`. ESM v81 admits
scalar detail reads in command event mappings. Binding reports `PLAY0268` for other executable detail
reads or a performer-backed detail source, and `PLAY0273` for incompatible mapping types.
See [identity details](identity.md).

None of these has an automatic repair: each is a composition decision for the author.

### Read-model keys

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0660` | Error | <a id="play0660"></a>`key` is marked outside a top-level read-model property, combined with another modifier, or has an optional or collection type. A part of a multipart key cannot have a composite type. |
| `PLAY0661` | Error | <a id="play0661"></a>A single-instance lookup omits key parts. The message names the missing parts. Command reads have a typed repair when every missing part has one same-named compatible source. Queries and trigger reads are not repaired. Scalar screen, form and navigation lookups cannot supply composite keys. A screen-dialog opener also reports this code if a target adoption provision names a composite query key part; the existing adoption alone is unchanged. On a composite-key read model, a `from` or `remove with` without a complete untyped key block also reports this code; scalar keys and parent keys cannot supply its parts. |
| `PLAY0662` | Error | <a id="play0662"></a>A `by` block has fewer than two distinct parts, names an unknown part, uses the wrong key shape or supplies an incompatible, optional, collection or literal source. A single-instance query must agree with the declared key. A composite projection key block also reports this code for unknown, repeated or ill-typed parts, a typed key block, or a non-simple part expression. Projection-key checks run in C# only. No automatic repair is offered. |
| `PLAY1289` | Warning | <a id="play1289"></a>A read model without a `key` is identified by a `*Id` property only because its lists are looked up by its other `*Id` properties, and the read model's name does not settle the choice. Mark the identifying property with `key`. See [Keys](readmodels.md#keys). |

An explicit single `key` binds byte-identically to an inferred identifier. Flat composite keys, complete caller-supplied `by` blocks on optional single-instance queries, and root projection/removal parts keys are admitted from ESM v27. Collection `by` blocks, non-optional single-instance returns and context-sourced parts remain `PLAY0268`. Protected command reads by parts remain `PLAY0781` / `by-parts`.

### Triggers

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0245` | Error | <a id="play0245"></a>A `trigger` line is not `trigger <Name>`. |
| `PLAY0246` | Error | <a id="play0246"></a>A line in a trigger body is neither a description nor a value the trigger provides. |
| `PLAY0247` | Error | <a id="play0247"></a>The document declares two triggers by the same name, leaving no answer to which one a reaction means. |
| `PLAY0248` | Warning | <a id="play0248"></a>A `when` line names neither an event nor a trigger the document or the compiler knows. |
| `PLAY0249` | Error | <a id="play0249"></a>An `every` line is not `every <n> <seconds\|minutes\|hours\|days>`. |
| `PLAY0250` | Error | <a id="play0250"></a>An `at` line is not `at <HH:mm>`, optionally followed by `on <Weekday>` or `on day <n>`. |
| `PLAY0251` | Warning | <a id="play0251"></a>A reaction takes a value from an occurrence that the trigger does not provide. |
| `PLAY0252` | Error | <a id="play0252"></a>A reaction states more than one `where`, and a reaction is narrowed by one condition. |
| `PLAY0253` | Error | <a id="play0253"></a>A reaction declares the same trigger more than once, so the second says nothing the first did not. |
| `PLAY0450` | Error | <a id="play0450"></a>A value line appears under an `every` or `at` reaction trigger; clock triggers take no values. |

### Layouts, screen templates and dialog templates

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0254` | Error | <a id="play0254"></a>A `screen template` line is not `screen template <Name>`. |
| `PLAY0255` | Error | <a id="play0255"></a>A `dialog template` line is not `dialog template <Name>`. |
| `PLAY0256` | Error | <a id="play0256"></a>A `fits slot` line is not `fits slot <name>`. |
| `PLAY0257` | Error | <a id="play0257"></a>A screen template declares `fits slot` more than once. |
| `PLAY0258` | Error | <a id="play0258"></a>A layout or a dialog template declares `fits slot` - neither fills a slot of a parent structure. |
| `PLAY0259` | Error | <a id="play0259"></a>A top level `layout` line is not `layout <Name>`. |
| `PLAY0260` | Error | <a id="play0260"></a>A document declares more than one layout by the same name. |
| `PLAY0261` | Error | <a id="play0261"></a>A `ui profile`'s `layout` line is not `layout <Name>`. |
| `PLAY0262` | Error | <a id="play0262"></a>A `ui profile` declares `layout` more than once. |
| `PLAY0263` | Warning | <a id="play0263"></a>A `ui profile` selects a layout nothing in the document declares. |

### File references

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0264` | Warning | <a id="play0264"></a>A `file` directive names an absolute path, and a file reference is relative to the repository root. |

A path that does not resolve is **not** a diagnostic, at any severity. A document is read in a designer, in a
build and on a machine where the tree is not present, so the compiler never holds a path against a file system -
a stale path must not be what makes a valid document invalid. A consumer that *can* resolve paths decides for
itself what an unresolvable one means.

### Specification query results

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0265` | Error | <a id="play0265"></a>A `then query` line does not name a query. |
| `PLAY0266` | Error | <a id="play0266"></a>A line in a `then query` body is neither `arguments` nor `result`. |
| `PLAY0267` | Error | <a id="play0267"></a>A `then query` assertion declares `arguments` more than once. |

### Semantic binding

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0268` | Error | Source syntax carries behavior the supported ESM profile cannot represent, including query filters with `from`, single-result filters, invalid same-name/scalar/type filter shapes, explicit query scopes, compliance on identity or enum concepts, events combining personal or explicitly subject-scoped secret values with an explicit `subject` mark, generated-concept rules outside the supported rule forms (supported rules are checked for consistency instead: refuted rules report `PLAY0688` errors and unproven rules `PLAY0689` warnings), and unsupported scalar `$context` produces paths (tenant is not event namespace; claims and roles are not portable scalar values), an unsupported validation rule, concept `require`, command `require` and read-path mappings without `command reads protected`, read paths in production conditions or other unadmitted positions, clock operands (`today`, `now`, `date of`) outside command conditions and `validate` comparison rules, and date comparisons outside the supported shapes (`==`, `!=`, `>`, `>=`, `<`, `<=` over required scalar command properties of the same primitive, or matching literals, in `require` and `produces when`), non-deterministic `$env` conditions, `$context` tag values, and a bare named rule with no implementation body, and a numeric literal whose default (Double) reading lies outside the Decimal range, for example one within rounding distance of 79228162514264337593543950335 (see [Commands](commands.md#what-the-executable-model-admits)). Bodied named rules, command/concept code validation, and inline/file policy predicates bind as opaque ESM v3 attachments rather than reporting this diagnostic. |
| `PLAY0269` | Information | <a id="play0269"></a>Source syntax is explicitly deferred from the current backend semantic profile. Screens are deferred by default and can be admitted on request as ESM v42; see [UI contract](ui-contract.md#screens-in-the-executable-model). |
| `PLAY0270` | Information | <a id="play0270"></a>Source syntax, including a valid persona, a query a performer answers (an opaque read, left out of the executable model), compliance reasons and event subject marks, is realization or authoring/operational metadata rather than portable behavior. Event `id` pins are executable stored names from ESM v16. |
| `PLAY0271` | Information or error | <a id="play0271"></a>The command uses syntax that cannot be part of an executable model. For command `reads`, declare `command reads protected`; opted-in reads instead undergo `PLAY0781`–`PLAY0785` admission. No executable model version includes a `concurrency` block. Remove it to use Chronicle's default concurrency check on append, and protect a decision with [protected command reads](commands.md) or a [constraint](constraints.md). |
| `PLAY0272` | Retired | <a id="play0272"></a>No longer reported. This code was never emitted and remains reserved. |
| `PLAY0273` | Error | A read-model member references a known read-model shape outside the value-type namespace, reported at compile time and binding at the member's type reference with its original file/line/column and guidance to use a primitive, concept or top-level `type`. Semantic binding also rejects skipped slice-local `type` names and undeclared names at the member; compile-time validation does not. Also, syntax and identity information cannot produce a coherent semantic compilation, including reserved stored source `Default` or stream `All` names (also through `id` pins), stored-name collisions, an event-source `for` assertion without one unambiguous required scalar command destination type or a `produces` mapping, `then` event expectation, projection mapping, or constraint naming a property absent from the current event revision, an authorization policy, property rule or requirement referencing a generated value before generation, or a `produces` or `invokes` mapping that assigns a property of an incompatible type, such as an optional value into a required property; the diagnostic is located at the mapping and names the property and both types. |
| `PLAY0274` | Error | <a id="play0274"></a>A syntax location cannot be mapped to a supplied semantic source document. |

For read-model members, both compilers and editor validation share `PLAY0273` for known read-model shapes outside the value-type namespace; imported files are composed before checking. A slice-local `type` is skipped with Warning `PLAY0029` at its header, without a compile-time member error. Referencing it fails semantic binding (`screenplay specs`) with `PLAY0273` at the member, as does any undeclared name outside the value-type namespace. See [member value types](readmodels.md#member-value-types). Other property owners retain their existing unknown-type warning behavior.

Executable binding reports independent semantic contract failures together as `PLAY0273`, at the nearest source location. For graph projections, binding points to the mapping or key line, or to the handler line for an automatic mapping. When no more specific location is available, binding points to the enclosing declaration or, as a last resort, the application. Identity registration and application-wide version checks still stop at their first failure.

For an event-source assertion whose identity type cannot be determined, `PLAY0273` names the event and explains how to supply the missing contract: declare a read-model projection keyed on the event source (`$eventSourceId`) or a producing command with a required scalar destination. An unrouted producerless event can use one consistent required scalar projected key type; missing, conflicting or nonscalar keys remain refused. Case parameters and example overrides use that same projected identity type during parameter-target validation.

Comparison operands must be required, including command properties and protected read-model properties on either side. An optional operand is refused with `PLAY0268` at the comparison rather than deferred to semantic contract validation.

### Specification event-source assertions

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0275` | Error | <a id="play0275"></a>A specification event-source assertion is a bare `for` and does not provide a value. |
| `PLAY0276` | Error | <a id="play0276"></a>One specification command or event step declares its `for <value>` event-source assertion more than once. |

### Projection variants

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0277` | Error | <a id="play0277"></a>A `variant` line is not `variant <Name>`. |
| `PLAY0278` | Retired | <a id="play0278"></a>No longer reported. A projection variant without an `enters on` event is reported as `PLAY0382`. |
| `PLAY0279` | Error | <a id="play0279"></a>An `enters on` line is not `enters on <EventType> [key <expression>]`. |
| `PLAY0280` | Error | <a id="play0280"></a>A `variant` is declared inside another variant, and variants do not nest. |
| `PLAY0281` | Retired | <a id="play0281"></a>No longer reported. Duplicate variant names in one projection are reported as `PLAY0384`. |

### Opt-in completeness

These structural warnings run only when selected, after error-free whole-application source compilation. See [Completeness checks](completeness.md) for selection and exemptions and [editor diagnostic support](editor-diagnostics.md) for the TypeScript/C# boundary.

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0530` | Warning (opt-in: `--check data-bindings`) | <a id="play0530"></a>Visible screen bindings share a name but disagree on cardinality, resolved query or `by` parameter. Identical rebinding and sibling sections are allowed. |
| `PLAY0531` | Warning (opt-in: `--check data-bindings`) | <a id="play0531"></a>A screen binding's resolved read model or cardinality differs from its query's return. Optional and observable qualifiers are ignored; unresolved or ambiguous names are skipped. |
| `PLAY0532` | Warning (opt-in: `--check input-surfaces`, C# only) | <a id="play0532"></a>An action has no module-level command-bound form or issuing screen in the command's own slice, and leaves at least one non-generated command property unbound. A row action with `with` bindings such as `with id from item.id` supplies its own input surface when the bindings cover every non-generated property. Post-action navigation does not supply input; a title-only screen does not issue a command. The TypeScript compiler does not report this warning. |
| `PLAY0533` | Warning (on by default) | <a id="play0533"></a>A StateChange command has no used screen action (including a toolbar `item … action`), hook or attached behavior execute, and no reaction invokes it. A hook issues its slice's commands when it `runs`, or when it opens a slice that has a screen. Since Screenplay 6 the check runs with every model check and is no longer selected by `--check input-surfaces` or `--check PLAY0533`. A form alone is not an issuer; attached navigation or open dialog may reach an issuing screen. Automation and Translate commands are exempt. |
| `PLAY0534` | Warning (opt-in: `--check field-origins`) | <a id="play0534"></a>A declared read model has no builder or performer, or a top-level field lacks an identity, mapping, compatible AutoMap source, child or nested target. Variants are checked independently, including entering-event AutoMap; the owning slice's keyed-query property counts as identity. Opaque builders and unknown coverage are skipped. |
| `PLAY0535` | Warning (opt-in: `--check query-keys`) | <a id="play0535"></a>A query parameter cannot be held by its view's known identity or fields. Collection `by` parameters are held by a same-named compatible view field or composite key part, or by the identity; single-result `by` parameters must match the identity. Parameter optionality is ignored. Identity comes from the owning slice's unambiguous single-result keyed-query property or structurally resolved projection keys. Performer-served views, tenant-context parameters and unknown identity types are skipped. |
| `PLAY0536` | Warning (opt-in: `--check event-consumers`) | <a id="play0536"></a>The newest generation of a local event has no declared projection, reducer, reaction, constraint or interaction consumer. Specifications and production do not count. Imported external contracts are exempt; legitimate terminal facts may still be reported. |
| `PLAY0537` | Warning (opt-in: `--check navigation`) | <a id="play0537"></a>A screen is unreachable from contributions or attached shell-level behaviors, including through screen actions, row clicks, behaviors, discovered forms or opened dialog templates. Unattached named behaviors and unreachable cycles do not establish entry points. With no entry points, one application finding reports that no screen is reachable. |

### Model consistency

These errors are reported by ordinary compilation, including compilation of a folder as one application; semantic binding is not required. References resolve from the innermost scope outward. Unknown or ambiguous declarations and imported shapes are not guessed.

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0282` | Error | <a id="play0282"></a>A declarative `validate` rule targets a field absent from the command's declared shape, including named rules with implementation blocks. A dotted path is followed through declared composite `type`s; continuing past a primitive, concept or enum field is reported, while a path through an undeclared or imported type is left undecided. |
| `PLAY0283` | Error | <a id="play0283"></a>The type supplied by `reads <View> by <field>` is incompatible with every declared query `by` parameter of that view. Filter parameters do not substitute for a key. Parameter names may differ; distinct concepts remain distinct types. |
| `PLAY0284` | Error | <a id="play0284"></a>A `children` or `nested` block never populates a declared element field through its identity, explicit mappings, inherited `every` mappings, nested blocks, joins, or compatible AutoMap. Coverage is across the block's events, not a requirement that every update event fill every field. |
| `PLAY0285` | Error | <a id="play0285"></a>A specification's expected event contradicts every possible declared producer of its `when` command, using decidable literals, property copies and equality conditions. |
| `PLAY0815` | Error | <a id="play0815"></a>A specification `then invokes` line is not `then invokes <Command>`. |
| `PLAY0816` | Error | <a id="play0816"></a>A specification states `then invokes <Command>`, but no reaction declared in the specification's own slice invokes that command. A specification runs its own slice only, so the invocation can never be made. |
| `PLAY0286` | Error | <a id="play0286"></a>A specification value is not a member of the enum declared by that specific command, event, read-model field or query parameter. Bare members, qualified members and quoted member names are accepted. |
| `PLAY0287` | Error | <a id="play0287"></a>A command or reaction producer, a capture append mapping, or a specification's `given`/`then` event step, assigns a field absent from the referenced event's declaration. Dotted paths follow the same rule as `PLAY0282`: `title.missing` is reported when `title` is a primitive, concept or enum, `detail.missing` when `Detail` is a declared `type` without that field. A collection or optional composite field is addressed element-wise. |
| `PLAY0290` | Warning | <a id="play0290"></a>An `import` names an event, command, read model, concept or type the application declares itself. The declaration is what every reference resolves to and what these checks see, so the import has no effect - remove it. |
| `PLAY0291` | Error | <a id="play0291"></a>A structured value written as an indented block is malformed: an object line is not `member = value`, `member` with a block under it, or `member none`; a list line is not an `item`; a value is not a string, number, `true`, `false` or `null`; or a header has nothing under it and does not end in `none` or `empty`. See [structured values](structured-values.md). |
| `PLAY0292` | Error | <a id="play0292"></a>An object key does not name a property of the target's declared composite `type`. Unknown or imported types remain undecided. |
| `PLAY0293` | Error | <a id="play0293"></a>A statically known value has the wrong shape for its target: a collection expects a list, a declared composite expects an object, and a scalar cannot accept a list or object. |
| `PLAY0294` | Error | <a id="play0294"></a>A structured value repeats a member (including inside a nested object or list); each member may be stated once. |

An `import` never changes what these checks see: a name the application declares resolves to that declaration whether or not it is also imported, and an imported name nothing here declares keeps an unknown shape.

These checks do not execute handlers, custom predicates or opaque expressions. An undeclared query signature does not establish a read-key mismatch. An unknown event shape under AutoMap, or an open `all` subscription with AutoMap, leaves projection coverage undecidable. Outcome checks compare explicit producer mappings only; they do not invent mappings for omitted fields.

Concept compliance markers, qualifiers and secret scopes are admitted by ESM v13. `PLAY0268` refuses compliance on enum or event-source/stream identity concepts and refuses an event containing personal or explicitly subject-scoped secret values together with an explicit `subject` mark until lineage is admitted. The latter check is source/binder-only: subject marks have no ESM bytes. `PLAY0515` still rejects protected identities during source validation. The strict reader and programmatic validator refuse compliance below v13, unknown special categories or scopes, secret scope next to personal, and compliance on enum or identity concepts. Reasons remain report-only (`PLAY0270`).

Caller-supplied equality filters on collection queries are admitted by ESM v14. `PLAY0268` names the query, filter and reason for a refused filter: it has a `from` source, returns a single result, lacks a same-named scalar primitive/concept/enum property, differs in nominal type (ignoring optionality), repeats a name or duplicates `by`. Explicit scope and context-sourced `by` each have their own refusal. Performer queries are opaque reads, but a `by` or `filter` argument sourced from `$context` or `$identity` reports `PLAY0810` instead of being omitted from its shape. The strict reader and evaluator reject unknown/repeated filter values, missing required filters, null and type mismatches. `PLAY0468` applies to unknown/repeated/missing required specification arguments in both query spellings. See [Queries](queries.md).

ESM v26 admits chronological Date/DateTime comparisons only in command `require`, `produces when` and command/property validation rules. `PLAY0268` refuses mixed primitives, optional condition operands, concept rules, reaction `where`, protected read paths, `$context` and `today`; a refused whole comparison reports only this code, without checking literals. In an admitted position, an invalid date literal or a DateTime literal without an explicit offset or Z reports `PLAY0273`. Runtime offset-less DateTime inputs on participating properties reject with Validation before rules, even for skipped comparisons. See [command date comparisons](commands.md#chronological-command-date-comparisons).

ESM v28 admits Uuid `==` and `!=` only in command `require` and `produces when`. `PLAY0268` refuses ordering, optional or collection operands, two different Uuid concepts, Uuid against text, `$context`, reaction `where`, and Uuid in validation rules and concept rules; a refused whole comparison reports only this code, without checking its literal. In an admitted comparison, a literal that is not a lowercase hyphenated 36-character Uuid reports `PLAY0273`. See [Uuid equality in command conditions](commands.md#uuid-equality-in-command-conditions).

A refusal family moves out of PLAY0268 into its own code when a host must act on it differently; PLAY0268 means not representable in a supported ESM version yet. A `provide` from a file or code block no longer reports it: ESM v57 admits that value as an implementation attachment (decision 0167).

For executable-model dispositions, see `PLAY0268`–`PLAY0271` above and `PLAY0800` under [commands](#commands), [projection semantic-model admission](projections/semantic-model.md), [what the executable model admits for commands](commands.md#what-the-executable-model-admits), and [constraints](constraints.md).

### AST authoring

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0288` | Warning | <a id="play0288"></a>An accepted AST authoring operation canonically prints a touched document. The message states how many comments could not be retained and on which lines; attached comments follow their syntax owners, whitespace is normalized, and untouched documents retain their exact bytes. |
| `PLAY0289` | Error | <a id="play0289"></a>An empty authoring workspace has no source documents to compile to an executable model. You can still propose its first typed document. |

Source-authoring acceptance and executable readiness are separate verdicts. An authoring proposal validates the complete `.play` application and identity continuity without claiming that every language construct is supported by the executable backend profile. Executable-only workspace transactions remain strict.

### Event context paths

Every `$eventContext.<path>` - in a projection expression or in a dynamic dictionary key such as `countByType.$eventContext.eventType.id` - is checked against the [event context catalog](projections/event-context.md#available-properties). Chronicle resolves the path by reflection when it builds the projection and fails on one it cannot resolve, so this is the only place the mistake can be caught early. An unlisted member is a warning because a runtime may resolve more than the catalog lists; a path that can never resolve is an error.

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0295` | Warning | <a id="play0295"></a>An `$eventContext.<path>` opens with a member the event context does not have, such as `$eventContext.causationId`. A member resolves written camelCase or with only its first letter uppercased. |
| `PLAY0296` | Warning | <a id="play0296"></a>An `$eventContext.<path>` continues into something the member before it does not have, such as `$eventContext.eventType.name`. The derived function `Week` is case-sensitive: `occurred.Week` resolves and `occurred.week` does not. |
| `PLAY0297` | Error | <a id="play0297"></a>An `$eventContext.<path>` continues below `causation` or `tags`. They are collections with no addressing grammar, so a path below them never resolves. |
| `PLAY0298` | Error | <a id="play0298"></a>An `$eventContext` reference names no member, as in `$eventContext.` or a dynamic key ending in `.$eventContext`, or has an empty segment. |
| `PLAY0299` | Warning | <a id="play0299"></a>A dynamic dictionary key names a `$` source other than `$eventContext`, `$eventContent` or `$causedBy`, such as `bySource.$eventSourceId`. Only `$eventContext.<path>`, `$eventContent.<path>` and `$causedBy.subject`, `.name` or `.userName` are resolved; any other source becomes the literal key. |

### Specification semantics

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0350` | Error | <a id="play0350"></a>A command or event specification value is `null`. Leave out an optional command property to specify that it was not supplied; for an event value, an optional fact in Chronicle is a separate event. Optional read-model values may be null. |
| `PLAY0351` | Error | A `given readmodel` or `then readmodel` block does not state every declared key part, or its inferred identifier when no key is declared. A scalar `then query … result` block may derive its identifier from the argument. |
| `PLAY0352` | Error | <a id="play0352"></a>A specification without an action asserts an event or error, or has no read-state/query outcome. One actionless query with one error and no other outcome is admitted as a Validation rejection from ESM v18; an error without a query remains invalid. |
| `PLAY0353` | Error | <a id="play0353"></a>A specification value is null for a required property, or a nested command/event property is null; only optional read-model properties admit null. |
| `PLAY0354` | Error | <a id="play0354"></a>A structured specification object omits a required property of its declared composite type. |
| `PLAY0355` | Error | <a id="play0355"></a>The composite type declared for a structured specification value cannot be resolved. |
| `PLAY0356` | Error | <a id="play0356"></a>A typed structured specification object repeats a member; inline JSON duplicates are caught earlier by `PLAY0294`. |
| `PLAY0357` | Error | <a id="play0357"></a>An ESM message beginning with `$strings.` has no valid dotted key. Keys follow `.strings` assignments: an ASCII letter or underscore first, then word characters; subsequent segments contain one or more word characters. |
| `PLAY0358` | Error | <a id="play0358"></a>A specification declares more than one `when` action (command or appended event). |
| `PLAY0359` | Error | <a id="play0359"></a>`then events in any order` is malformed or repeated. |

### Interaction

The interaction model - behaviors, the `on` clauses that start them, the actions they run and the continuations those actions branch into. The fifty codes from `PLAY0300` upwards are reserved for this band as a whole, so a later addition lands beside its siblings rather than wherever there happened to be room.

A behavior is *deferred* from the backend ESM v1 profile in the same way every other UI construct is - see `PLAY0269`. Deferred does not mean droppable: the syntax tree, the printer and the semantic model carry every interaction construct in full, and a target that cannot realize one reports it rather than dropping it.

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0300` | Error | <a id="play0300"></a>A behavior declaration is not of the form `behavior <Name>`. |
| `PLAY0301` | Error | <a id="play0301"></a>A behavior name is declared more than once. |
| `PLAY0302` | Error | <a id="play0302"></a>A line in a behavior body is neither `description`, `parameter`, `order` nor an `on` binding. |
| `PLAY0303` | Error | <a id="play0303"></a>A behavior parameter declaration is not of the form `parameter <name> [<Type>]`. |
| `PLAY0304` | Error | <a id="play0304"></a>A behavior declares the same parameter name more than once. |
| `PLAY0305` | Error | <a id="play0305"></a>A behavior `order` is not an integer. |
| `PLAY0306` | Warning | <a id="play0306"></a>A behavior declares no bindings, so nothing it is attached to can run anything. |
| `PLAY0307` | Error | <a id="play0307"></a>An `on` clause does not name a valid trigger. Use a built-in interaction kind, an `event`, an `interval` with an integer amount from 0 to 2,147,483,647, a declared application trigger, or a signal inside an extension component. |
| `PLAY0308` | Error | <a id="play0308"></a>An interaction binding declares no actions. |
| `PLAY0309` | Error | <a id="play0309"></a>An interaction binding declares `where` more than once. |
| `PLAY0310` | Error | <a id="play0310"></a>A line where an action was expected does not name one of the action kinds. |
| `PLAY0311` | Error | <a id="play0311"></a>An `execute` action is not of the form `execute <Command>`. |
| `PLAY0312` | Error | <a id="play0312"></a>A `navigate` action is neither `navigate to <Screen>` nor `navigate back`. |
| `PLAY0313` | Error | <a id="play0313"></a>An `open dialog` action does not name a dialog template, or a `close` action is not `close dialog`. |
| `PLAY0314` | Error | <a id="play0314"></a>A `refresh` action does not name a query. |
| `PLAY0315` | Error | <a id="play0315"></a>A `set` action is not of the form `set <target> to <value>`. |
| `PLAY0316` | Error | <a id="play0316"></a>A `notify` action is not of the form `notify <info\|warning\|error> "<text>"`. |
| `PLAY0317` | Error | <a id="play0317"></a>A `confirm` action carries no message. |
| `PLAY0318` | Error | <a id="play0318"></a>A `raise` action does not name an application trigger. |
| `PLAY0319` | Error | <a id="play0319"></a>An action argument is not of the form `with <name> from <binding>`. |
| `PLAY0320` | Error | <a id="play0320"></a>A continuation is attached to an action that cannot fail, so it could never run. `navigate`, `notify`, `set` and `close dialog` have no outcome to branch on. |
| `PLAY0321` | Error | <a id="play0321"></a>An `on result` continuation is attached to something other than `open dialog`. |
| `PLAY0322` | Error | <a id="play0322"></a>A `uses` clause is not of the form `uses <Behavior>`. |
| `PLAY0323` | Error | <a id="play0323"></a>An argument at a `uses` site is not of the form `<parameter> <value>`. |
| `PLAY0324` | Error | <a id="play0324"></a>Interaction nesting went deeper than the compiler admits. Extract the inner actions into a named behavior. |
| `PLAY0325` | Warning | <a id="play0325"></a>An `interval` trigger is below the floor a client can usefully honour. |
| `PLAY0326` | Error | <a id="play0326"></a>An application trigger is declared with a name reserved as a built-in interaction kind. `on <Name>` would mean the interaction and never the trigger, so the declaration would be unreachable. |
| `PLAY0330` | Warning | <a id="play0330"></a>An action names a command the document does not declare. |
| `PLAY0331` | Warning | <a id="play0331"></a>A `navigate to` action names a screen the document does not declare. |
| `PLAY0332` | Warning | <a id="play0332"></a>A `refresh` action names a query the document does not declare. |
| `PLAY0333` | Warning | <a id="play0333"></a>An `open dialog` action names a dialog template the document does not declare. |
| `PLAY0334` | Warning | <a id="play0334"></a>A `raise` action or an `on` clause names an application trigger the document does not declare. |
| `PLAY0335` | Warning | <a id="play0335"></a>An `on event` clause names an event the document does not declare. |
| `PLAY0336` | Warning | <a id="play0336"></a>A `uses` clause names a behavior the document does not declare. |
| `PLAY0337` | Error | <a id="play0337"></a>A `uses` site supplies an argument the behavior declares no parameter for. |
| `PLAY0338` | Error | <a id="play0338"></a>A `uses` site leaves a behavior parameter without an argument. |
| `PLAY0339` | Warning | <a id="play0339"></a>Actions follow an unconditional navigation, so they could never run. |
| `PLAY0340` | Warning | <a id="play0340"></a>Another file of a folder repeats an attachment of the same `module` or `feature` - a `uses` of the same behavior with the same arguments, or an inline `on` block identical to one already attached. Only the first, in file-path order, is kept; the repeat is ignored and the warning names the file that attached it first. Folders written by earlier versions restate a module's or feature's attachments in every descendant file, and report this once per copy. |
| `PLAY0341` | Error | <a id="play0341"></a>A guarded action child is not `when <condition> execute <Command>`, `otherwise hidden`, `otherwise execute <Command>` or `navigate to …`; navigation is repeated, or `otherwise hidden` has command arguments. |
| `PLAY0342` | Error | <a id="play0342"></a>A label-headed guarded action declares no `when` alternatives. |
| `PLAY0343` | Error | <a id="play0343"></a>A guarded action repeats `otherwise`, or declares a `when` alternative after it. |
| `PLAY0344` | Error | <a id="play0344"></a>A guarded action condition does not compare an `item.<field>` path with a literal. Ordering operators require a number; `contains` and `starts with` require a string. |
| `PLAY0345` | Warning | <a id="play0345"></a>An item path in a guarded action condition or input binding names no subject field, continues past a scalar, or crosses a collection-valued field. |
| `PLAY0346` | Warning | <a id="play0346"></a>A guarded action or guarded interaction has no nearest `data` subject, or multiple data directives tie in its nearest container; an authored `for item` over several data is ambiguous unless a table in scope shows exactly one collection data, and the message names the candidates. Field checks are skipped until the subject resolves. |
| `PLAY0347` | Warning | <a id="play0347"></a>Earlier alternatives provably shadow an alternative. Guards use first-match order; proof uses DNF comparison-set inclusion with a 64-disjunct expansion cap. Overlap alone is not reported. |
| `PLAY0348` | Warning | <a id="play0348"></a>A guarded alternative or `otherwise execute` supplies a `with` argument the chosen command does not declare, or binds a subject field whose collection cardinality differs from the command input. |

Guarded-action checks `PLAY0341`–`PLAY0348` are shared by the TypeScript compiler, Monaco and VS Code. Subject and command shapes that are imported but undeclared, or ambiguous, remain unknown rather than guessed. See [Editor diagnostic support](editor-diagnostics.md) for the remaining C#-only checks.

An inline `on` block is an anonymous behavior, so it has no name to report against. Diagnostics inside one cite the position and the trigger instead.

### Match validation binding

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0366` | Error | <a id="play0366"></a>A bare named `matches` pattern is not defined; only `email` is defined. Use a quoted portable pattern for custom matching. |
| `PLAY0367` | Error | <a id="play0367"></a>A quoted `matches` operand has invalid regular expression syntax. |
| `PLAY0699` | Error | <a id="play0699"></a>A `matches` pattern uses a construct outside the [portable match dialect](commands.md#portable-match-dialect), exceeds 1,000 source code units or exceeds 3,000 expanded nodes (including optional, loop and alternative choice points). Names the construct and suggests an equivalent where one exists; both compilers report it. |
| `PLAY0787` | Warning | <a id="play0787"></a>An exact Studio v1/v2 lookaround text-rule shape is deprecated. Binding preserves the syntax but stores its equivalent first-class ordinal rule. Use the literal text rule or `==`/`!=` instead. Other lookarounds still report `PLAY0699`. |
| `PLAY0368` | Error | <a id="play0368"></a>A validation rule names a severity other than `information`, `warning` or `error`. |
| `PLAY0369` | Error | <a id="play0369"></a>A `require` body has an invalid or repeated `severity` directive. |

### Projection binding

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0380` | Warning | <a id="play0380"></a>A projection construct binds, but Chronicle's projection lowering drops part of it: `all` inside a `children` or `nested` block loses its subscription to every event type and behaves as `every`. |
| `PLAY0381` | Warning | <a id="play0381"></a>A projection-level `key` is parsed but does not route events in Chronicle or the executable semantic model. Declare keys on each `from` (or its events). |
| `PLAY0382` | Error | <a id="play0382"></a>A variant declares no `enters on` event. |
| `PLAY0383` | Error | <a id="play0383"></a>A projection-level shared handler maps a property absent from a variant's known read-model shape. Unknown shapes remain undecided. |
| `PLAY0801` | Error | <a id="play0801"></a>An event is used more than once at one projection level across `from`, `remove with`, `remove via join` and `clear with`, or more than once in that level's separate join set. Each children, nested and variant block starts fresh sets. One event cannot update two rows of the same level; see [from-event](projections/from-event.md). |
| `PLAY0802` | Error | <a id="play0802"></a>An event source's stored name is exactly `Default`, or an event stream's stored name is exactly `All`. The stored name is the `id` pin when present, otherwise the declaration name. Choose a nonreserved stored name; comparison is ordinal. See [event sources](event-sources.md). |
| `PLAY0803` | Warning | <a id="play0803"></a>An admitted `matches` pattern has exponential ambiguity in browser backtracking. Names the repeated subexpression and suggests a simple equivalent where available. Both compilers check up to 256 expanded positions and 500,000 construction/edge-pair steps; exceeding either cap silently skips analysis. Polynomial ambiguity is not checked. See [portable match dialect](commands.md#portable-match-dialect). |
| `PLAY0384` | Error | <a id="play0384"></a>Two variants in one projection have the same name. |
| `PLAY0385` | Error | <a id="play0385"></a>An entering event is claimed more than once in one projection. |
| `PLAY0386` | Error | <a id="play0386"></a>A `given caller` line is not `authenticated`, `role "<name>"`, or `claim "<type>" = "<value>"`. |
| `PLAY0387` | Error | <a id="play0387"></a>A specification declares more than one `given caller` block or `then denied` outcome. |
| `PLAY0388` | Error | <a id="play0388"></a>`then denied` contains extra text or is mixed with another outcome. |
| `PLAY0389` | Error | <a id="play0389"></a>A specification exercises an authorized command or query without a `given caller` fixture or `given caller as <Persona>`. A command or query gated only by an anonymous policy needs no caller, so its specifications may omit it. |

### Constraints in the semantic model

These diagnostics cover [constraint](constraints.md) binding and the parser warning for file-backed constraints.

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0390` | Error | <a id="play0390"></a>A `unique` constraint names an event the application does not declare. |
| `PLAY0391` | Error | <a id="play0391"></a>A `unique <property> on <Event>` constraint names a property the event does not declare. |
| `PLAY0392` | Error | <a id="play0392"></a>Two constraints in the application share a name. The name is a constraint's identity in the event store - it keys the constraint's index and its violations - so it is unique across the whole application, not just its slice. |
| `PLAY0393` | Error | <a id="play0393"></a>`ignore casing` is declared on a `unique event` constraint; it applies only to unique property values. |
| `PLAY0394` | Warning | <a id="play0394"></a>Another file declares an identical `authorize` gate on the same module or feature. The first is kept and the repeated gate is ignored; distinct gates accumulate with AND. |
| `PLAY0396` | Warning | <a id="play0396"></a>A `file <Path>` constraint names a Chronicle `IConstraint` class, which can only declare uniqueness. Use `unique ...` for portable uniqueness; put other rules in command validation or a `require` condition. |

### Inline code migration

Use an opening fence with an info string, such as ` ```csharp ` (without the spaces), for every inline implementation. Use ` ```text ` for multiline descriptions. The old language-line form, `validate csharp`, and bare description fences still parse during the deprecation window; printing a document converts them to the new form.

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0397` | Warning | <a id="play0397"></a>An inline code block uses a separate language line, `validate csharp`, a multiline description uses a bare fence, or a workflow or state machine uses a deprecated verb: `action ... sends`, `entering send`, `entering start` or `then sends`. The message names the replacement (`invokes` or `starts`; see the migration notes in [workflows](workflows.md) and [state machines](statemachines.md)). |

A compiler-authored typed repair is offered only when `PLAY0397` identifies a
`validate csharp` header or a deprecated `sends`, `send` or `start` lifecycle verb. It uses an identity replacement and canonical printing
to produce a tagged `` ```csharp `` fence or the `invokes` and `starts` forms. The entire file is reprinted; other
legacy forms and whitespace may change, but a repair that would drop any comment
is refused. Preview it through the revision-checked AST authoring contract (or
MCP `read-workspace` repairs / `propose-repair`); review the bytes before applying.
Other legacy forms are not individually offered as repairs.

### Repeated command or reaction-trigger reads

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0410` | Error | <a id="play0410"></a>A command or reaction trigger reads the same view more than once without an alias on every instance. |
| `PLAY0411` | Error | <a id="play0411"></a>Two reads in a command or reaction trigger use the same alias. |
| `PLAY0412` | Error | <a id="play0412"></a>A reads alias collides with a command property or reaction trigger value. |

### Implementation attachment loading (host-supplied)

These warnings are returned by `AttachmentFiles.Load` for implementation files that remain `UnresolvedFile`. Syntax compilation alone does not read files.

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0430` | Warning | <a id="play0430"></a>An attachment path is absolute, drive-qualified, escapes the model root, or is not portable. |
| `PLAY0431` | Warning | <a id="play0431"></a>An attachment or a directory on its path is a symbolic link or reparse point. |
| `PLAY0432` | Warning | <a id="play0432"></a>An attachment or a directory on its path is missing. |
| `PLAY0433` | Warning | <a id="play0433"></a>An attachment exceeds 2 MiB or the attachment set exceeds 8 MiB. |
| `PLAY0434` | Warning | <a id="play0434"></a>An attachment cannot safely be read as UTF-8 text. |

### Executable semantic model

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0445` | Warning | <a id="play0445"></a>A v1–v3 flat executable-model projection transition carries deprecated `ZeroOrOne` or `Many` affected-instance cardinality. Chronicle routes one key per transition; use a join for structural many. Returned by `ExecutableSemanticModel.DeprecationDiagnostics` for constructed or deserialized ESM, with a model-level location because ESM does not retain source positions. The source binder produces only `One`; query cardinality is unaffected. |
| `PLAY0449` | Error | <a id="play0449"></a>A `given` fact needs a historical event shape (message names the event and revision), which Screenplay does not consume yet; or an event's source revision disagrees with its persisted catalog revision and requires explicit forward advancement. There is no fallback from current to historical properties. |

### File imports

See [Imports](imports.md).

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0454` | Error | <a id="play0454"></a>An `import` inside a module or feature does not name files as `import "<path or glob>"`. |
| `PLAY0455` | Warning | <a id="play0455"></a>A file import pattern with wildcards matches no `.play` file. |
| `PLAY0456` | Error | <a id="play0456"></a>A file import names one file, without wildcards, and that file does not exist. |
| `PLAY0457` | Error | <a id="play0457"></a>Two imports place the same file in a module or feature where neither lies inside the other. A file belongs in one place. |
| `PLAY0458` | Error | <a id="play0458"></a>Imports keep placing a file deeper than 32 levels - they form a cycle. |
| `PLAY0459` | Error | <a id="play0459"></a>A file imported into a module or feature declares a module other than the one it is placed in. Restating the module it is placed in is allowed. |
| `PLAY0460` | Error | <a id="play0460"></a>The top level of a file imported into a module or feature holds something that scope cannot hold, such as a `screen template` in a file placed in a feature. |

### Refusal branches, redelivery and no-event assertions

Refusal branches and `$refusal` values bind and execute from ESM v19. Redelivery and `then no events` bind and execute from ESM v17; earlier strict readers reject their respective canonical members.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0538` | Error | <a id="play0538"></a>An `on refused` header is malformed, uses an unsupported selector, or appears outside an `invokes` block. Use `on refused [by validation \| by constraint [<Name>] \| by authorization]`. |
| `PLAY0539` | Error | <a id="play0539"></a>A refusal branch is empty, repeats or adds children to `acknowledge`, combines acknowledgement with productions, or contains another kind of effect. Use `acknowledge` alone or one or more `produces <Event>` blocks. |
| `PLAY0540` | Warning | <a id="play0540"></a>A refusal branch is shadowed by an earlier selector, or its declared constraint targets none of the invoked command's events. Bare refusal covers validation and constraints, not authorization. |
| `PLAY0541` | Error | <a id="play0541"></a>A `$refusal` value is outside a branch's event mapping, has an unknown member, uses `constraint` outside a constraint selector, or targets an incompatible property type. The values `reason`, `constraint` and `message` are String values. |
| `PLAY0542` | Error | <a id="play0542"></a>A named constraint in a refusal selector does not resolve to a declared constraint. |
| `PLAY0557` | Warning | <a id="play0557"></a>An `on refused by authorization` branch invokes a command gated by its own, feature or module authorization without a declared invoking identity. With no caller the reference runner always refuses the command. Arc runs commands as the system only for a reactor carrying `[ExecuteCommandsAsSystem]`. Declare `runs as system role "<Role>"` to state the intended identity; it suppresses this warning and selects released ESM v10. Refusal branches select ESM v19. |
| `PLAY0543` | Error | <a id="play0543"></a>`when redelivered <Event> to <Reaction>` is malformed, or its values, optional `for` and route locator do not identify exactly one definitely matching given event occurrence with no undecidable candidates. Use `for`, values, `stream` or `no stream` to narrow the locator. |
| `PLAY0544` | Error | <a id="play0544"></a>The redelivery reaction is unknown or ambiguous, or has no event trigger on the stated event. |
| `PLAY0545` | Error | <a id="play0545"></a>`then no events` is malformed, repeated, has child mappings, or accompanies event, event-order, error or denial expectations. Use one leaf assertion after an action, including `when append`; read-model, query and response assertions may accompany it. |

### Reaction command identity

`runs as` is admitted by released ESM v10; `PLAY0268` no longer refuses reaction command identity. Omitting it preserves existing executable bytes. System claim conditions evaluate to unknown and a final unknown denies.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0647` | Error | <a id="play0647"></a>`runs as` is malformed, repeated or misplaced, or contains an empty or duplicate role. Use one reaction-level `runs as system [role "<Role>" and role "<Role>"]` line. Roles are quoted literals; zero roles is allowed. |
| `PLAY0648` | Warning | <a id="play0648"></a>A reaction invokes a command with its own or inherited authorization gate without declaring `runs as`. Both compilers report at most one finding per invocation; an authorization refusal branch receives `PLAY0557` instead. |
| `PLAY0649` | Warning | <a id="play0649"></a>The reaction declares identity but has neither invocations nor an inline or `file` implementation body. Both compilers check this. |
| `PLAY0650` | Warning | <a id="play0650"></a>C# binder only: a declared role is referenced by no invoked command's effective gate. Opaque gates and inline or `file` reaction bodies suppress this least-privilege finding. |
| `PLAY0651` | Warning | <a id="play0651"></a>C# binder only: the declared system identity definitely cannot satisfy an invoked command's effective gate. Claim conditions and other unknown results are not treated as definite denial. |
| `PLAY0652` | Warning / Information | <a id="play0652"></a>Opt-in `privilege` completeness: each producer of an elevated reaction's trigger event must require every declared system role. Ungated commands, captures and reaction productions produce Warning; opaque gates produce Information because they cannot be compared. Clock and application triggers have no producer and are silent. |

See [Refusal branches](reactions.md#refusal-branches), [Redelivery specifications](specifications.md#redelivery-specifications) and [Specification syntax](specifications.md#syntax).

### Specification actions

See [Specifications](specifications.md#clocks-triggers-and-captures).

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0461` | Error | <a id="play0461"></a>A `given clock` or `when clock` does not state one ISO 8601 instant with an offset or `Z`, or `given clock` is repeated. |
| `PLAY0462` | Error | <a id="play0462"></a>A `when trigger` line is not `when trigger <Trigger>`. |
| `PLAY0463` | Error | <a id="play0463"></a>A `given capture` or `when capture` line is not `<given\|when> capture <Capture>`. |
| `PLAY0464` | Error | <a id="play0464"></a>A `when query` line is not `when query <Query>`, a `then result` line is not `then result [exactly]`, or `then no result` is malformed or repeated. |
| `PLAY0465` | Error | <a id="play0465"></a>A query result is asserted without `when query`, a performed query asserts no outcome, results conflict with no result, or a query error is combined with an action, multiple calls/errors, a result, `then no result`, denial or another outcome. Both compilers share the query-error shape checks; executable v18 admission and Validation comparison remain C# checks. |
| `PLAY0466` | Warning | <a id="play0466"></a>A `when trigger` names a trigger nothing declares or registers, or a value its declaration does not carry. |
| `PLAY0467` | Warning | <a id="play0467"></a>A `given capture` or `when capture` names a capture the application does not declare. |
| `PLAY0468` | Error | <a id="play0468"></a>A `when query` or `then query … arguments` argument is unknown or repeated, or a required `by` or filter argument is missing. |

### Inline event declarations and metadata

These codes cover [inline command events](commands.md#declare-an-event-inline) and [event metadata](events.md#authoring-metadata).

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0469` | Warning (inline), information (plain) | <a id="play0469"></a>A production copies the command identifier into payload while targeting that same identifier. The inline-only repair removes the property and mapping, explicitly changes the event contract, retires its property address, and is excluded from fix-all. Consumers, opaque implementation impact or comment loss refuse the repair. Plain/standalone contracts receive guidance only: review persistence and generation evolution before changing their shape. To keep the stored contract instead, remove the copy with `propose-property` (`action: "remove"`, `newGeneration: true`, `CanonicalizeTouchedDocuments`), which drafts generation N+1 without the copy and extracts an inline event in the same proposal. The result is an evolution draft, not deployment-ready. |
| `PLAY0470` | Error | <a id="play0470"></a>A command targets another event source but one or more productions omit `for`, or both an inline and a plain production omit `for` and therefore have different defaults. The diagnostic names the production. State every destination explicitly; cross-source execution is still unsupported. |
| `PLAY0471` | Information | <a id="play0471"></a>An event's `id` equals its current name. The typed removal repair covers inline and standalone declarations, preserves the executable model and catalog, and refuses comment loss. Monaco and VS Code also offer an [editor quick fix](vscode.md#event-quick-fixes) to remove the complete line unless it has a trailing comment. |
| `PLAY0472` | Error | <a id="play0472"></a>Event `id` is missing its nonempty quoted value or is repeated. |
| `PLAY0686` | Warning (retired) | <a id="play0686"></a>No longer reported: ESM v16 carries event `id` pins as stored type names under decision 0075. Retained for compatibility with earlier compiler warnings. See [event rename pins](events.md). |
| `PLAY0473` | Error | <a id="play0473"></a>An inline event name collides with a standalone declaration, import, or another inline declaration. |
| `PLAY0474` | Error | <a id="play0474"></a>`produces event` occurs outside a command, such as in a reaction. |
| `PLAY0475` | Error | <a id="play0475"></a>An inline event declares `generation` in its header or body. Extract it before evolving generations. |
| `PLAY0476` | Error | <a id="play0476"></a>A production supplies unescaped system-assigned `namespace`, `sequence`, `correlation`, `causation`, `causedBy`, or `occurred`, or an inline event supplies `origin`. |
| `PLAY0477` | Error | <a id="play0477"></a>Event documentation is not one nonempty fenced Markdown block, or is repeated. |
| `PLAY0558` | Error | <a id="play0558"></a>Module, feature, slice, command, read-model or reaction documentation is not one nonempty fenced Markdown block, or is repeated. |
| `PLAY0559` | Warning | <a id="play0559"></a>Files give different documentation for one module or feature. The first documentation is kept. |
| `PLAY0572` | Error | <a id="play0572"></a>A `given caller as <Persona>` reference is malformed, has body lines, or names an unknown top-level persona. Unknown references list declared personas. |
| `PLAY0573` | Error | <a id="play0573"></a>A persona caller cannot be synthesized or verified against its policies. Binding names the persona, policy and refusal (`negation`, `nonLiteralClaim`, `roleClaim`, `opaqueImplementation`, `unresolvedPolicy`, `noPolicies`); use an explicit `given caller`. `negation` means that a policy uses `not` over something other than roles or in a policy that reads state, or excludes a role the caller needs. |
| `PLAY0574` | Warning | <a id="play0574"></a>Opt-in `personas` check: none of a persona's policies gates a command, query or inherited screen scope. |
| `PLAY0575` | Warning | <a id="play0575"></a>Opt-in `personas` check: an effective command or query gate definitely denies every declared persona's synthesized caller; unsynthesizable or undecidable callers are unknown. |
| `PLAY0576` | Information | <a id="play0576"></a>Opt-in `personas` check: required atoms do not pin an `or` with multiple buildable alternatives. Names an unchosen alternative and suggests adding a policy that pins it. |

Malformed typed mappings and duplicate destinations retain `PLAY0044` and `PLAY0193`. Descriptions retain their existing diagnostics. Event descriptions and documentation retain their information diagnostic (`PLAY0270`). Event rename pins that differ from the event name select ESM v16 and carry `storedName`; equal-name pins keep the earlier version and bytes, and `PLAY0686` is retired. Invalid pins, generation disagreements and stored-name collisions use `PLAY0472`.

### Production destination advice and repairs

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0478` | Information | <a id="play0478"></a>A plain `produces <Event>` omits `for` and its command has one required scalar identifier. Conditional productions and optional or collection identifiers are not reported. |

`PLAY0478` does not change routing or executable-model bytes. Its typed repair
replaces the production with one that explicitly states `for <identifier>`.
Accept it only when that event should address the command's identifier: a plain
omission can intentionally use an allocated identity, or inherit another
production's explicit destination. The repair is not offered for an optional or
collection identifier. It is also refused when the original or candidate has no executable model,
when the repair would change the language or semantic version, or when any other production's
effective destination would change (including through a command default).
Discovery verifies these conditions and comment preservation once per subject on an
immutable workspace snapshot; a new snapshot cannot reuse those verification results.

The verified `PLAY0478` repair is available through the
[MCP repair workflow](mcp/authoring-tools.md#fix-a-diagnostic).
Monaco and VS Code do not offer a quick fix for `PLAY0478` or `PLAY0470`.
`PLAY0470` has a separate [explicit-intent MCP workflow](mcp/authoring-tools.md#establish-production-destinations):
select every event-production occurrence, confirm explicit expressions and existing
named routes, then review the retained candidate report before explicit apply.
Only missing `for` expressions are filled. This establishes author-selected routing
from an invalid model; it proves no executable preservation and offers no fix-all.

For `PLAY0166` on a command production, a typed repair can add an `event`
declaration to the producing slice. Properties follow mapping order; command
property paths retain their types and concepts (including compliance markings),
and `$context.occurred` becomes `DateTime`. No generation, tags, subject or origin
is inferred. Unknown sources, literals, computations, reads, conflicting producer
shapes, imported or already-declared events, and cross-file producers have no
repair. Any workspace document with parser errors also blocks inference, because its partial
syntax may hide a contract or another producer. Reaction and capture producers are not inferred.

Both repairs require canonical formatting consent and refuse any dropped comment.
Discovery verifies authoring acceptance for `PLAY0166` too: an inferred event whose
fields conflict with a specification is not offered. Discovery reuses cached acceptance
and conflicts on the same immutable workspace snapshot; diagnostics are never cached.
Every proposal runs one fresh transaction, even after discovery. A matched repair
that fails returns that transaction's typed conflicts and full diagnostics; `UnknownRepair`
means no recipe matches the code and original subject, not a verification failure.
Discovery and preview never write source. Review the write plan and explicitly
accept it through the [workspace authoring contract](ast-authoring.md) or
[MCP repair workflow](mcp/authoring-tools.md#fix-a-diagnostic). Stale workspace or catalog
revisions are rejected. Source authoring and executable readiness remain separate;
for example, compliance attributes and nested mapping paths can require capabilities
the executable model does not yet admit.

### Optional values and spelling repairs

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0479` | Information | <a id="play0479"></a>A type uses the [legacy optional suffix](types.md#compatibility-note). Write `optional` after the type. This does not fail `--warnaserror`. |
| `PLAY0480` | Error | <a id="play0480"></a>`optional` follows `identifier`. Write the modifiers in the order `Type optional identifier`; command identifiers must still be required and scalar. |
| `PLAY0481` | Error | <a id="play0481"></a>A read uses `optional`. Optional reads are not yet supported; their absence behavior is reserved for [#308](https://github.com/Cratis/Screenplay/issues/308). |

`query Q => observable?` is the sole exception: its `?` is the only spelling that preserves a one-shot query returning an optional scalar type named `observable`. It produces no `PLAY0479` and is excluded from occurrence repairs and document migrations. See [Queries](queries.md#observable-queries).

`PLAY0479` points at the complete type reference. VS Code marks it deprecated.
Its workspace repair replaces only the spelling at that occurrence; a document
repair combines all such replacements in one verified transaction. Both reparse
the result, require unchanged syntax structure, and check that the selected
information diagnostics disappear. Use `PreserveTrivia` to keep comments, alignment,
line endings and encoding. Canonical reprinting is a separate explicit choice.
Discovery and preview never write files; acceptance still requires current workspace
and catalog revisions. Monaco and VS Code also offer verified TypeScript quick fixes
for one occurrence or the entire document, without requiring .NET.

### Generated values and command responses

Generated properties, command responses, generated fixtures and return expectations are admitted as **ESM v7**. A pre-generation reference from authorization (including inherited/composed policies or a generated identifier's implicit subject), a property rule or a requirement reports `PLAY0273`: reference an input property or remove `generated`. Rules on a generated concept select ESM V20: Proven rules are silent, Refuted rules report `PLAY0688` with a witness and Unproven rules report `PLAY0689` with a reason. Earlier ESM readers refuse these rules rather than drop them; fixtures are checked after shape validation, with failures rejected as Contract and opaque predicates remaining Unsupported. Missing generation fixtures bind, but reached generation returns `Unsupported(IdentityAllocation)` and cannot pass a specification. Other unadmitted constructs still block executable binding. See [commands](commands.md#generated-values-and-responses) and [fixtures](specifications.md#generated-fixtures-and-return-expectations).

For response and generated-fixture compatibility checks only, `Date` values must be quoted `yyyy-MM-dd` calendar dates. `DateTime` values must be quoted `yyyy-MM-ddTHH:mm:ss`, optionally followed by a decimal fraction of 1–7 digits, and always end in uppercase `Z` or an explicit `+HH:mm` / `-HH:mm` offset. Years range from 0001 to 9999; calendar days must exist, hours range from 00 to 23, and minutes and seconds from 00 to 59. Offsets range from `-14:00` to `+14:00`; at 14 hours the minutes must be 00. These checks do not change general literal parsing. Imported or unresolved value shapes remain unknown rather than being inferred from their names.

| Code | Severity | Reported when |
|---|---|---|
| `PLAY0482` | Error | <a id="play0482"></a>A generated property is declared outside a command. |
| `PLAY0483` | Error | A generated property is not a required, noncollection generatable concept (implicit Uuid uuid or an explicit generation declaration). |
| `PLAY0484` | Error | <a id="play0484"></a>Property modifiers repeat or are out of order. Write `Type optional generated identifier`. |
| `PLAY0485` | Error | <a id="play0485"></a>A generated property is supplied as request or form input. |
| `PLAY0486` | Error | <a id="play0486"></a>A command response is malformed, empty, repeated or conditional. |
| `PLAY0487` | Error | <a id="play0487"></a>A response source does not reference one direct command property. |
| `PLAY0488` | Error | <a id="play0488"></a>A response block repeats a field name. |
| `PLAY0489` | Error | <a id="play0489"></a>A response uses a collection or whole read model, or an explicit field type differs from its source's type, collection shape or optionality. |
| `PLAY0490` | Error | <a id="play0490"></a>A generated fixture repeats a target, names an unknown, nongenerated or identifier property, or supplies an incompatible or nonconcrete value. |
| `PLAY0491` | Error | <a id="play0491"></a>A return expectation is malformed, repeated, incompatible with the response contract, lacks a command action, or accompanies an error or denial. |

### Handler implementation intent

| Code | Severity | Reported when |
| --- | --- | --- |
| `PLAY0492` | Error | <a id="play0492"></a>An implementation wrapper has an operand, duplicate wrapper, unknown child or nested file child. |
| `PLAY0493` | Error | <a id="play0493"></a>A hint is not one nonblank quoted string, or has children. |
| `PLAY0494` | Error | <a id="play0494"></a>A handler mixes direct/wrapped sources, or a wrapper selects more than one file/inline payload. |

These wrapper diagnostics also apply to operation phases. Pending or attached intent is not executable admission.

### Operations and external systems

| Code | Severity | Reported when |
| --- | --- | --- |
| `PLAY0495` | Error | <a id="play0495"></a>An external system declaration, or an ability, outcome, `returns` block, `extension`, `setting` or `activation` line inside one, is malformed or repeated. |
| `PLAY0496` | Error | <a id="play0496"></a>An operation declaration or phase is malformed, or supplies event-only metadata. |
| `PLAY0497` | Error | <a id="play0497"></a>A production reference is ambiguous, or a qualified production does not resolve to an explicit operation. |
| `PLAY0498` | Error | <a id="play0498"></a>An operation name collides with an event or another operation in its owning slice. |
| `PLAY0499` | Error | <a id="play0499"></a>An operation is produced outside a command. |
| `PLAY0500` | Error | <a id="play0500"></a>An operation must reference exactly one uniquely declared external system. |
| `PLAY0501` | Error | <a id="play0501"></a>An operation input mapping is missing, repeated, unknown or incompatible with its declared type. |
| `PLAY0502` | Error | <a id="play0502"></a>An operation specification step is malformed, unresolved, duplicated, incompatible with its command action or asserts undeclared compensation. |
| `PLAY0508` | Error | <a id="play0508"></a>A numeric preamble has an unknown or malformed spelling, or a `numbers exact` document nests another `numbers` directive inside a declaration; only a top-level `numbers exact` is recognized. |
| `PLAY0509` | Error | <a id="play0509"></a>A physical document repeats its numeric preamble. |
| `PLAY0510` | Error | <a id="play0510"></a>A numeric preamble follows domain, imports or declarations. |
| `PLAY0511` | Error | <a id="play0511"></a>A complete number cannot be represented exactly in the bounded Decimal domain. |
| `PLAY0512` | Error | <a id="play0512"></a>Declaration-bearing physical documents or marked import barrels disagree on numeric mode. |
| `PLAY0513` | Error | <a id="play0513"></a>Source options or inserted numeric values disagree with their owning mode. |

The numeric rows are syntax diagnostics. A valid `numbers exact` document still cannot bind: `PLAY0268` reports that exact numeric mode is not admitted by any supported executable model (ESM) version yet, and unmarked documents keep their existing numeric behavior.

These are syntax diagnostics. A valid system, operation or operation specification still cannot bind: `PLAY0268` reports that these constructs are not admitted by any supported executable model (ESM) version yet. [Operations](operations.md) do not trigger event destination or payload-identity diagnostics. Attached file/inline handlers require unconditional `produces` and a resolved nonempty language-tagged body; otherwise `PLAY0800` remains. Pending command handlers with unconditional productions bind in ESM v23 with `PLAY0695`; production-less and conditional forms report `PLAY0696` and `PLAY0697`. Diagnostic repairs for `PLAY0471` and `PLAY0479` are unchanged.

### Timeline order

| Code | Severity | Reported when |
| --- | --- | --- |
| `PLAY0516` | Information | <a id="play0516"></a>A projection, reducer rule or named reaction trigger uses an event from a later slice, or a command/reaction `reads` a read model built by a later slice (builder preferred over declaring slice). Reported once per consumer slice and event or read model at its first reference. Reads whose builder's projections or reducers for the read model being read consume any event produced inside the reader's child at the reader/builder's lowest common container are excluded, including from cycle grouping. Projections with a matching variant count, including their shared blocks and variant transitions; unrelated projections and reducers in the same slice do not. Produced events include declarations and command/reaction `produces` targets, including imported events. A producer in the consumer's own sub-feature cannot be fixed by reordering. This does not fail `--warnaserror`. |
| `PLAY0517` | Information | <a id="play0517"></a>A sibling group depends on each other's events or non-feedback read models, so reordering cannot make every dependency flow left to right. Reported once per mutually dependent group, at its earliest backward reference, instead of individual `PLAY0516` findings within that group. This does not fail `--warnaserror`. |

See [Timeline diagnostics](imports.md#timeline-diagnostics) for the ordering root, grouping rules, checked references and repair conditions for C#/MCP, the TypeScript compiler, Monaco and VS Code. `PLAY0516` offers verified moves, explicit pins before a retained glob, or a complete ordered import list where safe; `PLAY0517` and own-sub-feature findings have no repair. These findings and repairs do not change executable behavior.

### Declared dependencies

| Code | Severity | Reported when |
| --- | --- | --- |
| `PLAY0552` | Warning | <a id="play0552"></a>An opted-in container has uncovered counted references into a producer module. One finding per container and producer module, at the container header, with source evidence. If the producers' shared container is an invalid ancestor target, the finding lists their outermost covering-eligible features instead. |
| `PLAY0553` | Information | <a id="play0553"></a>A valid declaration has no counted explicit reference, including provisional ambiguous coverage. Reported at the declaration. |
| `PLAY0556` | Information | <a id="play0556"></a>Two containers declare each other. Reported on each declaring line. |
| `PLAY0554` | Warning | <a id="play0554"></a>A `depends on` target is self, an ancestor, a descendant, or does not resolve to a module or feature. |
| `PLAY0555` | Warning | <a id="play0555"></a>The same target is declared again on a container, in one file or across files. Resolved aliases count as repeats; unresolved targets compare by text. The first is kept. |

An ambiguous target uses `PLAY0198`, naming the equally near candidates. See [Declared dependencies](slices.md#declared-dependencies) for the sibling and qualified-name rules. Malformed statements are parse errors (`PLAY0022` in a module, `PLAY0024` in a feature).

### Event sources and command streams

| Code | Condition |
| --- | --- |
| `PLAY0503` | Invalid or duplicate source/stream declaration, including non-scalar types or invalid composite part declarations |
| `PLAY0504` | Missing or ambiguous source-owned stream, invalid scalar/composite key mapping or literal formatting, or known incompatible command identifier, production destination or key type |
| `PLAY0505` | Both the route and qualified value-property interpretations are viable; neither is selected |
| `PLAY0506` | Known scalar or composite part type needs an unsupported portable formatter; bare `Int` is not supported |
| `PLAY0507` | Redundant rename-only stored-name pin |
| `PLAY0547` | Invalid, empty, duplicated, conflicting or misplaced specification route/part block |
| `PLAY0548` | Specification command occurrence declares routing metadata |
| `PLAY0549` | Unresolved specification route or missing, unknown, duplicated, mismatched-shape, nonliteral, incompatible or unformattable stream id/part |
| `PLAY0550` | Missing or incompatible routed source identity, or ambiguous producer fallback without a source identifier |
| `PLAY0551` | Expected route contradicts its sole producer, the command under test |

Valid [source/stream authoring](event-sources.md) selects ESM v8. Executable mappings use direct required, non-collection, non-generated command properties or literals; property paths still fail with `PLAY0268`. Attached file/inline handlers with unconditional productions and resolved nonempty language-tagged bodies select ESM v23 without `PLAY0695`; other attached forms retain `PLAY0800`. Pending command handlers with unconditional productions select ESM v23 (`PLAY0695`); no productions and conditional productions are binding errors `PLAY0696` and `PLAY0697`. Editors and MCP preserve original source evidence; unknown imported type shapes are not guessed. There is no new routing or source-pin quick fix. Existing `PLAY0470`/`PLAY0478` repairs still refuse when executable before/after routing proof is unavailable.

### Negated claim targets

| Code | Severity | Reported when |
| --- | --- | --- |
| `PLAY0546` | Warning | <a id="play0546"></a>Semantic binding applies a policy with a claim under `not`, directly or through grouping, whose target is an optional path, a command's `subject` without an identifier, or a non-string type. An undecidable target evaluates to unknown even under negation; a final unknown policy result denies. Reported at the authorization reference against that command's properties or query argument. The TypeScript syntax compiler does not perform this semantic check. |

See [Policies](policies.md#portable-evaluation) for three-valued evaluation and the distinction between a missing caller claim and a missing comparison target.

### Guarded interaction alternatives

| Code | Severity | Reported when |
| --- | --- | --- |
| `PLAY0560` | Error | <a id="play0560"></a>Alternatives occur on a trigger other than click, double click, select or change. Submit and non-item triggers have no structured subject in this version. |
| `PLAY0561` | Error | <a id="play0561"></a>A binding mixes alternatives with plain actions or an opaque `where` guard. |
| `PLAY0562` | Error | <a id="play0562"></a>A `when` or `otherwise` branch has no actions. |
| `PLAY0563` | Error | <a id="play0563"></a>An interaction uses the labeled-action one-line `when … execute …` spelling. C# offers a typed block-form repair. |
| `PLAY0564` | Warning / Information | <a id="play0564"></a>Opaque `where` on click, double click or select is deprecated. A strict item condition warns and has a C# typed repair; other text is Information without a repair. Other triggers are unchanged. |

Both compilers check these forms. Repairs require individual review (`CanFixAll: false`) and refuse trailing-comment relocation or comment loss. Conditions reuse PLAY0344–PLAY0348; fallback ordering uses PLAY0343 and missing alternatives uses PLAY0342. See [Interactions](interactions.md#choose-an-action-list-by-item-state). Interactions still report PLAY0269 at ESM binding; syntax support is not runtime admission.

## Navigation outlets

An item's optional `screen` requires an explicit feature-qualified `target`, even on a grouping parent. Repeated, missing, quoted or dotted screen operands are `PLAY0741`.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1168` | Error | <a id="play1168"></a>The exact target feature has no executable screen with the selected name. Free screens must have been adopted there by their owning slice; descendant-feature screens do not qualify. |
| `PLAY1169` | Error | <a id="play1169"></a>More than one executable screen in the exact target feature has the selected name. |
| `PLAY1170` | Error | <a id="play1170"></a>The selected screen declares `fits` without `page`. A screen with no `fits`, or including `page` among several placements, is page-capable. |

Explicit destinations never silently select a different screen. Omitting `screen` retains the consumer's fallback; see [Navigation](navigation.md#choose-a-features-landing-screen). Both compilers validate screen destinations in module, feature and screen outlets, including free screens. The TypeScript compiler does not validate layout or template defaults, whose bodies remain opaque. Both skip screen resolution for a target outside the declaring module; C# reports `PLAY0750` instead.

The items of a navigation outlet - `outlet <name> of navigation` on a layout or template, and `outlet <name> inherits|extends|overrides` on a module, feature or screen. See [Navigation](navigation.md). The reference checks run in the C# compiler; the TypeScript compiler parses a module's, feature's or screen's items and reports their form. The canonical corpus pins `PLAY0744`, `PLAY0748`, `PLAY0749` and `PLAY0905` as rejection vectors beside the `screen-shell-navigation-positive` shell, and a stale or breaking MCP edit meets the same codes (see [Author the application shell](mcp/authoring-tools.md#author-the-application-shell)).

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0741` | Error | <a id="play0741"></a>A navigation item is not a well formed `item <id> title "…" [icon X] [target Module[.Feature] [screen Screen]] [slot name]`: no or an unquoted title, an unknown or repeated part, or text under an item that is not a sub-item. |
| `PLAY0743` | Error | <a id="play0743"></a>A `logo` line is not `logo image "…" title "…"`. |
| `PLAY1230` | Warning | <a id="play1230"></a>A navigation logo uses an unserved URL form, an unsafe `/assets/` path or an unsupported image extension. Use a [model asset path](navigation.md) or a `data:` URI. Both compilers report this warning. |
| `PLAY0744` | Error | <a id="play0744"></a>A `logo` is declared below the layout - in a template, module, feature or screen outlet - or a layout declares a second logo. The logo belongs to the application. |
| `PLAY0748` | Error | <a id="play0748"></a>An item has neither a target nor sub-items, or targets a module or feature the document does not declare. Mirrors Scene `navTargetMissing`. |
| `PLAY0749` | Error | <a id="play0749"></a>An item's `slot` is declared by no layout. An item without a slot renders into the layout's primary content slot. Mirrors Scene `navSlotUnknown`. |
| `PLAY0750` | Error | <a id="play0750"></a>A module's own item targets another module. Mirrors Scene `navTargetOutOfScope`. |
| `PLAY0751` | Warning | <a id="play0751"></a>An item targets a module that has no feature to go to. Mirrors Scene `navModuleWithoutFeatures`. |
| `PLAY0752` | Warning | <a id="play0752"></a>An outlet that `overrides` the inherited items declares none of its own, so the outlet is empty there. |

## Slots

Screenplay 6 calls every region content is placed in a slot; see [Slot roles](templates.md#slot-roles). The Screenplay 5 forms that wrote a slot as `outlet` are errors, with no deprecation period. Each message names the replacement and the migration that rewrites the model: `screenplay migrate --from 5 --to 6` (the `slots-and-outlets` step). The TypeScript compiler reports the component and navigation forms; layouts, templates and contributions are opaque to it, so the C# compiler reports the other two.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0890` | Error | <a id="play0890"></a>A component declares `outlet <name>`. Write `slot <name>`. |
| `PLAY0891` | Error | <a id="play0891"></a>A navigation contribution declares `destination outlet <name>`. Write `destination slot <name>`. |
| `PLAY0892` | Error | <a id="play0892"></a>A `navigate to` declares `outlet <name>`. Write `slot <name>`. |
| `PLAY0893` | Error | <a id="play0893"></a>A layout, screen template or dialog template declares `outlet <name>` with no kind. Write `slot <name>`; an item list is `outlet <name> of <kind>`. |

## Outlets

An outlet is a named list of items a layout or template offers, and a lower level changes; see [Outlets](outlets.md). The Screenplay 5 forms it replaces are errors, with no deprecation period, and each message names the migration `screenplay migrate --from 5 --to 6` (the `slots-and-outlets` step). Layouts, templates and contributions are opaque to the TypeScript compiler, so it reports `PLAY0894` (module regions), `PLAY0896`, `PLAY0897`, `PLAY0898` and `PLAY0904`; the C# compiler reports every code.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0894` | Error | <a id="play0894"></a>A layout or module declares `navigation topbar|sidebar`. Write `outlet <name> of navigation` on the layout and `outlet <name> inherits|extends|overrides` on the module. |
| `PLAY0895` | Error | <a id="play0895"></a>A slot declares `contributes <Point>`. Write `outlet <Point> of navigation in <slot>`. |
| `PLAY0896` | Error | <a id="play0896"></a>A feature or module declares `toolbar <name>`. Write `outlet <name> extends`. |
| `PLAY0897` | Error | <a id="play0897"></a>An `outlet` line is malformed or misplaced: an unknown kind, a kind below a layout or template, a mode on a layout or template, or items under `inherits`. |
| `PLAY0898` | Error | <a id="play0898"></a>A line in an outlet or contribution is not an item form, or an item form is malformed - for example a `filter` whose binding is not `sets <Query>.<param>`, or a second `before`/`after`. |
| `PLAY0899` | Error | <a id="play0899"></a>A `hide`, `before` or `after` names an item the inherited outlet does not have. |
| `PLAY0900` | Error | <a id="play0900"></a>An item is of the wrong kind for its outlet - a `tab` in an actions outlet, a `button` in a navigation outlet. |
| `PLAY0901` | Error | <a id="play0901"></a>A `filter` sets a parameter the query does not have. |
| `PLAY0902` | Error | <a id="play0902"></a>A `stat` reads its value from a query that returns a list; a stat reads a field of a single-result query. |
| `PLAY0903` | Error | <a id="play0903"></a>A `contribute to`, or a lower level's `outlet <name> inherits|extends|overrides`, names an outlet no layout or template declares. A document that uses a blueprint is exempt, since the blueprint's templates may declare it. |
| `PLAY0904` | Error | <a id="play0904"></a>A layout, template, module, feature or screen declares or changes the same outlet twice. |
| `PLAY0905` | Error | <a id="play0905"></a>Two items of one outlet share an id, or an extending level's item repeats the id of an inherited one. |

## Placement, hooks and bindings

Where a slice's screen fits, how a hook opens its slice and what a screen's elements are bound to; see [Screens](screens.md#placement), [Outlets](outlets.md#hooks) and [Forms](forms.md#pickers). Both compilers read the forms on screens and buttons and report `PLAY0906` and the malformed `show` of `PLAY0914`; forms, and every check of what a line names, are the C# compiler's.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0906` | Error | <a id="play0906"></a>A screen's `fits` line is malformed: it names a place other than `dialog`, `drawer`, `pane`, `panel` or `page`, names one twice, the screen has two `fits` lines, or it writes a template's `fits slot <name>`. |
| `PLAY0907` | Error | <a id="play0907"></a>A hook `runs` a slice whose command has an input nothing supplies without a form. An identifier comes from the item or screen the hook acts on; any other input needs the slice's screen. |
| `PLAY0908` | Error | <a id="play0908"></a>A hook links a State Change slice that has no screen and cannot run: an input needs a form, or the hook names a place to open it (`opens …`). A hook that names no place runs a screenless slice whose inputs resolve. |
| `PLAY0909` | Error | <a id="play0909"></a>A hook `opens in slot` a slot the template offering its outlet - or the template of the screen it is on - does not declare. |
| `PLAY0910` | Error | <a id="play0910"></a>A hook `opens in slot` a slot the screen it is on already fills. |
| `PLAY0911` | Error | <a id="play0911"></a>A hook `opens in slot` a slot whose role (`page`, `pane`, `panel`) the slice's screen does not list in its `fits`. A screen without `fits` fits every role. |
| `PLAY0912` | Warning | <a id="play0912"></a>A component on a screen that shows data - a State View slice's screen, or one with a `data` line, a table or a summary - is bound to nothing and given no value, so all it can show is sample text. A form's screen without data and a component a slot shows the selection of are not checked. Bind it with `context` or `property <path> from <binding>`, or give it static text with `property <path> = "..."`. |
| `PLAY0913` | Error | <a id="play0913"></a>Invalid choice: a malformed form-field `choose from query` line, a query that returns one result, or a missing show field. For a toolbar choice it also means the rows have no unique key of the input's concept or the query needs a caller-supplied parameter. An unknown query is `PLAY0196`. The TypeScript compiler checks choice syntax and command inputs but not query compatibility. |
| `PLAY0914` | Error | <a id="play0914"></a>A `show <Screen> by <param> from <element>.selection` line is malformed, stands outside a template slot, names a screen the document does not declare or an element the screen does not have, or keys the shown screen by a parameter its data is not keyed by. |
| `PLAY0915` | Error | <a id="play0915"></a>A button or toolbar item's `enabled when` reads `item`, but it acts `for screen`, so there is no item to read. |
| `PLAY1265` | Warning | <a id="play1265"></a>Navigation supplies parameters, but none names a known address key of the destination screen. Use the destination's data key as the parameter name. |
| `PLAY1266` | Warning | <a id="play1266"></a>The selected table row has no property with the name that keys the shown screen. Add that property to the row type or key the shown screen by a property the row has. |
| `PLAY1267` | Warning | <a id="play1267"></a>A screen data or form population lookup names neither a query argument nor the property the read model declares as its `key`. A read model without a single declared `key` is not checked. Use a `by` or `filter` parameter of the query, or the read-model key property. |

## Sinks

Named sinks for read models and graphs; see [Sinks](sinks.md). Both compilers report every code in this section.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0931` | Error | <a id="play0931"></a>A `sink <Name> for readmodels` or `sink <Name> for graphs` declaration is malformed or has lines under it, or a `sink` line in a graph is not `sink <Name>`. |
| `PLAY0932` | Error | <a id="play0932"></a>Two sinks share a name. Sink names are unique application-wide, compared ignoring case, so `Reporting` and `reporting` collide. |
| `PLAY0933` | Error | <a id="play0933"></a>A graph names a sink the application does not declare. A read model never reports it: its `sink <Name>` line is the directive only when `<Name>` is a declared sink, matched exactly, and otherwise stays a property named `sink`. |
| `PLAY0934` | Error | <a id="play0934"></a>A read model names a sink declared `for graphs`, or a graph names a sink declared `for readmodels`. |
| `PLAY0935` | Error | <a id="play0935"></a>A `passive` read model names a sink. A passive read model is never materialized, so it has no sink; remove one of the two lines. |
| `PLAY0936` | Error | <a id="play0936"></a>A read model or graph names two different sinks. It is stored in one sink. |
| `PLAY0937` | Warning | <a id="play0937"></a>A read model or graph repeats the same `sink` line. Keep one. |
| `PLAY0938` | Warning | <a id="play0938"></a>No read model or graph names a declared sink. Remove the declaration or add `sink <Name>` to what it should store. |
| `PLAY0939` | Warning | <a id="play0939"></a>A read model's `sink <Type>` line stays a property named `sink`, but its type differs only in case from a declared sink. Write the sink's exact name to store the read model there, or `@sink <Type>` to keep the property. |

## External services

A sink can store read models in an external HTTP or gRPC service; see [External services as sinks](sinks.md#store-read-models-in-an-external-service). Both compilers report every code in this section.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1277` | Error | <a id="play1277"></a>A `service` declaration, one of its lines or one of its operations is malformed for its protocol: a header that is not `service <Name> http\|grpc`, a line other than `allow writes`, `managed identity` and `operation`, a second or empty `managed identity`, a `body <property> secret` on an operation that says `body none` or adds a property twice, an HTTP route without `{key}`, a `read` that is not a `GET`, a `remove` that is not `DELETE` or `POST`, an `upsert` that is a `GET` or `DELETE`, a gRPC operation of any role, `upsert` included, without `key <field>`, or an idempotency line on a `read` operation or stated twice. |
| `PLAY1278` | Error | <a id="play1278"></a>Two services share a name, or a service declares two operations with the same name. Service names are unique application-wide and operation names are unique within their service, compared ignoring case. |
| `PLAY1279` | Error | <a id="play1279"></a>The `external` block of a sink is malformed, or leaves out the `upsert` operation or the `read` operation. `replay allowed` / `replay none` is optional. The external service is the storage, so previous state is read back from it. |
| `PLAY1280` | Error | <a id="play1280"></a>A sink names an external service the application does not declare. |
| `PLAY1281` | Error | <a id="play1281"></a>A sink names an operation its external service does not declare. |
| `PLAY1282` | Error | <a id="play1282"></a>A sink uses an operation for a role it does not play, such as a `read` operation named as `upsert`. |
| `PLAY1283` | Error | <a id="play1283"></a>A sink writes to an external service that does not say `allow writes`. |
| `PLAY1284` | Error | <a id="play1284"></a>A sink declared `for graphs` names an external service. Only read models can be stored externally. |
| `PLAY1285` | Error | <a id="play1285"></a>A read model stored in an external service has a property typed with a concept marked `pii` or `secret`, directly or through a type. Compliance-bearing read models are refused. |
| `PLAY1286` | Error | <a id="play1286"></a>A projection removes instances of a read model whose external sink names no `remove` operation. Add `remove <Operation>` to the sink or stop removing. |
| `PLAY1287` | Information | <a id="play1287"></a>A capture polls an external service that a sink also writes, so a change can return as an event. The stored state is compared before every write and a causation chain that repeats the same service and key parks the partition. |
| `PLAY1288` | Warning | <a id="play1288"></a>An external service is declared but no sink names it and no capture polls it. |
| `PLAY1290` | Error | <a id="play1290"></a>An `upsert` or `remove` operation of a gRPC service does not say `idempotent` or `not idempotent`. gRPC has no verb to derive it from, so the author states it. An HTTP operation never has to. See [Idempotent operations and replay](sinks.md#idempotent-operations-and-replay). |
| `PLAY1291` | Error | <a id="play1291"></a>A sink says `replay allowed` over a write operation that is not idempotent, by its statement or by its `POST` or `PATCH` verb. Mark the operation `idempotent` when the service honors the idempotency key, or say `replay none`. A sink can only narrow what its operations allow. |
| `PLAY1292` | Information | <a id="play1292"></a>A sink states no `replay` and uses a write operation that is not idempotent, so its observer is not replayable. State `replay none` to accept that, or mark the operation `idempotent`. |
| `PLAY1293` | Error | <a id="play1293"></a>The header value or the route of an external service operation reads the Chronicle server's environment with `{env:NAME}`. That form is retired. Use a fixed value in the model, or a stored secret (`header <Name> secret "<name>"`, `body <property> secret "<name>"`); a secret that differs per resource can hold `{key}` in its name. |
| `PLAY1294` | Error | <a id="play1294"></a>The name of a stored secret an operation uses is empty or has characters a secret name cannot hold. A name holds letters, digits and `.`, `_`, `-` or `/`, and `{key}`. |
| `PLAY1295` | Error | <a id="play1295"></a>The name of a stored secret misuses the `{key}` placeholder: another placeholder, an unbalanced brace or more than one `{key}`. |
| `PLAY1296` | Error | <a id="play1296"></a>The `response` setting of a `source api` capture is not a dot-separated path, or is stated more than once. |
| `PLAY1297` | Error | <a id="play1297"></a>The `paging` setting of a `source api` capture is not `url <path>`, `token <path> as <parameter>` or `link`, or is stated more than once. A token needs the query parameter it is sent as. |
| `PLAY1298` | Error | <a id="play1298"></a>The `pages` setting of a `source api` capture is not a whole number of one or more, or is stated more than once. |
| `PLAY1299` | Error | <a id="play1299"></a>A `response`, `paging` or `pages` setting is used on a capture source that is not an HTTP API: another source kind, or an `api` that names a gRPC service. |
| `PLAY1300` | Warning | <a id="play1300"></a>A `source api` capture limits `pages` but states no `paging`, so there is no next page to limit. |

## Storylines

A `storyline` names an ordered path through the model. See [Storylines](storylines.md).

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0940` | Error | <a id="play0940"></a>A `storyline` declaration is not `storyline <Name> ["<title>"]`. |
| `PLAY0941` | Error | <a id="play0941"></a>A line in a storyline is not `<kind> <reference> ["<note>"]` with kind `module`, `feature`, `slice`, `command`, `event`, `readmodel`, `query`, `screen` or `reaction`, nor `description "<text>"`; or a step has a line nested under it. |
| `PLAY0942` | Warning | <a id="play0942"></a>A storyline step names an element that no declaration of that kind matches. The storyline still compiles; remove the step or point it at the element that replaced it. An ambiguous step reports `PLAY0198` instead: qualify it. |
| `PLAY0943` | Error | <a id="play0943"></a>Two `storyline` declarations carry the same name. |

## Agents

An `agents` block is an explicit operation allowlist, not an authorization grant. See [Agents](agents.md). The [platform preset](platform.md) checks the token kind without adding exposure.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0964` | Error | <a id="play0964"></a>The agents block, operation reference or field is malformed or unsupported. Write a root `agents` block, `query <reference>` or `command <reference>`, and literal quoted descriptions. Fields cannot have children. |
| `PLAY0965` | Error | <a id="play0965"></a>The composed application declares more than one agents block, including across imported files. Keep one. |
| `PLAY0966` | Error | <a id="play0966"></a>No query or command of the declared kind matches the exposed reference. |
| `PLAY0967` | Error | <a id="play0967"></a>More than one operation of the declared kind matches the reference. Qualify it with its module, feature and slice. |
| `PLAY0968` | Error | <a id="play0968"></a>The same operation is exposed more than once, including through different short and qualified references. |
| `PLAY0969` | Error | <a id="play0969"></a>An exposed operation has no nonempty literal description. Add `description "<text>"`. |
| `PLAY0970` | Error | <a id="play0970"></a>An exposed operation is missing its scope, repeats it or uses an unsupported scope. Declare exactly one `scope read` or `scope write` on each entry. |
| `PLAY0971` | Error | <a id="play0971"></a>An exposed command does not require `scope write`. Commands cannot use `scope read`. |
| `PLAY0972` | Error | <a id="play0972"></a>The agents block is missing its token declaration or repeats it. Declare exactly one `tokens personal`. |
| `PLAY0973` | Error | <a id="play0973"></a>An unsupported token kind is declared. Only `tokens personal` is supported; `tokens oauth` is refused. |
| `PLAY0974` | Error | <a id="play0974"></a>An `agents` block or exposed operation declares approval. Use the operation-level `approve by` command clause for syntax-only authoring; token scope and model authorization still govern the call. |
| `PLAY0975` | Error | <a id="play0975"></a>The agents block declares a global scope. Move the scope to each exposed operation. |
| `PLAY0976` | Information | <a id="play0976"></a>The block leaves queries or commands unexposed. The diagnostic reports an aggregate count and up to ten names; unlisted operations remain unavailable to agents. |
| `PLAY0977` | Warning | <a id="play0977"></a>The agents block explicitly exposes no operations. An empty block with `tokens personal` is valid. |
| `PLAY0978` | Warning | <a id="play0978"></a>Reserved for model comparison reporting a newly exposed agent operation; not emitted by compilation. |
| `PLAY0979` | Warning | <a id="play0979"></a>Reserved for model comparison reporting a loosened agent token requirement; not emitted by compilation. |
| `PLAY0980` | Warning | <a id="play0980"></a>An exposed operation has no effective module, feature or operation authorization gate. Any token holder satisfying the scope can call it. Add an appropriate `authorize` clause. |
| `PLAY0981` | Error | <a id="play0981"></a>An exposed query is scoped to `global`. Global queries cannot be exposed to agents. |
| `PLAY0982` | Retired | <a id="play0982"></a>No longer reported. ESM v79 gives performed and graph queries operation identities, so an agent allowlist can expose them. The number stays reserved forever. |
| `PLAY1167` | Warning | <a id="play1167"></a>An otherwise valid agents block exposes more than 20 distinct resolved queries and commands. Expose at most 20 focused operations to keep agent tool selection effective. The warning is attached to the block after imported references are resolved; it does not change compilation success, authorization or exported capabilities. Named text arguments `count` and `recommendedMaximum` give the decimal counts. |
| `PLAY1260` | Error | <a id="play1260"></a>The `platform` declaration is malformed, has an indented body or repeats across the application. Write `platform standard` at most once at the application root, with no body. |
| `PLAY1261` | Error | <a id="play1261"></a>`platform standard` requires a separate, explicitly authored `agents` block with `tokens personal`. The preset never adds agent exposure. |
| `PLAY1262` | Error | <a id="play1262"></a>`platform standard-oauth` is reserved but refused until OAuth agent tokens are supported. Use `platform standard` with personal tokens instead. |

## Ability diagnostics

Abilities declared on a `system`, see [Systems and abilities](systems.md). `PLAY0495` also covers a malformed ability, an outcome with a payload, an empty `returns` block, an identifier or generated input and a repeated `answers later`.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0983` | Error | <a id="play0983"></a>A system declares two abilities whose names are equal ignoring case. |
| `PLAY0984` | Error | <a id="play0984"></a>An ability's effect class is not `safe`, `idempotent` or `once`. |
| `PLAY0985` | Error | <a id="play0985"></a>An ability outcome is named `next`, `refused`, `failed`, `returned` or `expired`, which are reserved outlets. |
| `PLAY0986` | Error | <a id="play0986"></a>An ability input or returned field names a type that is not declared. |
| `PLAY1001` | Error | <a id="play1001"></a>An invocation names a system or ability that is not declared. |
| `PLAY1002` | Error | <a id="play1002"></a>An invocation branch or workflow outlet names an outcome the ability does not declare. |
| `PLAY1003` | Error | <a id="play1003"></a>An invocation leaves a declared ability input unmapped. |
| `PLAY1004` | Error | <a id="play1004"></a>An invocation maps an input the ability does not declare, or maps one twice. |
| `PLAY1005` | Error | <a id="play1005"></a>An invocation maps an input from a source whose type is incompatible. |
| `PLAY1006` | Error | <a id="play1006"></a>An invocation declares two branches or outlets for the same selector. |
| `PLAY1007` | Error | <a id="play1007"></a>An outlet or branch can never be taken, such as `expired` on an ability that does not answer later. |
| `PLAY1008` | Error | <a id="play1008"></a>`$result`, `$outcome` or `$failure` is read where no matching branch is in scope. |
| `PLAY1009` | Error | <a id="play1009"></a>A workflow reads a node's returned value through a path not guaranteed to have passed that node. |
| `PLAY1010` | Error | <a id="play1010"></a>An `answers later` ability is invoked from a reaction, which has no place to wait. |
| `PLAY1011` | Error | <a id="play1011"></a>An `answers later` ability is invoked from a state machine, which has no data to hold the answer. |
| `PLAY1012` | Error | <a id="play1012"></a>An approval's `via` ability does not answer later with `approved` and `rejected` outcomes. |
| `PLAY1013` | Error | <a id="play1013"></a>A `compute` node is malformed: it has no returns, no body, or an invalid outlet set. |
| `PLAY1014` | Error | <a id="play1014"></a>A reaction trigger combines `invokes` with an attached body. |
| `PLAY1015` | Warning | <a id="play1015"></a>A `once` ability is invoked with `attempts` greater than one. |
| `PLAY1016` | Error | <a id="play1016"></a>Result branches are not allowed on this invocation. |
| `PLAY1017` | Error | <a id="play1017"></a>A `given <System>.<Ability> returns`, `answers` or `fails` step names an ability, outcome or returned field the system does not declare. |

## System configuration diagnostics

Secrets and the settings a `system` maps, see [Environments](environments.md#system-settings-and-named-secrets). A malformed `extension`, `setting` or `activation` line is `PLAY0495`.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0990` | Error | <a id="play0990"></a>A `secret` declaration is not `secret <Name>` with an optional description, or is not at the top level. |
| `PLAY0991` | Error | <a id="play0991"></a>Two `secret` declarations have names that are equal ignoring case. |
| `PLAY0992` | Error | <a id="play0992"></a>A system setting maps `from secret` a name that no `secret` declaration provides. |
| `PLAY0993` | Error | <a id="play0993"></a>A declared `secret` is not mapped by any system setting. |
| `PLAY0994` | Error | <a id="play0994"></a>A system maps the same setting more than once for production, or more than once for the same rehearsal. |
| `PLAY0995` | Error | <a id="play0995"></a>A system maps a setting that its extension's contract does not declare. Reported when the model is bound against the extension's [contract](extension-contracts.md). |
| `PLAY0996` | Error | <a id="play0996"></a>A system gives a literal value to a setting its extension's contract declares secret. Reported when the model is bound against the extension's [contract](extension-contracts.md). |
| `PLAY0997` | Error | <a id="play0997"></a>A system maps a secret to a setting its extension's contract declares public, which could reach the browser. Reported when the model is bound against the extension's [contract](extension-contracts.md). |

## Extension contracts and the lock

An extension package's `contract.play`, the `extension` line of a system and `screenplay.lock`, see [Extension contracts](extension-contracts.md).

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0998` | Error | <a id="play0998"></a>A contract file is malformed: it has an unknown line, a wrong shape, no `extension` declaration or more than one. |
| `PLAY0999` | Error | <a id="play0999"></a>A contract does not declare its `display name`, `description` or `icon`. |
| `PLAY1100` | Error | <a id="play1100"></a>A component declares a `kind` other than `react`, `mount` or `screenplay`. |
| `PLAY1101` | Error | <a id="play1101"></a>A component or `requires platform` line names a platform other than `web`, `ios`, `android` or `desktop`. |
| `PLAY1102` | Error | <a id="play1102"></a>A component with a frontend declares no `placeholder`. |
| `PLAY1103` | Error | <a id="play1103"></a>A contract setting is declared both `public` and `secret`. |
| `PLAY1104` | Error | <a id="play1104"></a>A component `invokes` an ability the contract does not declare. |
| `PLAY1105` | Error | <a id="play1105"></a>A contract declares two abilities, triggers, components or settings with the same name. |
| `PLAY1106` | Error | <a id="play1106"></a>A system names an `extension` and also declares abilities; the contract is the only source of its abilities. |
| `PLAY1107` | Error | <a id="play1107"></a>A system's `extension` reference has no entry in `screenplay.lock`. A warning in editors, which restore it. |
| `PLAY1108` | Error | <a id="play1108"></a>A locked extension's contract is not in the local cache or the vendored `extensions` folder yet, or restore could not fetch it. A warning ("extension not restored") in editors. |
| `PLAY1109` | Error | <a id="play1109"></a>A cached contract does not match the contract hash the lock pins. |
| `PLAY1110` | Error | <a id="play1110"></a>A lock entry was written for a different version range than the model now asks for. A warning in editors. |
| `PLAY1111` | Error | <a id="play1111"></a>`screenplay.lock` is malformed. |
| `PLAY1112` | Error | <a id="play1112"></a>A system uses a trigger its extension's contract does not offer, reported at each use. |
| `PLAY1113` | Error | <a id="play1113"></a>A component placeholder is not static HTML: it has script, an inline handler or an external reference. |
| `PLAY1114` | Error | <a id="play1114"></a>A screen places `<System>.<Component>`, but the extension's contract declares no component of that name. |
| `PLAY1115` | Error | <a id="play1115"></a>A screen gives an extension component a `property` its contract does not declare. |
| `PLAY1116` | Error | <a id="play1116"></a>An `on` line of an extension component names a signal its contract does not `raise`. |
| `PLAY1117` | Error | <a id="play1117"></a>A binding reads `signal.<value>` where the handled signal does not carry that value, or where the interaction handles no signal. |
| `PLAY1118` | Warning | <a id="play1118"></a>An extension component does not support a platform a `ui profile` targets. |
| `PLAY1119` | Error | <a id="play1119"></a>A `provide` line is not `provide <name> <Type> [optional] from <source>`. |
| `PLAY1120` | Error | <a id="play1120"></a>A `provide` source is not `query`, `host`, a literal, an expression over `$context` values, a `file` reference or an inline code block. |
| `PLAY1121` | Error | <a id="play1121"></a>A `provide` has neither `from <source>` nor a `file` reference or inline code block beneath it. |
| `PLAY1122` | Error | <a id="play1122"></a>A `provide` that states `from <source>` also has a body beneath it. |
| `PLAY1123` | Error | <a id="play1123"></a>The same value is provided twice at one level (application, module, feature or slice). |
| `PLAY1124` | Error | <a id="play1124"></a>A `provide` redeclares a built-in `$context` name, which no level may change. |
| `PLAY1125` | Error | <a id="play1125"></a>A `provide` overrides a value declared higher up with a different type; an override keeps the type. |
| `PLAY1126` | Error | <a id="play1126"></a>A `provide ... from query` names a query that is not declared, or is declared more than once. |
| `PLAY1127` | Error | <a id="play1127"></a>A `provide ... from query` names an observable query; a value is resolved once per request. |
| `PLAY1128` | Error | <a id="play1128"></a>The type of a `provide ... from query` differs from what the query returns, or the query key is missing or surplus. |
| `PLAY1129` | Error | <a id="play1129"></a>Provided values read each other in a cycle. |
| `PLAY1130` | Error | <a id="play1130"></a>An `audience` declaration is not `audience <Name>`, or its body holds a line other than `description`. |
| `PLAY1131` | Error | <a id="play1131"></a>An `availability` declaration is not `availability <Name>`, or its body holds a line other than `description`, `for`, `when` or `with`. |
| `PLAY1132` | Error | <a id="play1132"></a>An `available` gate is not `available for <audiences>`, `available when <condition>` or `available with <Availability>`, or its operand is missing or is not a PascalCase name. `available for` accepts `not <Audience>` for an audience. |
| `PLAY1133` | Error | <a id="play1133"></a>The same audience is declared more than once. |
| `PLAY1134` | Error | <a id="play1134"></a>The same availability is declared more than once. |
| `PLAY1135` | Warning | <a id="play1135"></a>An `available for` gate, an `availability` or a persona names an audience that is not declared. Nothing grants it, so the gate stays closed. |
| `PLAY1136` | Warning | <a id="play1136"></a>An `available with` gate or an `availability` names an availability that is not declared. The gate stays closed. |
| `PLAY1137` | Error | <a id="play1137"></a>Availabilities build on each other with `with` in a cycle. |
| `PLAY1138` | Warning | <a id="play1138"></a>An `available when` condition reads a `$context` value that nothing provides at that place. An undecided gate stays closed. |
| `PLAY1139` | Warning | <a id="play1139"></a>A screen action, form or reaction `invokes` a command whose audiences can be off while the invoker's are on, so the invocation can be refused as not available. `when` conditions and gates containing `not` are opaque and skipped; a reaction is never gated. |
| `PLAY1140` | Error | <a id="play1140"></a>An `available for` or `available with` line holds a token that is not a name, `and`, `or` or a parenthesis. |
| `PLAY1141` | Error | <a id="play1141"></a>A parenthesis in an `available for` or `available with` line is never closed. |
| `PLAY1171` | Error | <a id="play1171"></a>A `not` in an `available` line negates something other than one audience name: a parenthesised group, another `not`, nothing, or an availability in `available with`. |
| `PLAY1172` | Warning | <a id="play1172"></a>An `available` gate on a screen `action` or `data` element can be on while the command or query it binds is not available. A gate on an element can only narrow what its bound part allows, so the element is still hidden when the part is closed; narrow the gate or remove it. |
| `PLAY1148` | Error | <a id="play1148"></a>An event tag expectation is misplaced, repeated, mixed or not a literal: `tag <value>` and `no tags` are written only under a `then` event, `no tags` cannot be repeated or combined with `tag`, the value is an identifier or a string, and the line takes no children. |

## Screen visuals and slice placements

Sketches, HTML mockups and images a screen carries, see [Screens](screens.md#sketches-mockups-and-images), and the linked copies a slice shows, see [Slices](slices.md#show-an-element-in-more-than-one-slice). Both compilers report `PLAY0950`, `PLAY0951` and `PLAY0953` to `PLAY0955`. `PLAY0952` needs the files beside the model, so it is reported where a model root is opened: the MCP server, `open-workspace` and the tools built on them.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0950` | Error | <a id="play0950"></a>A screen's `sketch`, `mockup` or `image` line names no file. Write the path after the keyword, relative to the model root. |
| `PLAY0951` | Warning | <a id="play0951"></a>A screen's `image` is not a PNG, JPG, GIF, SVG or WebP file, or its `mockup` is not an HTML page ending in `.html` or `.htm`. |
| `PLAY0952` | Warning | <a id="play0952"></a>A screen's sketch, mockup or image file is not beside the model: it does not exist, or its path leaves the model root. |
| `PLAY1231` | Warning | <a id="play1231"></a>A [navigation logo asset](navigation.md) is missing, has a case mismatch, crosses a link, is not a regular file, exceeds 5 MiB, or cannot be inspected. The C# host reports this warning when it opens the model root; syntax-only checks do not see the asset files. |
| `PLAY0953` | Error | <a id="play0953"></a>A slice's `shows` line is not `shows event <Name>` or `shows readmodel <Name>`. |
| `PLAY0954` | Warning | <a id="play0954"></a>A slice shows an event or read model the application does not declare. |
| `PLAY0955` | Warning | <a id="play0955"></a>A slice shows an element it already declares itself, or shows the same element twice. Remove the extra line. |

## Projection dictionary keys, set once and children ordering

Dynamic dictionary keys, the `remove` mapping line and the ordering of a `children` block, see [Property mapping](projections/property-mapping.md#dictionary-entries) and [Children](projections/children.mdx#ordering-the-children). Both compilers report every code in this table.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0956` | Error | <a id="play0956"></a>A `remove <target>` line names a target without a dynamic key, so there is no entry to remove. End the target in `.$eventContent.<property>`, `.$eventContext.<path>` or `.$causedBy.<member>`; to empty the whole property, write `clear <target>`. |
| `PLAY0957` | Error | <a id="play0957"></a>A dynamic key is malformed: `.$eventContent` names no event property, or `.$causedBy` names a member other than `subject`, `name` or `userName`. |
| `PLAY0958` | Error | <a id="play0958"></a>A children ordering line is not `insert first`, `insert last` or `sort by <property> [ascending\|descending]`, takes indented lines, or stands outside a `children` block. |
| `PLAY0959` | Error | <a id="play0959"></a>A `children` block declares more than one ordering line. Keep one. |
| `PLAY0960` | Warning | <a id="play0960"></a>A children `sort by` names a property the element type of the collection does not declare. |
| `PLAY0961` | Warning | <a id="play0961"></a>A `.$eventContent.<path>` key names a path the event the mapping handles does not have, so the entry is never written. |
| `PLAY0962` | Warning | <a id="play0962"></a>A dynamic key writes into a declared read-model property. Chronicle accepts a dictionary entry only in a dictionary property, and Screenplay has no dictionary type, so Chronicle refuses the projection when it registers it. |
| `PLAY0963` | Error | <a id="play0963"></a>A `clear` line names a target with a dynamic key. Clearing would keep the entry with no value; write `remove <target>` to delete it. |

## Executable projection mappings

`PLAY1202`–`PLAY1206` are reported when binding the executable model. Both source compilers also report `PLAY1206` for date-time holes and `PLAY1207` for an attempted literal interpolation opener in projection templates. A template in a typed composite key part is still a source error (`PLAY0073`); the binder reports `PLAY1203` only for template keys that reach it.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1202` | Error | <a id="play1202"></a>Assign a scalar text property with `set` or `set once`. Templates cannot assign an enum, a non-text property, a collection, or an arithmetic operand. To assign an enum property, assign a declared value directly. |
| `PLAY1203` | Error | <a id="play1203"></a>A key or parent key cannot use a template. Store the derived identity on the event and use that property as the key. |
| `PLAY1204` | Error | <a id="play1204"></a>A graph projection cannot map a template. Store the derived text on the event and map the property. |
| `PLAY1205` | Error | <a id="play1205"></a>`every` and `all` cannot map a template. Move the assignment to a `from` or `join` block. |
| `PLAY1206` | Error | <a id="play1206"></a>A template part must be literal text without backticks or interpolation openers, or read an admitted scalar event or context value. Date-times are not admitted, including DateTime-based concepts and `$eventContext.occurred`. Map the date-time separately or read a property that already contains the intended display text. |
| `PLAY1207` | Error | <a id="play1207"></a>A template cannot contain a literal `${` or escape a hole with `\${`. Assign a plain string or read the literal text from a source property. |
| `PLAY1208` | Error | <a id="play1208"></a>Invalid fixed query row filter. Use a scalar field and a supported comparison on an unkeyed declarative collection query. |

`PLAY1201`, the previous blanket template refusal, is retired and will not be reused.

## Query calendars

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1209` | Error / Warning | <a id="play1209"></a>Declare at most one `calendar "<IANA id>"` or `calendar from $context.<member>` per query. A calendar does not take an indented block. The executable binder warns when the query does not read the calendar in a tone or fixed row filter. |

## Toolbar buttons

The `button` lines of a screen `toolbar` and of an actions outlet. See [Screens](screens.md#toolbar-buttons) and [Outlets](outlets.md). The canonical corpus pins `PLAY0761` and `PLAY0762` (State View and Automation slices) in its `toolbar-button-not-state-change` rejection vector.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0760` | Error | <a id="play0760"></a>A toolbar `button` line is malformed: no or an unquoted title, an unknown or repeated part, an unknown `emphasis`, a `runs` other than `close`, `submit` or `refresh`, an unknown child line, or a [`choose` line](screens.md#pick-a-command-input-on-a-toolbar) that is malformed, repeats an input, or sits on a button that opens no command slice (one with `runs`). |
| `PLAY0761` | Error | <a id="play0761"></a>A toolbar button's `slice` names no slice the document declares. Mirrors Scene `toolbarButtonSliceNotFound`. |
| `PLAY0762` | Error | <a id="play0762"></a>A toolbar button's `slice` is a State View, Automation or Translate slice; a button invokes State Change slices only. Mirrors Scene `toolbarButtonSliceNotStateChange`. |
| `PLAY0763` | Warning | <a id="play0763"></a>A toolbar button names no `slice` and runs no built-in, so it invokes nothing. A layout's or template's `default` button is a placeholder and is exempt. Mirrors Scene `toolbarButtonSliceEmpty`. |
| `PLAY0764` | Error | <a id="play0764"></a>A toolbar button's `slice` matches slices in more than one feature; qualify it with the feature or module. |
| `PLAY0765` | Error | <a id="play0765"></a>Two buttons, or a button and an item, of one toolbar share an id. |
| `PLAY1228` | Error | <a id="play1228"></a>A toolbar button or action item's `choose` line names an unknown or generated command input. Use one of the choosable inputs listed in the diagnostic. |
| `PLAY1229` | Error | <a id="play1229"></a>A toolbar action item both chooses an input and binds it with `parameter`. Two verified quick fixes are available: remove the `choose` line to keep the binding, or remove the `parameter` line to keep the picker. Choose one; neither is a fix-all action. |
| `PLAY0809` | Error | <a id="play0809"></a>A capture declares `is event source` on its key but is not a `source events` capture with a single property key. |

## Default locale

Decision 0172 lets a model declare `default locale <tag>` at the application root. See [Internationalization](internationalization.md#default-locale).

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1173` | Error | <a id="play1173"></a>An application-root `default locale <tag>` declaration is repeated, including across files in a folder merge, has an indented body, or has a missing, quoted, or invalid tag. Use an unquoted, well-formed BCP 47 language tag such as `nb` or `en-GB`. Grandfathered tags are not accepted. Both compilers report the error at the declaration. |
| `PLAY1174` | Error | <a id="play1174"></a>The declared default locale has no `.strings` file in the model. Add `<base>.<tag>.strings` or declare a locale the model carries. Reported at the declaration by `ModelDefaultLocale.Resolve`, where the files are known; a compilation of source text alone does not report it. |
| `PLAY1175` | Error | <a id="play1175"></a>A host supplied a default locale that differs from the declaration. The declaration decides: omit the host default or make it match. Reported at the declaration by `ModelDefaultLocale.Resolve`. |

A declaration in a module or feature body receives the normal body diagnostic (`PLAY0022` or `PLAY0024`). The top level of a file imported into one of those bodies receives `PLAY0460` instead.

## Query text search

```screenplay
query SearchBooks => Book[]
  filter search String optional matching title contains search
```

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1176` | Error | <a id="play1176"></a>A text matching filter needs a scalar `String` or a String concept. |
| `PLAY1177` | Error | <a id="play1177"></a>Each text comparison must use `contains` or `starts with` on a read-model text property and refer to this filter argument on the right. |
| `PLAY1178` | Error | <a id="play1178"></a>Table search must name a text matching filter, not an equality filter, a membership-only filter, or a missing parameter. For example, `search sets ListTasks.label` cannot use `filter label LabelTitle optional matching labels.label contains label`. |
| `PLAY1179` | Warning | <a id="play1179"></a>The search binding names a different query from the one supplying the table's rows. |
| `PLAY1180` | Error | <a id="play1180"></a>A table can declare only one search binding. |
| `PLAY1181` | Error | <a id="play1181"></a>A clock mapping requires a compatible scalar `Date` or `DateTime` event property. A bare name may instead refer to a command property. |

## Query row tones

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1184` | Error | <a id="play1184"></a>Invalid query tone declaration or case: use at most one block, visible labels with no conflicting tones, supported conditions and non-colliding field names. |
| `PLAY1185` | Warning | <a id="play1185"></a>A table over a toned query must include the status words column; tint alone is not a sufficient cue. |
| `PLAY1186` | Error | <a id="play1186"></a>Query tone words must be quoted literal text in ESM v63; localized references are not supported. |

## Strings catalogs

These diagnostics come from `StringsCatalogValidator.Validate` in .NET. Compiling `.play` source does not report them.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1187` | Warning | <a id="play1187"></a>`StringsCatalogValidator.Validate` found a key missing from one locale of the catalog family. |
| `PLAY1188` | Error | <a id="play1188"></a>`StringsCatalogValidator.Validate` found a value with different placeholder names than its reference value. |
| `PLAY1189` | Error | <a id="play1189"></a>`StringsCatalogValidator.Validate` found invalid message syntax in a value. |
| `PLAY1190` | Error | <a id="play1190"></a>`StringsCatalogValidator.Validate` found a line that is not a valid assignment, a full-line comment or blank. |
| `PLAY1191` | Error | <a id="play1191"></a>A `reads` message is empty, unquoted or not a `$strings.<key>` reference. |
| `PLAY1192` | Error | <a id="play1192"></a>A `reads` message is where no refusal can show it: a reaction or policy `reads`, or a command read outside `command reads protected`. |
| `PLAY1193` | Error | <a id="play1193"></a>A bound title does not name exactly one of the screen's own data sources. |
| `PLAY1194` | Error | <a id="play1194"></a>A bound title names a property path that does not exist on its screen data. |
| `PLAY1195` | Error | <a id="play1195"></a>A title binding must use `from data` to read one item for the screen heading, not a collection or a separate section heading. |
| `PLAY1196` | Error | <a id="play1196"></a>A fixed screen filter must name a caller-supplied argument, not a `by` key, a `from`-sourced argument, or an undeclared filter. |
| `PLAY1197` | Error | <a id="play1197"></a>A fixed screen filter must pass a non-null scalar literal compatible with the filter type. |
| `PLAY1198` | Error | <a id="play1198"></a>A screen cannot set an argument twice, including through a table's `search sets`. |
| `PLAY1199` | Error | <a id="play1199"></a>A bare query filter has no same-named read-model property but can match a child collection. For example, use `matching labels.label contains label` to match the `label` member of any element in `labels`. |
| `PLAY1200` | Error | <a id="play1200"></a>A collection membership comparison must use `contains` with the filter on the right, and a non-optional collection of same-typed scalars or a same-typed direct scalar member on the left. |

## Application calendar and clock operands

Decisions 0106 and 0107 add the application calendar and clock operands; [Clocks and calendars](clocks-and-calendars.md) explains them. A model that uses them binds to ESM v37. Clock operands outside command conditions and `validate` comparison rules, a clock compared with another clock, and a `today` offset in hours or minutes report `PLAY0268`.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0812` | Error | <a id="play0812"></a>A `time zone "<id>"` or `time zone configurable default "<id>"` declaration is repeated, malformed or outside the application root. Declare it once at the application root. |
| `PLAY0813` | Error | <a id="play0813"></a>A command declares `calendar` more than once, or the line is neither `calendar "<id>"` nor `calendar from $context.<member>`. |
| `PLAY0814` | Error | <a id="play0814"></a>A specification declares `given time zone` more than once, or the line is not `given time zone "<id>"`. |

## Application-declared context members

Decision 0132 adds the [application-root `context` block](context.md#application-declared-context-members). A command reads a member as its calendar, and the model then binds to ESM v37. A command calendar naming an undeclared member reports `PLAY0853`. One block is allowed per application folder across its files; a second file's block reports `PLAY0172`, as with `identity`.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0854` | Error | A `context` header or member is malformed, a member has a body, the block is repeated in one file, or it is outside the application root. |
| `PLAY0855` | Error | A context member uses an unsupported type. Only `time zone` is supported. |
| `PLAY0856` | Error | A context member name is repeated after removing its `@` escape. The first declaration is retained. |
| `PLAY0857` | Error | A context member uses reserved `timeZone` or a built-in `$context` root. The member is not retained. |

## Scenarios

Both compilers report these errors. See [Scenarios](scenarios.md).

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1270` | Error | <a id="play1270"></a>A scenario or step has a malformed header, is in the wrong place or contains a line that is not allowed there. Declare a scenario in a feature and a step in a scenario. |
| `PLAY1271` | Error | <a id="play1271"></a>A scenario name repeats in the same feature, or a step name repeats in the same scenario. |
| `PLAY1272` | Error | <a id="play1272"></a>A scenario needs at least one step. |
| `PLAY1273` | Error | <a id="play1273"></a>A scenario step needs exactly one `when` action. |

## Specification case tables

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0577` | Error | <a id="play0577"></a>A parameter requires a name and property-line type, without a body or default. |
| `PLAY0578` | Error | <a id="play0578"></a>A case requires an identifier and at most one inline assignment. |
| `PLAY0579` | Error | <a id="play0579"></a>A parameter name is repeated within a table. |
| `PLAY0580` | Error | <a id="play0580"></a>A case name is repeated within a table. |
| `PLAY0581` | Error | <a id="play0581"></a>Tables require parameters and at least one case. |
| `PLAY0582` | Error | <a id="play0582"></a>A case omits, repeats or invents a parameter assignment. |
| `PLAY0583` | Error | <a id="play0583"></a>A case value is not concrete or cannot be normalized to its declared parameter type. |
| `PLAY0584` | Error | <a id="play0584"></a>A case reference names no declared table parameter or occurs in an excluded position. |
| `PLAY0585` | Error | <a id="play0585"></a>An optional parameter feeds a required target. |
| `PLAY0586` | Error | <a id="play0586"></a>A derived specification name collides in its scope. |
| `PLAY0587` | Error | <a id="play0587"></a>The parameter type is unknown or incompatible with its target type. |
| `PLAY0588` | Warning | <a id="play0588"></a>A declared parameter is never referenced. |
| `PLAY0589` | Error | <a id="play0589"></a>Singular effective expansion cannot represent a table; use `ExpandAll`. |

See [Named case tables](specifications.md#named-case-tables).

## Design systems and themes

The `design system` construct and the `theme` that implements it. See [Design system](design-system.md) and [Theme](theme.md).

| Code | Severity | Meaning |
|---|---|---|
| `PLAY0916` | Error | <a id="play0916"></a>A `design system` line or block is malformed: an unknown section, an unknown token category, component part or state, a bad line shape, a part the component does not declare, or a section declared twice. |
| `PLAY0917` | Error | <a id="play0917"></a>The application declares a second `design system`; an application has exactly one. |
| `PLAY0918` | Error | <a id="play0918"></a>A theme has a block for a mode the design system's `modes` line does not declare. |
| `PLAY0919` | Error | <a id="play0919"></a>A mode, token, component, variant, part, palette entry, value or word is declared twice. |
| `PLAY0920` | Error | <a id="play0920"></a>A theme assigns a value to a token the design system does not declare. |
| `PLAY0921` | Error | <a id="play0921"></a>A theme that implements a design system gives a `color` token no value in a declared mode. |
| `PLAY0922` | Error | <a id="play0922"></a>A design reference (`palette.<name>`, `<category>.<token>`) names something that is not declared, or a token that has no value. |
| `PLAY0923` | Error | <a id="play0923"></a>Design references refer to each other in a loop, so no value can be resolved. |
| `PLAY0924` | Error | <a id="play0924"></a>A component part references a token of a category it cannot take, for example `background = space.sm`. |
| `PLAY0925` | Error | <a id="play0925"></a>A theme `implements` a design system the application does not declare. |
| `PLAY0926` | Error | <a id="play0926"></a>A `ui profile` selects a theme that does not implement the application's design system. |
| `PLAY0927` | Error | <a id="play0927"></a>The design system has no `default theme`, or its default theme is not declared or does not implement the design system. |
| `PLAY0928` | Warning | <a id="play0928"></a>In some theme and mode, a component's text and background resolve to a pair below a `contrast` rule. The `disabled` state is not checked. |
| `PLAY0929` | Warning | <a id="play0929"></a>`accent`, `corners` or `font` in a `ui profile`'s `appearance` is deprecated; the value belongs in the selected theme. `appearance` keeps only `color scheme`. |
| `PLAY0930` | Error | <a id="play0930"></a>A theme's `implements`, `palette`, `values` or mode block is malformed or repeated. |

## Graph queries that collect nested rows

Decision 0163 lets a graph query [collect nested rows](projections/graphs.md#collect-nested-rows) along one edge from its root, and selects ESM v54. Both compilers report these codes.

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1144` | Error | <a id="play1144"></a>A `collect` is malformed: its line is not `<property> = collect <root> -[alias:]TYPE-> [alias:]Label` (or `<-[alias:]TYPE-`), it does not start at the query's root, it has no row lines, or a row line is not `<property> = <alias>.<property>` naming the collected node or edge. |
| `PLAY1145` | Error | <a id="play1145"></a>A `collect` does not fit the read model: its property is not a list of a composite type (`Row[]`) or an optional composite type (`Row optional`), or its row assigns a property the type lacks, assigns one twice, leaves a required one out or assigns a value of another type. |
| `PLAY1146` | Error | <a id="play1146"></a>A `collect` is nested inside another `collect`. This version collects one level of rows; follow the edge from the root in a collect of its own. |
| `PLAY1147` | Error | <a id="play1147"></a>A query that collects does not have the shape of a view: it needs exactly one `match <alias>:<Label>` of its root node alone, its scalar returns come from the root, and a `where` condition names the root or a collected node, never a collected edge. |
| `PLAY1149` | Error | <a id="play1149"></a>A `shape` declaration is malformed: it is not `shape <Name>` at the top level of a document (a shape cannot sit in a module, a feature or a file imported into one), or a field line is not `<name> <Type>` or carries a key, identifier, subject or generated modifier. |
| `PLAY1150` | Error | <a id="play1150"></a>A `uses screen` adoption is malformed: it is not `uses screen <Name>` directly in a slice, a provision under it is not `data <Need> via query <Query> [by <param>]`, or a mapping under a provision is not `<field> from <path>`. |
| `PLAY1151` | Error | <a id="play1151"></a>A `shape` is declared more than once. A shape is declared once at the top level of the model. |
| `PLAY1152` | Error | <a id="play1152"></a>A screen is declared more than once in the same scope: at the top level of a document, in a module or in a feature. A slice may still declare a screen of the same name as a screen elsewhere; a reference resolves from where it is written, then by unique match. |
| `PLAY1153` | Error | <a id="play1153"></a>A screen needs the same shape twice (`data Invoice[]` and `data Invoice[]`) or two needs share an alias. Tell them apart with `data Invoice[] as overdue`, and provide it as `data overdue via query ...`. |
| `PLAY1154` | Error | <a id="play1154"></a>A slice adopts the same screen with `uses screen` more than once. Adopt it once and put every provision under that line. |
| `PLAY1155` | Warning | <a id="play1155"></a>A screen a slice adopts, or declares, needs data that no provision of the slice supplies. It is a warning while the model is being built; a release gate that treats warnings as errors fails on it, and executable screen admission refuses the model with a reason naming the screen and the shape. |
| `PLAY1156` | Error | <a id="play1156"></a>A provision names a shape or alias the adopted screen does not need. The message lists what the screen needs. |
| `PLAY1157` | Error | <a id="play1157"></a>A provision names data the adopted screen already sources with its own `data <ReadModel> via query`. A provision never overrides a source the screen resolves. |
| `PLAY1158` | Error | <a id="play1158"></a>One `uses screen` provides the same need more than once. |
| `PLAY1159` | Error | <a id="play1159"></a>A provision's query returns a list where the screen needs a single value, or a single value where it needs a list. |
| `PLAY1160` | Error | <a id="play1160"></a>A field the adopted screen reads, or its `shape` declares, is not a property of the providing query's read model, by the same name or through a `<field> from <path>` mapping. |
| `PLAY1161` | Error | <a id="play1161"></a>A read model property that provides a shape field has another type than the explicit `shape` declares for it. A concept stands for its underlying primitive. |
| `PLAY1162` | Error | <a id="play1162"></a>A provision's `by` names a parameter the providing query does not declare. |
| `PLAY1163` | Error | <a id="play1163"></a>A provision maps a field (`<field> from <path>`) that the adopted screen does not read and its `shape` does not declare. |
| `PLAY1164` | Information | <a id="play1164"></a>A screen declared outside any slice is not adopted by any slice. It is design-only: it never blocks the rest of the model. |

## Invocation mapping paths

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1166` | Error | <a id="play1166"></a>Invalid action presentation: hints require a plain action with explicit `for item`; keys must be unique and nonempty, and `placement` must be nonempty. Unknown keys and nonempty placement values are retained. Omit the hint to keep the flat action bar. |
| `PLAY1165` | Error | <a id="play1165"></a>A reaction `invokes` mapping names a field absent from the declared command or triggering event/trigger, or traverses a collection as though it were one record. Use a declared scalar or nested record path, or pass the collection itself to a collection field. A dotted path does not imply collection fan-out, and compilation does not discard a path prefix to find a matching field. Values whose declared shape is unknown remain unchecked beyond their known fields. |

## Interval constraints

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1210` | Error | <a id="play1210"></a>Malformed `no overlap` rule or `buffer` directive. Supply `for` with a positive length and a minute, hour or day unit, or `until` with an end property. Name the target with `on` and use distinct properties after `per`. Declare a positive literal buffer at most once per side, only for `no overlap`. |
| `PLAY1211` | Error | <a id="play1211"></a>Interval binding requires compatible required scalar properties: Date or DateTime endpoints of the same type, `Int` length properties, days for Date intervals, and scope properties of matching arity and primitive types across rules. |
| `PLAY1212` | Warning | <a id="play1212"></a>Every resolved producer maps the event source to the same scope-key position across the constraint's rules, so the constraint cannot reject another booking. Each booking must be its own event source; key the scope with `per resourceId`. |

## Rehearsals

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1213` | Error | <a id="play1213"></a>A `rehearsal` declaration is malformed: a header without one name, a line other than `description`, `available ...`, `authorize <Policy>`, `overrides narrow\|widen for <Audiences>`, `grants <Audience>` or `suspends <Module>[/<Feature>[/<Slice>]]`, a `grants` or `suspends` line with something indented under it, more than one `authorize` or `overrides`, an `authorize` that names anything but one policy, an `overrides` line without `narrow` or `widen` and `for`, or a line other than `authorize` under `overrides`. |
| `PLAY1214` | Error | <a id="play1214"></a>A rehearsal name does not start with a letter followed by up to 31 letters, digits or hyphens. The name travels in the `x-cratis-rehearsal` header and in physical database names, so it is held to that shape. |
| `PLAY1215` | Error | <a id="play1215"></a>A rehearsal is named `Production` or `Main`, in any casing. Production is where no rehearsal is selected, so neither name can be declared. |
| `PLAY1216` | Error | <a id="play1216"></a>The same rehearsal is declared more than once. Rehearsal names compare ignoring case. |
| `PLAY1217` | Error | <a id="play1217"></a>A rehearsal `grants` an audience that is not declared. Declare it with `audience <Name>`. |
| `PLAY1218` | Error | <a id="play1218"></a>A rehearsal `suspends` a path that names no module, feature or slice. Write the path from the module down, separated by `/`. Renaming a module, feature or slice does not rewrite the paths that name it, so this is reported after such a rename. |
| `PLAY1219` | Error | <a id="play1219"></a>A system `setting <name> in <Rehearsal>` names a rehearsal that is not declared. Rehearsal names compare ignoring case. |
| `PLAY1221` | Error | <a id="play1221"></a>A rehearsal's `authorize`, or the `authorize` under its `overrides`, names a policy that is not declared. Declare it with `policy <Name>`. |
| `PLAY1222` | Error | <a id="play1222"></a>A rehearsal's `authorize` names a policy with inputs or `reads`. Selecting a rehearsal has no command or query to supply them, so name a policy that decides from the caller alone. |
| `PLAY1223` | Information | <a id="play1223"></a>A rehearsal declares neither `available` nor `authorize`, so nobody may select it outside Development. Add `available for <Audience>`, `authorize <Policy>` or both. |
| `PLAY1259` | Error | <a id="play1259"></a>A rehearsal's `authorize`, or the `authorize` under its `overrides`, names a policy whose condition needs a subject, a command or query property, or recorded state. This applies even inside `not`, `and` or `or`. Name a policy that decides from the caller alone. |

## Roles

The roles an application declares, see [Roles](roles.md).

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1224` | Error | <a id="play1224"></a>A `role` declaration is malformed: a header without one role name, a line other than `description`, `carries <Role>` or `operator only`, a `carries` or `operator only` line with something indented under it, or `operator only` written more than once. A role name starts with a letter or underscore followed by letters, digits, `_`, `.`, `:` or `-`. |
| `PLAY1225` | Error | <a id="play1225"></a>The same role is declared more than once. Role names compare case-sensitively, the way a policy compares the caller's roles. |
| `PLAY1226` | Error | <a id="play1226"></a>A role carries itself, directly or through the roles it carries. The message names the cycle. |
| `PLAY1227` | Warning | <a id="play1227"></a>The application declares roles, and a policy's `require role "<Name>"` or a role's `carries <Name>` names a role that is not declared. A role written `prefix:name`, such as `cratis-identity:access-administrator`, belongs to another system and is never reported. Declare the role with `role <Name>`. An application that declares no role is not checked. |
| `PLAY1258` | Error | <a id="play1258"></a>A role that is not `operator only` carries an `operator only` role, directly or through other roles. Remove the carry, or mark the carrying role `operator only` if only the operator should be able to assign it. |

## Raw expressions

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1220` | Warning | <a id="play1220"></a>A mapping source, non-strict condition or capture `when` property clause contains host-language `&&`, `\|\|` or a call outside inline code and capture backtick guards. Ships as a warning; becomes an error in the release that introduces the next language version ([decision 0190](../../decisions/0190-host-language-fragments-warn-then-error.md)). |
| `PLAY1232` | Error | <a id="play1232"></a>A graph query has the same name as an ordinary query in its slice. Queries in a slice share one name space and each is an operation with one identity; rename one. |

## Groups

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1233` | Error | <a id="play1233"></a>A policy's `group` atom is missing its quoted name. Write `group "<Name>"`. |
| `PLAY1234` | Error | <a id="play1234"></a>A group declaration has a malformed header or body. Write `group <Name>` with at most one `description "<text>"` line. |
| `PLAY1235` | Error | <a id="play1235"></a>A group is declared more than once. Names compare case-sensitively. |
| `PLAY1236` | Error | <a id="play1236"></a>A policy names an undeclared local group. Declare it or use `prefix:name` if another system owns it. |
| `PLAY1237` | Error | <a id="play1237"></a>A policy condition, row filter, availability gate or provide source reads a declared detail through `$identity` or `$context.identity`. Use a token claim to decide access. `authorize` itself takes policy names, and its input mappings take property names, not expressions. |
| `PLAY1238` | Error | <a id="play1238"></a>An update-only handler does not have exactly one event with an inline payload key, or declares a block key or parent. A composite read-model identifier is not supported. |
| `PLAY1239` | Error | <a id="play1239"></a>An update-only handler is outside the root projection body. |
| `PLAY1240` | Error | <a id="play1240"></a>A query key uses an unsupported source, or a graph query key declares a source. Use `$identity.id` or `$identity.userName` on a declarative read-model query. |
| `PLAY1241` | Error | <a id="play1241"></a>A caller-sourced key part is not `String` or a concept based on `String`. |
| `PLAY1242` | Warning | <a id="play1242"></a>A screen-dialog target is unknown or ambiguous. Name or qualify the target screen. |
| `PLAY1243` | Error | <a id="play1243"></a>The screen-dialog target has a `fits` list that does not include `dialog`. |
| `PLAY1244` | Error | <a id="play1244"></a>A screen-dialog binding names an unknown target key or binds the same key more than once, or the target uses the same key name for arguments of different queries. |
| `PLAY1245` | Error | A screen-dialog opener does not bind a required target key. |
| `PLAY1246` | Error | <a id="play1246"></a>`on result` is not valid on a screen-dialog opener, which returns nothing. |
| `PLAY1276` | Warning | <a id="play1276"></a>A toolbar item passes a `parameter`, or an `open dialog` action passes a `with` argument, to a dialog template. A template declares no key that receives the value, and the UI contract leaves it out. To pass a key, open a screen with `item <name> dialog screen <Screen>` or `open dialog screen <Screen>`; otherwise remove the parameter or argument. |
| `PLAY1247` | Error | <a id="play1247"></a>A `given identity` block requires at least one field. |
| `PLAY1248` | Error | <a id="play1248"></a>A specification has more than one `given identity` block. |
| `PLAY1249` | Error | <a id="play1249"></a>An audit identity field is repeated. |
| `PLAY1250` | Error | <a id="play1250"></a>The identity header has an inline value or a field is not a string literal. |
| `PLAY1251` | Error | <a id="play1251"></a>An identity block contains a child other than `subject`, `name` or `userName`. |

[Groups](groups.md) select [ESM v80](esm/esm-v80.schema.json) when declared or required by a policy. A model without either form keeps its earlier version.

## Command approval preview

Both compilers report syntax and validation errors. Executable binding alone reports `PLAY1256`. See [Commands](commands.md#approval-by-role-preview).

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY1252` | Error | <a id="play1252"></a>A command approval clause is malformed or has a body. Write `approve by` followed by one policy or persona name, without a body. |
| `PLAY1253` | Error | <a id="play1253"></a>A command declares more than one `approve by` clause. |
| `PLAY1254` | Error | <a id="play1254"></a>A command approval names no declared policy or persona. |
| `PLAY1255` | Error | <a id="play1255"></a>A command approver does not resolve to one role-based policy or persona. |
| `PLAY1256` | Error | <a id="play1256"></a>Command approval is not admitted by any executable model version yet (#1166; blocked by Cratis/Arc#3717). |

## Retired codes

A retired code stays out of use forever.

| Code | Retired in | Replacement |
|---|---|---|
| `PLAY0035` | Attached-handler admission (decision 0117) | Unconditional `produces` declares result contract v1 beside an attached or pending handler; unconstrained or unresolved attachments retain `PLAY0800`. |
| `PLAY0127` | Provider configuration (PLAY0183) | A provider with a configuration body is `PLAY0183`. |
| `PLAY0139` | Diagnostic catalogue cleanup | Never reported; the number remains reserved. |
| `PLAY0176` | v4.25.0 | <a id="play0176"></a>Repeated reads without aliases are reported as `PLAY0410`. |
| `PLAY0686` | v4.152.0 | Event rename pins that differ from the name are carried as `storedName` in ESM v16 (decision 0075); no warning is needed. |
| `PLAY0224` | Screenplay 6 (outlets) | <a id="play0224"></a>A contribution to an outlet nothing declares is the error `PLAY0903`. |
| `PLAY0272` | Diagnostic catalogue cleanup | Never reported; the number remains reserved. |
| `PLAY0278` | Projection variants (PLAY0382) | A variant without an `enters on` event is `PLAY0382`. |
| `PLAY0281` | Projection variants (PLAY0384) | Duplicate variant names in one projection are `PLAY0384`. |
| `PLAY0740` | Screenplay 6 (outlets) | <a id="play0740"></a>Navigation regions are outlets; a malformed outlet is `PLAY0897` and the old header is `PLAY0894`. |
| `PLAY0742` | Screenplay 6 (outlets) | <a id="play0742"></a>An outlet declared or changed twice is `PLAY0904`. |
| `PLAY0745` | Screenplay 6 (outlets) | <a id="play0745"></a>A mode on a layout's outlet, or items under `inherits`, is `PLAY0897`. |
| `PLAY0746` | Screenplay 6 (outlets) | <a id="play0746"></a>Any navigation outlet nests items. |
| `PLAY0747` | Screenplay 6 (outlets) | <a id="play0747"></a>A repeated item id is `PLAY0905`. |
| `PLAY0808` | Screenplay 6 (outlets) | <a id="play0808"></a>Feature and module toolbars are outlets, whose buttons name slices (`PLAY0761`). |
| `PLAY0982` | ESM v79 operation identities | Performed and graph queries have operation identities and can be exposed to agents. |
| `PLAY1201` | Projection text templates (decision 0183) | <a id="play1201"></a>Use the more specific executable admission codes `PLAY1202`–`PLAY1206`. |
