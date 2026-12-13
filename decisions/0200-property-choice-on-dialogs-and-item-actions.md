---
id: 0200
title: A toolbar button's dialog and an action item choose a command input from a query
status: accepted
stage: none
class: contract
reversibility: costly
decided: 2026-12-13
decider: woksin (delegated through L0)
applies-to:
  - Source/DotNET/Screenplay/Syntax/**
  - Source/DotNET/Screenplay/Parsing/**
  - Source/DotNET/Screenplay/Printing/**
  - Source/DotNET/Screenplay/Diagnostics/**
  - Source/DotNET/Screenplay/Indexing/**
  - Source/DotNET/Screenplay/Workspaces/**
  - Source/DotNET/Screenplay/Ui/**
  - Source/DotNET/Screenplay.Mcp/**
  - Source/Screenplay/Compiler/**
  - Source/Screenplay/Monaco/**
  - Source/Screenplay/VSCodeExtension/**
  - Documentation/screenplay/**
  - Samples/**
---

## Context

[0111](0111-explicit-reference-choice-for-identifier-inputs.md) decides that a reference input chooses from a declared query, stores the identifier and shows a label. The language ships the form half. Under a `field` of a `form`, `choose from query <Query> show <field>` makes a picker (`FormSyntax.cs:165-181`, `FormParser.cs:159-175`, `FormFieldChoices.cs`, [forms](../Documentation/screenplay/forms.md#pickers)). [Action subjects](../Documentation/screenplay/action-subjects.md#inference-and-inputs) fill a `for item` action's inputs from the selected row, in this order: an explicit binding, then a same-name field, then one key of the same nominal concept, then a command form.

Two invokers cannot say where an input comes from when neither the row nor a form supplies it:

- A toolbar `button … slice <Slice>`, which opens the slice's command in a dialog, drawer or slot.
- A toolbar `item <name> action <Command>`.

Their children are fixed. A button takes a position, `authorize`, `runs`, `enabled when` and `confirm` (`ToolbarButtonParser.Children.cs:57-79`). An item takes `label`, `icon`, `confirm`, `enabled when`, `parameter` and `presentation` (`ScreenParser.cs:706`). An input such as `invoiceId InvoiceId identifier` therefore renders as a text field. Cratis/Stage#1275 is blocked on this.

On Cratis/Stage#882 (2026-10-29), woksin directed explicit property bindings with label and key metadata, agreed in Screenplay, not inference. L0 chose option 1 on #1090: an authored choice on the invoker. This record is that proposal. It changes nothing until it is accepted.

## Decision

1. **One line, on the invoker.** Under a toolbar `button` that opens a slice, and under a toolbar `item` of kind `action`:

   ```screenplay
   choose <input> from query <Query> show <field>
   ```

   - `<input>` names one non-generated input of the command: the slice's command for a button, the item's command for an item. It is a plain name, not a path.
   - `from query <Query> show <field>` is the form-field wording, unchanged in spelling and meaning. The query returns a list, and each row shows `<field>`.
   - The stored value is the row's key whose type is the input's concept, matched nominally as for action subjects. It is never the shown text. The rows must have exactly one such key.
   - Every query parameter (`by` or `filter`) must be optional or take its value from a source such as `from $context.tenant`. This version has no `with` argument binding.
   - An input of type `X[]` is a multiple choice, as in 0111 item 5.
   - A host has at most one `choose` line per input. Several inputs each get their own line, kept in authored order.
   - A `choose` line is accepted only where the host invokes a command. It is refused under a `runs` button, a navigation item or a dialog item.

   On a button that opens a slice's dialog, drawer or slot:

   ```screenplay
   toolbar invoiceActions
     button tag title "Tag" slice TagInvoice opens drawer
       choose invoiceId from query ListInvoices show invoiceNumber

   toolbar talkActions
     button requestChanges title "Request changes" slice RequestChanges opens dialog
       choose talkId from query AllTalks show title
     button reassign title "Reassign" slice ReassignTalk for item
       choose reviewerId from query ActiveReviewers show name
   ```

   On an action item:

   ```screenplay
   toolbar invoiceActions
     item tagOne action TagInvoice for screen
       label "Tag an invoice"
       choose invoiceId from query ListInvoices show invoiceNumber

   toolbar talkActions
     item decline action DeclineTalk for screen
       choose talkId from query AllTalks show title
     item reassign action ReassignTalk for item
       parameter talkId from component talks.selected.talkId
       choose reviewerId from query ActiveReviewers show name
   ```

2. **Precedence.** The action-subject order gains one step, and an input takes its value from the first that applies:
   1. An explicit `with` or `parameter` binding.
   2. The host's `choose` line.
   3. A same-name field.
   4. One nominal key.
   5. A command form field, including that field's own `choose`.

   An item that both binds and chooses the same input is an error (PLAY1229). A chosen input is not filled from the selected row. Where the host has no line, a form's choice still applies. The compiler never infers a host choice: the form-field inference described under [Pickers](../Documentation/screenplay/forms.md#pickers) is not extended to buttons or items. The shipped form behaviour is unchanged.
3. **Syntax tree.** A new node and syntax kind: `PropertyChoiceSyntax(string Property, string Query, string Show, SourceLocation Location) : SyntaxNode`.
   - `ToolbarButtonSyntax.Choices` and `ToolbarItemSyntax.Choices` are init-only `IEnumerable<PropertyChoiceSyntax>`. They default to empty and keep authored order.
   - `FormFieldChoicesSyntax` is unchanged and not reused. Its parent field already names the input, so adding `Property` would give form choices a member they must leave empty, and would change their syntaxJSON shape.
   - Form and host choices share one checker: `FormFieldChoices.Check` is generalized over query, show and a subject name for messages, so codes and wording match.
   - Raw and effective syntaxJSON, in both compilers, write `choices` only when it is non-empty. A document without the line keeps its syntaxJSON byte for byte, and `ast-compatibility.md` records the member as additive.
   - The printer writes `choose` lines after the host's other children, in authored order, and round-trips them.
   - There is no layout effect. A choice is not a placed element, and it changes no `opens`, fit, slot or hook.
4. **Diagnostics.** Codes are reused where the meaning is the same:
   - PLAY0760 (`InvalidToolbarButton`) and PLAY0103 (`UnknownScreenDirective`): a malformed `choose` line, a second line for the same input, or a line on a host that runs no command.
   - PLAY0196 (`UnknownQuery`): the query is not declared.
   - PLAY0913 (`InvalidFormFieldChoices`): the query returns one result; the rows have no field `<field>`; the rows have no key, or more than one, of the input's concept; or a query parameter is required. The documentation title becomes "Invalid choice"; the constant keeps its name. The key and parameter checks apply to host choices only, so form fields compile as before.

   New codes:
   - **PLAY1228** `UnknownChosenInput`, an error: `choose <input>` names nothing the command takes, or names a generated input. The message lists the inputs that can be chosen. There is no repair.
   - **PLAY1229** `ConflictingInputChoice`, an error: an item both binds the input with `parameter` and chooses it. It has two repairs: remove the `choose` line, or remove the `parameter` line.

   Both compilers report PLAY0760, PLAY0103, PLAY1228 and PLAY1229; the TypeScript compiler already resolves command inputs for action subjects. For a host choice, PLAY0196 and PLAY0913 are C#-only, as they are for form choices (`DiagnosticCodes.ts:622-623`), and the diagnostics page says so.
5. **No ESM change.** Toolbar buttons and items are authoring syntax that the binder does not read:
   - Outlets are deferred (`SemanticModelBinder.Structure.cs:52-54`).
   - `Semantics/` never references `ToolbarButtonSyntax` or `ToolbarItemSyntax`.
   - `esm-v77.schema.json` has no toolbar, button or choice member.

   Canonical bytes, version and revision stay unchanged for every model, and v77 stays current. No version is allocated under [0025](0025-allocate-esm-v7-to-responses-and-number-later-versions-at-admission.md). Release intent: minor, since the syntax is additive.

## Options considered

- **Infer the picker from the input's type**, that is, from the one list query whose rows are keyed by the concept. This is what forms do today. Rejected: woksin's direction on Stage#882, and 0111's rule that the compiler never picks a query by itself. Inference is also ambiguous once two queries return the same read model: the `ListBooks`/`SearchBooks` regression reported on Stage#882 on 2026-12-07.
- **Require an authored form for every dialog and row action.** Rejected: a form is command-wide, so every invoker gets the same picker, and it carries fields, columns and generation just to state one picker. It stays the fallback (precedence step 5).
- **A separate binding declaration elsewhere.** This covers a document-level `choose <Concept> from <Query>` default (0111 item 4), or a block keyed by command. Rejected for this gap: a concept default cannot differ per invoker, and it is a separate, still unimplemented part of 0111 that composes beneath this. A remote block separates the choice from the control it configures and needs its own identity for rename.
- **Put it on the dialog template or the `open dialog` action** (`DialogTemplateSyntax`, `OpenDialogActionSyntax`). Rejected: a dialog template is a command-agnostic shape that many slices reuse, so it cannot name a command input.
- **Reuse `FormFieldChoicesSyntax` with an added `Property`.** Rejected; see Decision item 3.
- **A `query` source for `parameter`** (`parameter invoiceId from query ListInvoices show invoiceNumber`). Rejected: `parameter` is a one-way UI binding to a value that already exists, whereas a picker asks the person. Buttons also have no `parameter` line.

## Default if unanswered

Buttons and items stay as they are: an identifier input with no row binding renders as text unless a command form chooses it. Stage#1275 stays blocked, and the only workaround is a form per command, which then applies to every invoker of that command.

## Timeline and scope

In scope after acceptance, in one pull request under `.cratis/ai/rules/project/language-change-surface.md`:

- The line on buttons and action items, and the node.
- Both compilers, the printer and syntaxJSON.
- PLAY1228 and PLAY1229 with their repairs, and the reused codes' messages.
- References and rename (`Indexing/ReferenceKinds.cs`, `Workspaces/WorkspaceRefactoring*.cs`), and the other readers of buttons and items (`Ui/UiScreenReader.Actions.cs`, `Completeness/InputSurfaceCompleteness.cs`).
- Completions, Monaco and the VS Code grammar.
- MCP language guidance and schemas.
- Documentation: toolbars in `screens.md`, precedence in `action-subjects.md`, a cross-link from forms, `diagnostics.md`, the grammar and `ast-compatibility.md`.
- One host choice in the Invoicing sample.
- Paired conformance vectors and specs.
- A Cratis/AI corpus issue (`ai-corpus: tracked`).

Rendering is Cratis/Stage#1275, which depends on this record. The Scene contract stays with 0111 item 6.

Out of scope:

- Plain screen `action` lines.
- `with` query arguments.
- `show` defaulting from `display`.
- Search and paging.
- The 0111 concept default.
- Changes to form-field inference.

## Verification

**Done when:** a button and an action item with `choose` lines parse, print and round-trip identically in both compilers. The syntaxJSON of every existing conformance document and sample without the line is unchanged. Each listed diagnostic fires on its negative case, in the compilers named. Invoicing compiles without diagnostics with a host choice, and its canonical bytes and revision are unchanged.

**Verify by:**

- Paired conformance vectors under `Source/Screenplay/Compiler/Conformance` (raw and effective syntax and diagnostics, for both compilers).
- Printer round-trip specs.
- A spec that binds Invoicing with and without the line and compares canonical bytes and revision.
- A pull-request diff that leaves the ESM goldens and the canonical corpus untouched.

Regenerated vectors are reviewed, never hand-edited.

## Consequences

Each invoker can offer its own picker, with an explicit query and label. Stage#1275 is unblocked, and the ESM does not churn.

The costs:

- A choice can now be stated in three places, ordered by precedence: a form field, a host, and later the 0111 default.
- There are two new codes, and PLAY0913 is broader.
- Forms keep their inferred pickers while hosts do not. This asymmetry is accepted rather than reopened here.

## Relation to 0111

A host-level `choose <input> from query <Query> show <field>` applies to one input on one invoker. [0111](0111-explicit-reference-choice-for-identifier-inputs.md)'s `choose <Concept> from <Query>` is the document-wide default for a concept. For the input a host line names, the host-level choice wins over the 0111 default. One executable specification pins this.

## Resolved points

1. Plain screen `action <Command>` lines stay out for now. Their inputs are in the ESM (`ScreenAction.inputs`), so adding them later is additive and breaks nothing, provided the choice stays out of the bound action.
2. A host choice on an input the selected row would fill by nominal key wins, without a warning: explicit beats inferred, as the precedence in Decision item 2 states. One specification pins it.
3. `show` is required for now. Making it optional once `display` (0111 item 3) ships, and adding `with <argument> from <input>` for query arguments (0111 item 1), are both additive and come later.
4. The host-level line differs from 0111 item 4's document-level `choose <Concept> from <Query>` by position and by the `query` keyword; see Relation to 0111.

## Related issues

Screenplay: [#1090](https://github.com/Cratis/Screenplay/issues/1090). Stage: [#1275](https://github.com/Cratis/Stage/issues/1275), [#882](https://github.com/Cratis/Stage/issues/882). Decisions: [0111](0111-explicit-reference-choice-for-identifier-inputs.md), [0025](0025-allocate-esm-v7-to-responses-and-number-later-versions-at-admission.md), [0144](0144-placement-hooks-and-bindings-screenplay-6.md).
