# Screenplay Language

Language support for the Cratis **Screenplay** DSL — the modeling language that describes a complete bounded context (events, commands, queries, projections, screens, automations, authorization, validation, constraints, and concepts) in a single declarative `.play` file.

![The editor adds an OrderConfirmationSent event to the Commerce model. The adjacent event-model board updates to include its orange card.](https://raw.githubusercontent.com/Cratis/Screenplay/main/Documentation/screenplay/images/vscode-live-edit.gif)

*Extension 4.48.1 in code-server. The edit adds an event declaration, not an event
emitted by the command. Newer versions focus the board on the open file's slices.*

## Quickstart

1. Run `code --install-extension cratis.screenplay`.
2. Open your model's folder, then a `.play` file to see the board.
3. Choose **Show Source** to edit beside the board and watch it redraw.

[See your event model](https://www.cratis.io/screenplay/see-your-event-model/) ·
[VS Code guide](https://www.cratis.io/screenplay/vscode/) ·
[Language documentation](https://www.cratis.io/screenplay/)

The board visualizes the model; it does not execute commands or specifications.
Use the [compiler](https://www.cratis.io/screenplay/tool/) to validate your model;
a board that draws is not proof that every semantic check passes.

## Features

- **The event model board** — a `.play` file opens on the Cratis event model board, the board Cratis Studio draws, and redraws as you edit. A file inside a folder application shows its own share of it, drawn against everything the application declares: a slice file its slices, a feature or module file the slices it imports or that are placed in what it declares, and the folder's `application.play` the whole application. A file with no slice of its own, such as one that only declares concepts or types, shows the whole application. **Show Source** opens the text beside the board, and **Open Event Model Board** goes back.
- **Syntax highlighting** for all Screenplay constructs, slice types, concept attributes (`pii`, `personal`, `secret`), and context variables (`$context.*`, `$env.*`).
- **Embedded language highlighting** — inline `csharp`, `java`, `typescript`, `react`, `html`, and `sql` blocks between triple backticks are highlighted with their own grammars.
- **Sub-language highlighting** for the Projection Declaration Language (PDL) inside `projection` blocks and the Change Data Capture Language (CDL) inside `capture` blocks.
- **IntelliSense** — context-aware completions for constructs, clauses, and in-scope symbols: policies after `authorize`, events after `on` and `produces`, `may produce`, `file`/`csharp` after `handler`, concepts and primitives in type positions, and resolvable module/feature targets after `depends on`, nearest scope first, excluding targets already declared across workspace files.
- **Hover documentation** for keywords, concepts, policies, and events.
- **Go to Definition** for any name a model declares - a concept, policy, command, read model, query, screen, template, behavior or event - in whichever file of the folder application declares it, as well as for reactions, event sources and operations.
- **Find All References** (Shift+F12) and **Rename Symbol** (F2) — use the configured Screenplay C# server on saved files. Rename opens a review; nothing changes until you choose **Apply Reviewed C# Repair** and confirm.
- **Diagnostics** — unknown slice types, unknown primitive types, references to undeclared policies and events, tab indentation, and unclosed code blocks.
- **Quick fixes** — the lightbulb offers reviewed fixes for diagnostics, such as converting inline JSON to the block form, and **Migrate document** (`screenplay.migrate`) applies a migration to the whole file. Invoke **Quick Fix** on the first line of an application-scope `.play` file to [insert a suggested read-only `agents` block](https://www.cratis.io/screenplay/agents/#start-with-an-editor-suggestion). C# repairs found in saved files are applied or discarded with **Apply Reviewed C# Repair** and **Discard C# Repair**.
- **MCP server** — the `screenplay` tool also runs an [MCP server](https://www.cratis.io/screenplay/mcp/) that lets an AI assistant explore and edit the same model.
- `.play` files carry the Cratis icon in the explorer and editor tabs.
- **Strings files** — `.strings` files (the per-locale text a model references with `$strings.<key>`) are highlighted: comments, dotted keys, the quoted value, `{placeholders}` and escapes. They carry the Cratis icon with a quotation badge in the lower right corner, so they are told apart from `.play` files in the explorer.

## Format `.play` files

Use **Format Document** to apply the same layout as `screenplay format`. To format when saving, enable `editor.formatOnSave` for `[screenplay]` in VS Code Settings. If the formatter cannot verify that its edit preserves the file’s tokens and syntax, it leaves the file untouched and shows the reason in the status bar.

## Board spacing and text size

The event model board starts with **comfortable** spacing and **medium** text. In VS Code's User Settings, choose:

- `screenplay.eventModelBoard.density`: `compact`, `comfortable` (default), or `spacious`.
- `screenplay.eventModelBoard.textSize`: `small`, `medium` (default), or `large`.

These are user preferences, not workspace or model settings: they are not written into `.play` files and apply across open boards and later sessions. Changes in Settings update open boards immediately. Text size is independent of density and canvas zoom. Compact is available when fitting more on screen matters; the default gives the model more room. Invalid settings fall back to comfortable spacing or medium text without resetting your existing View choices. Changing Properties, detail level, or connections in the board's View menu keeps your spacing and text size.

This increment changes only the VS Code board. MCP overview defaults remain unchanged for a later increment.

## Development

From the repository root, build the packages the extension bundles, then the extension:

```shell
yarn install
yarn workspace @cratis/screenplay-compiler build
yarn workspace @cratis/screenplay-event-models build
yarn workspace @cratis/screenplay-language build
yarn workspace screenplay build
```

Then press **F5** in VS Code to launch an Extension Development Host with the extension loaded.

To produce a `.vsix` package:

```shell
yarn workspace screenplay package
```

## Structure completion

On an empty line inside a block that has no content yet, the extension suggests the structure the block most obviously needs as ghost text: the `produces` of a `command`, the `given`/`when`/`then` skeleton of a `specification`, and a `field` per command property in a `form`. Press Tab to accept.

The extension turns GitHub Copilot's inline suggestions off for `.play` files, so they do not compete with the language service, and registers the language's keywords with the Code Spell Checker extension when it is installed. Re-enable Copilot with `"github.copilot.enable": { "screenplay": true }`.
