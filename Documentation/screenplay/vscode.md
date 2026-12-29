---
title: "Cratis Screenplay in VS Code: inspect and edit a model"
description: "Open Cratis Screenplay .play files as an event model board in VS Code, edit the source beside it, and use diagnostics to find model problems."
---

# VS Code extension

The Cratis Screenplay extension for Visual Studio Code (`cratis.screenplay`) lets
you inspect a `.play` event model and edit its source beside the board. Use it to
follow a slice's command, events and read model, with diagnostics pointing back
to the declarations that need attention. The text stays the source of truth;
the board redraws as you edit.

## Install and open a model

You need VS Code 1.85 or later. The board and local language assistance run in the
extension without .NET; the optional C# repair bridge has
[its own setup](#preview-saved-file-c-repairs). To install from a terminal, put
VS Code's `code` command on `PATH`, then run:

```bash
code --install-extension cratis.screenplay
```

Open the folder containing your model, then a `.play` file. It opens as a board
by default. In a [folder application](#folder-applications), a slice file shows
its part of the model; open `application.play` at the root to see the whole
application. Choose **Show Source** in the title bar to edit beside the board.
If you need a sample to follow, [See your event model](see-your-event-model.md)
walks through Commerce and the other viewers.

![The Screenplay extension displays Commerce's Ordering board beside the PlaceOrder source. The board includes order summaries, a checkout command, payment settlement, and given–when–then specifications.](images/vscode-source-and-board.png)

*Extension 4.48.1 in code-server, showing Commerce. Newer versions focus the board
on the open file's slices; open `application.play` for the whole application.*

## Inspect the flow and check the source

Read the board across modules and features. Each slice is a column with its
command, produced events and read model, with specifications beneath it. A slice
with a screen gets a row for each [persona](personas.md) who may use it, with a
placeholder window standing in for the screen. The board does not yet draw the
screen's design outside Studio ([#1420](https://github.com/Cratis/StudioIssues/issues/1420)).
[Timeline findings](imports.md#timeline-diagnostics) appear in the consumer slice
header's information badge.

Select a problem above the board to open its source line. The board draws what
it can read even when there are errors, and it does not run specifications. Use
the [CLI source check](tool.md#verify-your-files) on the saved application before
passing it to another tool; use the separate
[specification runner](tool.md#run-the-models-specifications) to check supported
behavior. The [error-handling section](#when-the-model-has-errors) explains why
editor, board and C# results can differ.

## Board readability

The event model board starts with **comfortable** spacing and **medium** text.
In VS Code's User Settings, choose:

- `screenplay.eventModelBoard.density`: `compact`, `comfortable` (default), or `spacious`.
- `screenplay.eventModelBoard.textSize`: `small`, `medium` (default), or `large`.

These user preferences apply across open boards and later sessions, not to your
workspace or `.play` files. Settings changes update open boards immediately.
Text size is independent of spacing and canvas zoom; changing native **View**
options keeps both readability choices.

The board shows the `description` of each module, feature, slice, command, event, read model and specification. A slice, command, event, read model or specification with only `documentation` shows that instead; when one has both, focus or hover its description to read the documentation. An automation slice shows the description of its first trigger, or of its reaction when the trigger has none, followed by the reaction's `documentation` and its other triggers and reactions; focus or hover the text to read all of it. A state view shows every read model it builds or declares. This is a limitation of the board: a module or feature shows its prose only when it has a `description`, so one with only `documentation` shows nothing. Query descriptions and the prose of the application and systems do not appear on the board. An automation slice lists the operations it declares in its system row, each with its description on hover. Operations declared in other slices are in the board's data but are not drawn.

## Restricted Mode

In an untrusted workspace, the board and local language assistance (including
TypeScript diagnostics) remain available. C# repair processes require workspace
trust and explicit User settings; they never run in Restricted Mode. VS Code
ignores workspace overrides for `screenplay.sourceRoot` and the repair settings
until you trust the workspace. A source-root override can point outside the
workspace, so review it before granting trust.

## Concept compliance

Hover identifies `pii`/`personal` and `secret` as classifications in version 13 of
the executable semantic model (ESM), the compiler's portable description of the
model's behavior. Tools consuming that model must explicitly accept v13. Concepts
used as identities, and enum concepts, cannot carry these classifications.

The C# binder also refuses an event that combines personal or explicitly
subject-scoped secret values with an explicit `subject` mark: tracking a protected
value's data subject through that mark is not supported. Editor validation checks
the source, not whether the C# binder can produce an executable model. Free-text
compliance reasons are reported as authoring metadata but are not stored in the
ESM. The reference runner executes specifications on marked models, but it has no
storage or encryption and does not track how one event caused another. Passing
specifications therefore do not verify those protections. See [Concepts](concepts.md).

## Read-model keys and event routing

Monaco and VS Code recognize trailing read-model `key` modifiers, query and reads `by` blocks, production `stream` overrides and observer `from` filters. Completion offers key parts in a by block and sources and streams in route/filter positions. Hover distinguishes authoring-only composite keys from ESM v10 routes and filters.

Both editors highlight `member = N` enum lines, complete numbered members and show their numbers in concept hover. Shared validation reports mixed numbering (`PLAY0667`), duplicate numbers (`PLAY0668`), int32 overflow (`PLAY0669`) and malformed numbers (`PLAY0670`). The stored-enum Information hint (`PLAY0671`) comes from opt-in completeness checks and is preserved when supplied to editor validation; ordinary validation does not emit it. That hint suggests the opt-in [MCP numbering refactoring](mcp/authoring-tools.md#number-enum-members), not a correctness quick fix. Pins equal to positions preserve the prior executable version, bytes and revision; non-positional numbers bind as ESM v12. Consumers must explicitly admit v12 before accepting these models.

The editors preserve native `PLAY0661`, scoped `PLAY0662` and `PLAY0666` findings. They do not synthesize these whole-model C# checks. Saved-file C# code actions can preview deterministic command-read key completion (`PLAY0661`) and removal of a redundant production route (`PLAY0664`) when the server advertises them. Queries and trigger reads are not repaired. These actions use revision-checked proposals without the PLAY0166/PLAY0478 attachment-evidence pins. Review all source and identity bytes before explicit Apply.

The board shows named key parts, each production override and observer descriptions. See [Read-model keys](readmodels.md#keys) and [Event sources](event-sources.md).

## Clock comparisons

The editor highlights the clock and duration unit in literal offsets and in value offsets such as
`now + minimumNotice minutes` or `now + Terms.noticeHours hours`. Native ESM v69 admission checks
the property type and restricts protected read amounts to `require`.

## Generated values and responses

The editor recognizes [generated command values and response contracts](commands.md#generated-values-and-responses), including fixture and assertion fields, inferred response types and generated-not-input hints. Completion uses the current source, including unsaved edits. Hover and completion identify these constructs as executable in ESM v7; the editor no longer reports syntax-only response information markers. Compiler diagnostics validate syntax, not semantic binding or execution: pre-generation references and generated-concept rules are checked by the C# semantic binder. Missing reference-execution fixtures and other unadmitted constructs still prevent successful execution.

The board leaves generated values out of command request schemas and lists generated values and returns in command details. It does not create response events or emit official response types. TextMate highlighting treats ambiguous two-token `returns` lines conservatively; `returns @name` makes response intent explicit.

## Public-event authoring (syntax-only)

Monaco and VS Code recognize standalone `public event` declarations and `event Name from "origin"`. Origins are opaque contract metadata, not links to files. Public events retain event-body completion, and event hover includes visibility and origin. Translate slices offer `direction inbound` or `direction outbound`; other slice types do not offer direction. Invalid headers and directions use the existing compiler diagnostics (`PLAY0005`, `PLAY0018`, `PLAY0027`). TextMate highlighting keeps public-event metadata and event-body directives distinct from property-shaped names.

Both editors validate public/private operational event boundaries (`PLAY0607`–`PLAY0620`, `PLAY0687` and `PLAY0694`) against the assembled model, including imported files and unsaved buffers. Public translations require explicit direction; outbound translations must produce exactly one local public event type. Unresolved or ambiguous references remain unclassified.

This is authoring support, not transport or execution support. The board document preserves nondefault metadata without inferring delivery guarantees. The C# binder refuses these declarations with `PLAY0268`. See [events](events.md) and [imports](imports.md) for the contracts.

## Event source and stream authoring

Monaco and VS Code use typed source declarations and command routes from the complete input, including current unsaved buffers. They offer exact `Source.Stream` references and proven compatible command sources for `streamId`, with nominal types preserved. Composite `streamId` blocks offer scalar-subset declaration types, unmapped route part names, compatible command paths and specification literal snippets. Hover exposes declared parts, part types and mapping sources. Contextual highlighting distinguishes the header from part names, including parts named `streamId` or `stream`. Source/stream hover describes authored identifier/key types; contextual tokens do not globally reserve property names. Navigation requires a unique physical source and stream plus authoritative placement, and points to the actual identifier in its original document. Duplicate parents, competing value-type interpretations, comments and fences do not become guessed links.

The C# binder and reference runner admit routing in executable semantic model (ESM) v8, including specification routes and composite stream ids. Editor validation and the board do not execute routes. A specification's routes appear as an information badge beside its title, whose tooltip lists every authored route; the title itself is not lengthened. The slice header shows a matching badge that lists the routes of all its specifications. Existing command details show the authored stream and readable key expression, never inferred effective destinations, new event cards or successful execution states. No automatic source/stream rename, route selection or inferred-routing inlay is provided. Saved-file C# repairs can remove an identical production override with `PLAY0664`. See [the source/stream support matrix](event-sources.md#tooling-support).

## State machines and workflows

Both Monaco and VS Code highlight [state machines](statemachines.md) and [workflows](workflows.md), complete their top-level keywords, and report the structure diagnostics `PLAY0834` and `PLAY0843` while you type. The words inside the two blocks (`follows`, `state`, `entering`, `on`, `action`, `decide`, `wait`, `approval`, `foreach`, `join`, the outlet names) are contextual and never end a highlighting block. The CLI reports the rest (`PLAY0835` to `PLAY0842`, `PLAY0844` to `PLAY0851`), and the event model board lists the declarations. Rename follows events, commands, read models, state machines, workflows, personas and policies into them; renaming a node or a state is not supported and the state or node names are plain text.

## Graphs

Both Monaco and VS Code highlight [graphs](graphs.md), [graph projections](projections/graphs.md) and the `given graph` and `then graph` steps, complete the `graph` and `projection graph` snippets, and indent after a `graph`, `node` or `edge` header. The compiler reports the graph diagnostics `PLAY0862` to `PLAY0877` while you type.

## Operation and system intent (syntax-only)

Both Monaco and VS Code recognize [systems and operations](operations.md), inline/standalone declarations and operation specification steps. Assistance resolves explicit declaration kinds over the assembled application and uses the current typed source for command inputs, including unsaved and import-placed files. Input/source suggestions retain concept, composite, optional and collection shapes; ambiguous references are not linked to an arbitrary declaration. Phase hover distinguishes pending, file and inline sources and ordered hints. Existing attachment navigation applies to phase files.

Operations are not admitted by any supported executable model (ESM) version yet (`PLAY0268`). Board command details describe system/operation intent and authored production order; there are no operation event cards, fabricated event identities or passing operation assertion states. Unknown or ambiguous production context receives no guessed destination hint. Keyword-named inputs, comments and fenced source remain their original content.

## Command approval preview

In a command body, completion and hover describe [`approve by`](commands.md#approval-by-role-preview). When the line declares a property instead, semantic highlighting and hover show the property. Source diagnostics flag invalid approvers; executable validation refuses even a valid clause (`PLAY1256`).

## Handler implementation intent

Both Monaco and VS Code offer `implementation` beneath a command handler, then ordered `hint` lines, `file` or existing tagged fences within its wrapper. Completion and hover describe pending intent and unavailable handler execution. New words stay ordinary property names outside those contexts. Parser diagnostics `PLAY0492`–`PLAY0494` retain original source locations; fenced code is isolated from DSL analysis and completion.

The board does not show handler execution outputs or confirmation status. This authoring feature adds no AI, lock or confirmation command. See [supported owners](commands.md#implementation-intent-handlers-only).

## Screens

Each slice that declares [screens](screens.md) gets a prototype in the board, in the row of each persona who may use it. A persona may use a slice's screens when the policies it holds satisfy everything the slice is gated by: the `authorize` of its module, its features and its own command or query, taken together. A slice that nothing gates, or that no persona satisfies, is shown in the generic **User** row. Once the model has a screen, the board draws a row for every persona, then the **User** row if a screen fell to it. Without a screen there are no rows.

The prototype is a sketch of what the screen holds, laid out top to bottom:

- titles
- actions, side by side
- tables, summaries and inline code
- the slots of a template, the header and footer spanning and the others side by side

Data a table or summary presents is not drawn twice. A screen implemented in a file is drawn as one content area.

## Completion that fits the block

Completion in the text editor offers only what the block under the cursor can hold. Monaco and VS Code share the same rules:

- A `slice` offers the members of its type: a `StateChange` slice, a `StateView` slice, an `Automation` slice and a `Translate` slice each get their own list.
- A module offers, among others, `feature`, `screen`, `form`, `contribute`, `import` and `depends on`; a feature offers its slices, nested features, `contribute` and `depends on`.
- After `depends on `, completion offers sibling features first, then the siblings of enclosing features, root modules and qualified paths to features elsewhere. It excludes self, ancestors, descendants and targets already declared by that container, including declarations in other workspace files. After a qualifier such as `Timesheets.`, it inserts only the feature name. Each suggestion describes the target's full address and its relation to the current container.
- `readmodel`, `reducer`, `form`, `contribute`, `behavior`, `persona`, `authentication`, `onboarding`, `seed`, `design system`, `theme`, `ui profile`, `sample data`, `layout`, and screen and dialog templates offer their own members.
- At the top level, `domain`, `authentication` and `onboarding` are not offered again once the document declares them.

### Expand an empty command

On an empty line directly under `command <Name>`, completion lists the whole body as its first entry. The expansion is built from what the document declares:

- the identifier, when a concept named `<Subject>Id` is declared (for `AddProduct`, `productId ProductId identifier` needs a `ProductId` concept)
- the properties of the event the command most likely produces: a declared event whose name starts with the subject, otherwise the subject followed by the past tense of the verb (`AddProduct` gives `ProductAdded`)
- the `produces` of that event, with its `for` destination and property mappings, or `produces event` when the event is not declared

Pressing Enter after a block header indents one level, so the suggestion starts at the block's own indentation.

### Ghost text for structure

On an empty line inside a block whose next structure is missing, both editors show the structure the block most obviously needs as ghost text. Press Tab to accept it:

| Block | Suggestion |
| --- | --- |
| `command` with no `produces` or `handler` | the `produces` of the likely event, or the expansion above when the command has no properties yet |
| `specification` in a slice with a command | a `when` for the slice's command with example values, then a `then` for the likely event. A `given caller` with `authenticated` comes first when the command has an `authorize` |
| `form <Name> for <Command>` | a `field` for each property of the command |

Nothing is suggested inside a code fence, or when the block already has its outcome or the command it needs is not declared.

### Other extensions

The extension turns GitHub Copilot's inline suggestions off for `.play` files, so they do not compete with the language service. To bring them back, set `"github.copilot.enable": { "screenplay": true }`. It also registers the language's keywords with the Code Spell Checker extension, when installed, so words such as `readmodel` are not flagged. For `.play` files it turns word-based suggestions off.

## Dependency map

Choose **Map** in the board toolbar to see how modules and features depend on each
other. The map covers the whole application, even when the board shows only the
open file. Modules are columns with features inside; imported bounded contexts
appear on the right. Producers come first, so arrows point from consumer to producer.

Choose **Modules** or **Features** for the edges. By default, the map shows
**uses facts from**, **reacts to**, and **decides from**; check the other kinds to
include them. Edge labels count slice pairs. Select an edge to list the references
under each slice pair. Click a reference's source location to open its source.
Tab moves into the drawing; arrow keys move between nodes and edges, Enter selects,
and Escape clears.
Choose **Board** to return to the timeline; map selections do not highlight the board.

The selected node or edge, and its details, stay selected when you edit and the board
refreshes, as long as that item still exists. If it is gone, the selection clears.

### Highlight dependencies on the board

Click a slice, feature or module header on the board, or focus it and press Enter or Space, to select that scope. Its slices are marked **selected**; the slices they depend on, directly or through other slices, are marked **dependency**; the slices that depend on them are marked **dependant**; everything else is dimmed. Each mark has its own outline and a marker on the header, and is also announced in words, so it never rests on color alone. Links between the marked slices are drawn as arcs above the board, with dashed, thicker links where a dependency crosses a feature or module boundary. Dependencies use the same default kinds as the map (**uses facts from**, **reacts to**, **decides from**), whichever kinds the map has checked.

Select the same header again to clear the highlight. It also clears when an edit removes the selected scope, and a board narrowed to a folder or file still shows dependencies from the whole application but draws links only to slices it shows. With nothing selected the board is drawn as usual. Selecting on the board is separate from the map: map selections do not highlight the board.

## View options

The **View** button in the upper right of the board offers the view options Cratis Studio has:

- **Detail level**: **Full** draws each slice whole. **Overview** leaves out the specifications and the properties.
- **Properties** shows the properties of commands, events and read models.
- **Visualization**: **Arrows** connects slices with arrows, **Lines** with lines.

The choice is kept for you: every board, and every later session, opens with the view you last chose.

The collapse button on a module, feature or slice header folds it away while you look at the rest. It changes only how the board is drawn, never the model.

## Move between the board and the text

A `.play` file opens on the board by default. Use either of these to reach the text:

- **Show Source** in the board's title bar opens the text beside the board, so you can edit and watch the board follow.
- **Reopen Editor With…** › **Text Editor** shows the text in place of the board.

From a text editor, **Open Event Model Board** in the title bar, or in the Command Palette, goes back.

To always open `.play` files as text, add this to your settings:

```json
"workbench.editorAssociations": {
    "*.play": "default"
}
```

## Folder applications

A [folder of `.play` files](folders.md) is one application, and a file in it holds only its share of the model. When the file is inside a folder application, the board compiles the whole application and draws the file's share of it:

- The application is every `.play` file beneath the nearest folder that holds an `application.play`, which is the file the compiler writes at the root when it expands an application into folders.
- The search stays inside the workspace folder.
- Changes count wherever they are made: unsaved edits to any file of the folder, and files saved, created or deleted on disk.

What the file's share is depends on what it holds:

| The open file | The board shows |
| --- | --- |
| `application.play` at the root of the folder | The whole application |
| A slice file | Its slices |
| A feature or module file | The slices of the files it [imports](imports.md), and the slices other files place in the modules and features it declares |
| A file with no slice of its own, such as one that only declares concepts, types or policies | The whole application |

Every slice is drawn against everything the application declares, so a slice file's board has the same personas and events as the whole one. The problems listed above the board are the ones in the files it draws.

A file that is not inside a folder application is shown on its own - unless it [imports](imports.md) other files, in which case it is the root of an application and the board shows everything it imports.

## One application in the editor

The editor validates a workspace folder's `.play` files as one application, not file by file. A name declared in another file - an event, a policy, a concept, a query - is not reported as unknown, and a file an [import](imports.md) places in a module or feature is checked in that placement, so a focused file that holds only a `slice` validates cleanly. Import problems - a pattern that matches nothing, a file placed in two modules, an import cycle - are reported on the import that causes them. Unsaved edits count, and the folder is recompiled once a burst of edits settles.

Inside the quotes of an `import`, completion offers the `.play` paths of the workspace folder.

**Go to Definition** works across those files. On any name the model declares - a concept, policy, command, read model, query, screen, screen or dialog template, form, behavior, trigger, event and the rest - it opens the file that declares it, at the declaration. A name that is only referenced (`template ReviewDesk`, `authorize IsSpeaker`, `navigate to TalkList`) leads to its declaration, and a name no file declares leads nowhere.

Use **Outline**, breadcrumbs or **Go to Symbol in Editor** to navigate declarations in the current file. The outline follows indentation: modules contain features, features contain slices, and slices contain declarations such as commands, events and read models. **Go to Symbol in Workspace** searches declarations across indexed `.play` files, including unsaved edits. The Monaco language service also offers **Go to Symbol in Editor** for the current model.

An `authorize` expression is read the way the compiler reads it: `and`, `or` and `not` are operators and parentheses group, so only the policy names are checked against the declared policies.

## Strings files

A `.strings` file, the per-locale text a model [references with `$strings`](internationalization.md), is a language of its own in the editor. Comments, dotted keys, the `=`, the quoted value, `{placeholders}`, plural and select arguments (the argument name, its kind, each selector, and the `#` and `{name}` placeholders inside a branch) and escapes each have a scope, so the theme colors a key apart from its text and a placeholder apart from the words around it. The file carries the Cratis icon with a quotation badge in the lower right corner in the explorer and on its tab, so a strings file is told apart from a `.play` file at a glance. Line comments use `//`, and the editor closes a quote and a brace as you type.

## Inline events in the text editor

Completion offers `produces event` inside commands and `for`, typed mappings, tags, `description`, `documentation`, and rename-only `id` inside its body. Inline events appear in event-name completion, hover, Go to Definition, and the board just like standalone events. Extracting one into the same slice keeps its board identity.

Inlay hints show `for <identifier>` on an inline production that omits its destination. A legacy plain omission shows `for <new event source>` only when no production in the command resolves a destination. An explicit sibling can supply a legacy command-level default, so the editor suppresses the hint rather than guessing. Hints also disappear when destinations conflict or an inline identifier cannot be determined. VS Code's standard inlay-hint settings control their visibility. The Monaco language service uses the same destination analysis.

The editor reports mixed-source omissions, declaration collisions, forbidden inline generations and origins, reserved system metadata, malformed documentation and identity pins. Redundant pins are information diagnostics, not warnings. Keep `id` absent for new events. Highlighting and hover treat `id` and `documentation` as directives only at the start of an event-body line with directive syntax; properties named `id` and projection keys such as `key id` remain names. Trailing comments and fenced prose do not change destination analysis.

## Optional values and quick fixes

Write `optional` after the type, as in `note String optional` or
`lines InvoiceLine[] optional`. Completion suggests this spelling and hover explains
that it allows the whole value to be absent. A property or type named `optional`
remains a name, not a keyword.

The [compatibility spelling](types.md#compatibility-note) receives information
diagnostic `PLAY0479`, marked deprecated rather than a warning. Use the lightbulb
to migrate one occurrence, or the document action to migrate all occurrences.
The fixes change only the spelling, retaining comments and spacing. They reparse
the current buffer and verify that its meaning is unchanged before offering edits.
Nothing is saved automatically. Stale buffer versions are refused. Monaco provides
the same verified fixes; neither editor needs a .NET process.

## Compliance marker quick fixes

Repeated compliance markers on a concept header receive Warning `PLAY0653`.
Use **Remove duplicate compliance markers** to remove later tokens with the same
wire identity (`personal` counts as `pii`). This occurrence-only action keeps the
first spelling and preserves body settings, notes, comments and line endings.

Legacy `@pii`, `sensitive` and `@sensitive` spellings receive information diagnostic
`PLAY0565`, marked deprecated. Use the per-line lightbulb action **Use bare pii and
secret compliance markers**, or **Use bare pii and secret throughout this document**
(`source.screenplay.migrateCompliance`) to migrate every legacy line in the buffer.
The repairs preserve quoted reasons, comments, spacing and line endings, and verify
that reparsing preserves the syntax and removes the selected diagnostics. Nothing
is saved automatically, and stale buffer versions are refused. Monaco offers the
same verified actions without a .NET process.

## Agents quick fix

To add a starting read-only allowlist, invoke **Quick Fix** on the first line of
an application-scope `.play` file and choose **Insert suggested read-only agents
block**. See [the agents suggestion](agents.md#start-with-an-editor-suggestion)
for eligibility and authorization warnings.

## Event quick fixes

The lightbulb in VS Code and Monaco also offers this occurrence-only action:

| Diagnostic | Action |
| --- | --- |
| `PLAY0471` | **Remove the redundant event id** deletes the complete `id` line, including its indentation and line ending, for inline or standalone events. A trailing comment prevents the action; move the comment to its own line first. |

Redundant id removal works in placed and multi-document applications.
It reparses the edited buffer and verifies that only the intended syntax changes
and the diagnostic disappears. Analysis is cached for the current document version;
range requests return every eligible intersecting occurrence, verifying the
independent recipes together rather than reparsing per marker. Stale edits are refused.

## Appearance quick fix

The lightbulb in VS Code and Monaco offers **Move the appearance values into theme '&lt;Name&gt;'** on each deprecated `accent`, `corners` or `font` line (`PLAY0929`). One action covers the whole `appearance` block, as the C# workspace repair does:

- The theme is the profile's own `theme`, or the design system's default theme, and it must implement the design system.
- `accent` becomes an `accent` palette entry (an identical entry is kept; a different one refuses the action). `corners` becomes `radius.control` (`sharp` is `2px`, `default` is `6px`, `round` is `12px`) and `font` becomes `font.sans`. A value the theme already sets wins, and the design system must declare the token.
- The three lines are removed, and the `appearance` block goes with them unless it still holds a color scheme.

Monaco edits the theme in whichever open model declares it. VS Code offers the action only when the application is a single file; in a multi-file application use the C# repair.

## When the model has errors

The board draws everything that could be read, so a typo in one slice does not empty it. The errors are listed above the board. Select one to open the file at its line.

The board uses the extension's [TypeScript compiler](typescript-compiler.md),
which parses the model but does not run the C# compiler's semantic checks. A model
that draws can still be rejected by the [CLI source check](tool.md#verify-your-files).
Use editor diagnostics while changing the model and the CLI to check saved source.
Neither a drawn board nor a clean source check proves that specifications pass.

The text editor also reports `PLAY0478` as information when a plain production
omits `for` and its command has an identifier. This is advice, not a new routing
default. Monaco keeps this advice-only behavior. VS Code can optionally use the
C# repair transaction below; neither editor tries to prove routing safety in
TypeScript. The [MCP repair workflow](mcp/authoring-tools.md#fix-a-diagnostic)
remains available separately.

## Rename and find references

In the text editor, use **Find All References** (Shift+F12) on a declaration or
reference to see where that name is used. Both this command and **Rename Symbol**
(F2) use the configured C# server, not the local TypeScript language service.
Set up the [saved-file C# repair bridge](#preview-saved-file-c-repairs) with a
server that exposes `read-occurrences` and `propose-rename`. Save or discard edits
in the model root before using either command; the extension never autosaves.

Press F2 on a declaration or reference, including a segment of a qualified name,
and enter the new name. F2 opens the same source and identity review as the
Screenplay rename command. Nothing changes until you choose **Screenplay: Apply
Reviewed C# Repair** and confirm. If C# refuses the rename, the editor shows its
reason.

These commands are not available in browser Monaco or in Cratis Studio.

## Preview saved-file C# repairs

This **opt-in** bridge offers `PLAY0166` (declare a missing produced event),
`PLAY0478` (explicitly route to the command identifier), `PLAY0516` (reorder the
authored timeline), `PLAY0661` (supply missing command-read key parts), `PLAY0664`
(remove a redundant production route) and `PLAY0469` (remove an inline identifier
payload). `PLAY0478` changes routing and `PLAY0469` changes the event contract;
neither is cleanup. The `PLAY0469` review lists the semantic addresses the repair
retires, it is never applied in bulk, and Apply stays an explicit second step. C#
decides eligibility across the physical application. See [Rename and find
references](#rename-and-find-references) for the editor's reviewed rename workflow.
Local `PLAY0471` and `PLAY0479` fixes remain unchanged.

The editor offers a repair only when the connected server lists it in
`repair-capabilities` with the contract the editor implements. A server that does
not list `PLAY0469`, `PLAY0516`, `PLAY0661` or `PLAY0664` still works and simply
does not offer that repair.

Install a compatible server yourself using the [repair server setup](mcp/install.md#repair-capable-server-setup).
The server must expose repair contract v1, including pinned evidence and structured
failures. Servers without the pinned `PLAY0166` and `PLAY0478` actions are refused, not downgraded. A CLI version alone does not
prove compatibility: capability support must be released in the server and included
in the CLI or bundle you install before that distribution is compatible.

In **User settings**, configure the absolute executable and one existing physical
model directory inside your trusted filesystem workspace. For a complete unpacked
native bundle, replace the placeholders with absolute paths for your operating system. VS Code settings do not
expand them for you:

```json
{
    "screenplay.repairs.enabled": true,
    "screenplay.repairs.executable": "<absolute-path-to-unpacked-bundle>/server/Cratis.Screenplay.Tool",
    "screenplay.repairs.arguments": ["mcp"],
    "screenplay.repairs.modelRoot": "<absolute-path-to-your-model>"
}
```

On Windows, use the binary's `.exe` path with JSON-escaped backslashes. For an
installed `screenplay` tool, use its absolute executable path and `["mcp"]`. For
`cratis`, use its absolute executable path and `["screenplay", "mcp"]`. The model
root is appended as **one argument**; do not put it in the prefix or add shell
quotes. Workspace/folder overrides are refused even if they match User settings.
The executable must be outside every open workspace folder, links included, because
a branch switch could replace a binary in your checkout before you review it. Move
such a binary elsewhere and update the setting.
A remote extension host needs its own compatible native installation and paths
on that host; a local binary cannot serve it. If no compatible binary exists for
that host's OS/architecture, use local native VS Code instead. Browser and virtual
workspaces cannot run this bridge. The VSIX contains JavaScript only;
it does not download a server, install .NET, invoke Docker or run an AI agent.

1. Save or discard changed buffers yourself, including sibling `.play` files,
   attachments and `.screenplay` metadata, even associated unsaved (untitled) files
   whose destination is under the root. An unassociated untitled document has no
   provable destination: save or close it before repair. Proven outside-root
   associated documents do not block repair. The extension never autosaves.
2. Run **Screenplay: Discover Saved-File C# Repairs**. This explicit command also
   explains trust, executable, dirty-buffer and contract refusals. Saved-source
   C# diagnostics use a separate collection; dirty-buffer local diagnostics remain.
   For example, the local compiler can flag an unsupported navigation logo URL
   (`PLAY1230`); the bridge can also report an unavailable [model asset](navigation.md)
   (`PLAY1231`) from the saved workspace.
3. Select the C# lightbulb action at the server-attributed occurrence. Consent to
   canonical formatting for every touched document, then wait for the complete
   read-only source **and identity-state** previews. Discovery and proposals write
   nothing. Incomplete or oversized review disables Apply (16 MiB combined bytes,
   at most 64 changed source documents). Metadata views are bounded to 10,000
   items and 16 MiB each.
4. Review every diff and the summary: routing consequences, byte hashes/BOM/line
   endings, authoring diagnostics and executable readiness. Readiness describes
   the compiler's executable subset, not implementation execution or runtime
   confirmation. Switch tabs and scroll the read-only diffs at your own pace;
   dismissing the nonmodal notice keeps the review. The summary retains the root,
   proposal, source revisions and evidence pins. Choose **Screenplay: Apply
   Reviewed C# Repair** from the Command Palette, editor title or status bar,
   then confirm **Apply**. Only that command opens final confirmation. Canceling
   confirmation keeps the review; **Screenplay: Discard C# Repair** releases it.

When C# returns a refusal, **Inspect conflict details** opens its structured
failure, conflict kinds and diagnostics in a read-only view. A refused operation
has no Apply authority. A definite server refusal **after dispatch** is treated
conservatively as an uncertain Apply outcome too; its nested failure kind remains
available in conflict details and inspection.

Each approved root has one persistent connection and one Node recursive watcher
on the extension host, alongside VS Code and buffer observers. The actual host
must support recursive `fs.watch` (Linux requires Node 19.1 or newer); setup-tool
Node versions do not establish the embedded runtime. Registration failures,
including watch-resource exhaustion, refuse repairs with `WatchUnavailable`;
there is no silent VS Code-only fallback or automatic retry. Local language
assistance and read-only recovery inspection remain available. Linux can allocate
per-entry kernel watches even though the connection owns one watcher object.

Opening a clean saved root document does not invalidate an active review; the
server still verifies disk bytes at Apply. Dirty or untitled root buffers remain
refused.

Every root notification immediately invalidates review, including ordinary child
creation, deletion, atomic replacement and the repair's own writes. With a healthy
watch on the same approved physical root, fresh C#-validated discovery does not
restart the connection. The watcher captures native device/volume and inode/file
identity using BigInt; it checks root identity and nonlinked path components after
notifications and before granting new authority. Missing, replaced, linked or
unprovable roots, reported watcher errors (including overflow) and unexpected
closure latch `WatchInvalidated` and require deliberate reconnect through
**Screenplay: Discover Saved-File C# Repairs**. An unavailable or zero native file
identity is refused, never replaced with a lexical-path comparison. On Windows,
zero volume identity is also refused: libuv can report zero when native volume
information is unavailable, indistinguishable from a genuine zero serial. These
filesystems have limited support (`WatchUnavailable`), not working editor repairs;
use a supported host/filesystem exposing provable native identity. Unix device zero
is not this Windows sentinel and is not refused merely for being zero.

These bounded root checks do not scan content. Watching never writes readiness
probes, ignores filenames or suppresses self-writes, and does not prove that all
filesystem changes have been delivered; Node does not report every possible event
loss. C# still checks exact source, catalog, state and frozen base/candidate
evidence. These actions are never preferred, fix-all or on-save.

Concurrent provider and manual discovery share one validated read only within the
same connection, invalidation epoch and saved-buffer decision. Cancelling one
consumer does not cancel another; the underlying read keeps its transport deadline.
Invalidated results cannot issue fresh tokens. Review, Apply and uncertain recovery
are not shared or queued as discovery; finish the review or inspect the outcome
before asking for another operation.

Root/configuration changes retire the old connection and watchers. A dispatched
Apply keeps its process until the outcome is known; replacement proposals stay
blocked during that interval. Notifications from its own installation invalidate
review but do not cancel Apply. Verified installation remains installed even if
watching subsequently requires reconnect; buffer reconciliation is separate.
Dispatch itself sets a reconnect barrier, without waiting for filesystem events:
no new repair authority is available until the outcome is classified and you
choose **Screenplay: Discover Saved-File C# Repairs** to reconnect. A replaced root
cannot be inspected as though it were an uncertain transaction's original root.

Apply writes outside the editor and is **not normal editor Undo**. Use an exclusive
writer while applying. Journaled rollback does not guarantee crash-atomic visibility
across files. After verified installation, the extension observes ordinary
saved-buffer reloads for five seconds. If an editor still shows old content, or you
type after dispatch, it reports **Disk repair installed; editor synchronization
pending**. That is a successful disk installation with pending editor reconciliation,
not an Apply failure. Dirty buffers are preserved. Further proposals, including
explicit reconnects, stay blocked until affected buffers actually match the reviewed
content or VS Code disposes the affected models. Closing a tab does not guarantee
model disposal; reopening can return the same cached old text. A closed cached
model still counts toward the reconciliation barrier.

You can independently choose VS Code's **File: Revert File** to reload a clean
stale file. Focus that exact plain file editor, with no other Open Editors selection,
and check that it is clean. Revert is a native user action, not a repair action or
permission granted by Apply consent. It can overwrite changes typed while it runs;
do not type during it or use it on a dirty buffer whose changes you need. Verify the
actual text against the installed content, then deliberately choose **Screenplay:
Discover Saved-File C# Repairs**. The extension never invokes Revert automatically,
autosaves buffers or replays Apply.

Cancellation discards queued reads or drains an in-flight read within its deadline.
Once Apply is dispatched, a timeout, disconnect or any failure, including a
definite server refusal, means the client treats the outcome as **uncertain**, not
“cancelled without changes.” It never retries automatically.

To resume without reloading the window:

1. Run **Screenplay: Inspect C# Repair Identity and Recovery State** for the
   uncertain root. The result opens as a read-only `screenplay-repair` JSON view,
   not an untitled buffer. It shows retained identity/recovery state and the
   structured uncertain Apply failure. Inspection itself does not recover or
   authorize another Apply.
2. Inspect the workspace on disk and follow the [recovery guide](mcp/recovery.md)
   (`Documentation/screenplay/mcp/recovery.md`). Preserve unsaved typing yourself.
3. Choose **Screenplay: Resume repairs after inspection**, available only while
   an uncertain-outcome block exists. Confirm the modal acknowledgement that the
   previous outcome was uncertain and that you inspected the workspace and followed
   the guide. Declining leaves the block in place.
4. Discover repairs again. Resume disposes the retained connection; the next action
   starts a fresh, revision-checked session. No old Apply, token or review is reused.
   Dirty-buffer and other normal repair guards still apply.

Resume requires a successful read-only inspection for **this recovery in this
window session**, against the retained physical root identity. It rechecks that
identity before and after consent. A replaced root cannot pass inspection or resume,
including when replacement happened after inspection. Reload the window, review the
new root and deliberately configure/discover it instead; reload does not recover
the previous transaction.

## Migrate a document to a new version

**Screenplay: Migrate document** rewrites the open, saved `.play` document from an earlier Screenplay version - it asks
which - through the same `screenplay mcp` bridge, and replaces the editor text with the result as an undoable edit. What
changed and what needs review go to the **Screenplay migration** output. See
[Migrate a model to a new version](migration.md#migrate-from-vs-code).

## C# completeness checks

The [completeness checks](completeness.md) are opt-in and the editor's own validation does not compute them; several
are C#-only. With the repair bridge above configured, run **Screenplay: Run C# Completeness Checks** from the command
palette. The extension asks the same `screenplay mcp` server for every completeness check, pages through the results
against one pinned source revision and shows them in their own problem collection, labelled **Screenplay C# check**.
It starts no server of its own: when the bridge is disabled or unconfigured you get one message and nothing runs.

A finding describes the saved file. Editing a document clears its findings, a document with unsaved edits shows
none, and a stale revision, a changed setting or model root, or a closed connection clears them all. Run the command
again after saving. Set `screenplay.verdicts.onSave` to `true` in User settings to rerun the checks a moment after
every save; failures there are only logged. If the model has errors the checks are skipped and the command says so.
The same run also reads the server's executable diagnostics, which come from the semantic binder, and shows PLAY0546 in the same collection. If the model does not bind, the server refuses that read, or a repair review is open (reopening the workspace would discard it), PLAY0546 is simply absent while the other findings still appear.

A finding about the whole application, such as PLAY0537 reporting that no screen is reachable because the model has no navigation entry point, has no file or line of its own; it appears on the first line of the model's root file (the first `.play` file in the model root, alphabetically).

## Theme

The board is drawn in its dark theme whatever your color theme is. Its labels are colored for a dark surface, the same as in Studio's viewer, and would be unreadable on a light one.

## Develop the extension

From the repository root, build the packages the extension bundles, then the extension:

```shell
yarn install
yarn workspace @cratis/screenplay-compiler build
yarn workspace @cratis/screenplay-event-models build
yarn workspace @cratis/screenplay-language build
yarn workspace @cratis/screenplay-views build
yarn workspace screenplay build
```

Press **F5** in VS Code to start an Extension Development Host with the extension loaded, and package a `.vsix` with `yarn workspace screenplay package`. The board's page is `Source/Screenplay/VSCodeExtension/Webview`, a React application bundled with the extension. It renders `@cratis/event-models` under a content security policy that allows no `eval`.

The ordinary `yarn workspace screenplay test` suite uses a VS Code stub for local
editor tests. Build the C# tool, then run `yarn workspace screenplay test:repair-process`
for the real subprocess gate; it fails rather than skips when the tool is missing.
Set `SCREENPLAY_REPAIR_SERVER` to an absolute compatible binary if you are not using
`Source/DotNET/Tool/bin/Debug/net11.0/Cratis.Screenplay.Tool` (`.exe` on Windows).

For native extension-host tests, run `yarn workspace screenplay build:test-host`,
then `yarn workspace screenplay test:host` with `VSCODE_EXECUTABLE_PATH` pointing to
your installed native VS Code executable. The standard `@vscode/test-electron`
harness uses synthetic models and host data on the native physical temporary
filesystem (including short socket paths). It retains location manifests and
native logs under `.ai-work/`; it never downloads a runtime locally. Set
`SCREENPLAY_REPAIR_VSIX` to an absolute packaged VSIX to install and test that
artifact in isolation rather than the development extension. The production
extension must resolve from that installed package; the test driver is separate.

The scoped **Native editor repairs** CI workflow runs the real subprocess gate
and installed-VSIX host gate against self-contained servers on Linux, Windows
and macOS. It explicitly provisions pinned native VS Code with the existing
`@vscode/test-electron` dependency; Linux runs `xvfb-run --auto-servernum yarn
workspace screenplay test:host`. A failing or unavailable safety case fails the
lane, rather than silently skipping it. When Windows exposes ambiguous zero-volume
identity, the lane instead requires actual installed-client `WatchUnavailable`
refusal with no server discovery or Apply; it does not claim working repair support.

The host suite requires switching and scrolling actual source and identity diffs
before invoking the contributed Apply command. Its assertions require notification
dismissal, explicit discard,
associated untitled source/attachment/state refusal before discovery and after
review, exact-byte installation, truthful bounded saved-buffer synchronization or
pending warnings, blocked proposals while pending, a separately chosen native
**File: Revert File** action on an unambiguous clean target, exact-text verification
within five seconds, deliberate installed refresh and controlled post-dispatch
dirty-buffer preservation. No typing occurs during the separate user Revert phase;
the post-dispatch race tests product buffer preservation without Revert. The direct
RPC suite covers server transaction behavior on a separate physical root, without
requiring cached-model disposal or counting pending text as reloaded. Installed
command tests separately require the real client reconciliation UI and authority
barriers. These are required safety cases, not a claim that a native run completed
them: an early failure leaves later cases unverified. Backend reload lag alone is
not a failed installation, but neither is it silently counted as synchronization.
Native shutdown logs must contain no disposed-resource exception after a real
read-only inspection is left pending. Dialog replies and the timing of the real subprocess
reply are controlled. Human keyboard/mouse modal interaction and uncontrolled
keyboard race timing are **not** exercised by these tests; do not describe them
as manual native coverage. The harness records `process.versions` inside the
actual extension host. The launcher prepares all baseline fixtures before host
startup. Safety does not depend on watcher delivery: a changed-but-unnotified
refusal case suppresses native notification forwarding with a clearly labelled test
seam, then changes an unopened admitted `.play` file, the identity state or a
referenced attachment after a real review. The real C# server must refuse the
single dispatched Apply with the nested `DiskDrift`, `IdentityStateDrift` or
`RepairEvidenceDrift`, leaving the externally changed bytes untouched, installing
nothing, retaining the unknown-outcome barrier and never retrying. Each such case
runs in its own approved host lifetime. Whether the platform's native recursive
watcher delivers a nested modification, creation or deletion is reported
separately as a notification diagnostic and never gates a safety case. The test
driver also observes actual installed provider entry and holds a real C# discovery
response to exercise concurrent provider/manual reads, independently of watcher
delivery. Actual root replacement must require reconnect. Lost-response cases hold
the genuine server-generated Apply response, verify the exact installed bytes and
only then lose that response; no success is ever synthesized. Filenames are test
attribution only, never product authorization. No repeated probes, simulated
callbacks or harness-only watcher stand in for the product. CI lane definitions
alone do not establish a platform
pass: run each native lane before claiming that platform is verified.
