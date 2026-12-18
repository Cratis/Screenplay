---
title: Editor diagnostic support
description: Cratis Screenplay editors use TypeScript for local checks; the C# compiler validates the whole application and executable readiness.
---

A clean editor buffer is not a compiler verdict. Monaco and the VS Code extension use the [TypeScript compiler](typescript-compiler.md) for local syntax and selected authoring checks. The [C# compiler and CLI](tool.md) remain the authority for whole-application validation and executable readiness.

The diagnostic catalogues share the C# names and codes. A catalogue entry does not promise that the TypeScript compiler runs that check.

## Shared checks

| Codes | TypeScript and editor support |
|---|---|
| PLAY0273 (read-model members) | Both compilers reject known read-model shapes used as member types outside the value-type namespace. Monaco and VS Code show the shared error once, preserve assembled compiler locations and suppress competing generic unknown-type warnings at that member. Top-level composites are resolved after file composition. Undeclared member names are not rejected at compile time. A slice-local `type` is skipped with Warning PLAY0029 at its header; referencing it fails semantic binding (`screenplay specs`) with PLAY0273 at the member, as does any name outside the value-type namespace. Semantic binding remains a C# check. See [member value types](readmodels.md#member-value-types). |
| PLAY0530, PLAY0531 | Opt-in data-binding completeness (`data-bindings`, `PLAY0530` or `PLAY0531`): conflicting visible screen bindings and query return-type/cardinality mismatches. The TypeScript `completenessDiagnostics` API computes these after error-free compilation. Both editors preserve supplied findings; ordinary validation does not request completeness checks. |
| PLAY0574–PLAY0576, PLAY0602–PLAY0606, PLAY0652 | Opt-in persona (`personas`), processing-purpose (`purposes`) and reaction-privilege (`privilege`) completeness. The TypeScript `completenessDiagnostics` API computes these after error-free compilation; each diagnostic-code alias selects its whole check, and `all` includes them. Both editors preserve supplied warnings and Information findings; ordinary validation does not request completeness checks. |
| PLAY0803 | Both compilers and local editor validation warn about exponential ambiguity in admitted `matches` patterns, with the same subexpression, location and suggestion. Analysis silently skips patterns above 256 expanded positions or 500,000 construction/edge-pair steps; it does not check polynomial ambiguity. |
| PLAY0804, PLAY0805 | Both compilers report an `anonymous` policy condition that is combined with another condition or negated; the editor shows the compiler's diagnostic. PLAY0806 and PLAY0807, an anonymous policy sharing a gate, are reported by the C# compiler. |
| PLAY0667–PLAY0671 | Enum numbering syntax, uniqueness and int32 bounds. PLAY0671 is an opt-in completeness Information hint for unnumbered enums used by event properties; editors preserve it when supplied with completeness diagnostics, but ordinary validation does not report it. Numbering is opt-in through a refactoring, not an automatic correctness repair. |
| PLAY0663–PLAY0665 | Command-only production routes, redundant overrides, and observer filter syntax, source/stream resolution and event-only triggers. |
| PLAY0660, PLAY0662 (shape checks) | Read-model key modifiers and key-part types; `by` block arity and duplicate names. Scoped lookup resolution remains a C# check. |
| PLAY0647–PLAY0649 | Reaction `runs as` syntax, gated invocations without identity and unused identity. Both editors forward the TypeScript checks; declared identity suppresses PLAY0557. PLAY0650–PLAY0651 are C# bound-gate analyses, and PLAY0652 is the opt-in `privilege` completeness finding. Supplied C# findings are preserved. |
| PLAY0633–PLAY0646 | Identity declaration, source, duplicate-name, built-in-name and keyed-query/type/authorization checks. Both editors forward these checks from the assembled TypeScript model; caller detail paths are completed and validated alongside token built-ins. The C# binder admits scalar command event mappings in v81 and reports PLAY0268 for other executable reads. |
| PLAY1237 | Both editors report a declared detail used in a policy, row filter, availability gate or provide source. Use a token claim when deciding access. |
| PLAY1238–PLAY1239 | Update-only projection handlers need a single event with an inline payload key and belong directly under the projection. |
| PLAY0514, PLAY0515 | Projection target and personal identifier checks. Both editors preserve compiler diagnostics. |
| PLAY1142 | A projection or reducer copies a `secret` concept into a read-model property. Both compilers report it; both editors forward the TypeScript check. |
| PLAY1148 | A `tag` or `no tags` expectation is misplaced, repeated, mixed or not a literal. Both compilers report it. |
| PLAY1220 | Both compilers warn about host-language operators or calls outside inline code and capture backtick guards. Monaco and VS Code show the shared warning. There is no automatic repair: the intended rule or inline implementation must be authored explicitly. |
| PLAY1228 | Both compilers report a toolbar `choose` line that names an unknown or generated command input, and the editors show it. There is no repair. |
| PLAY1229 | Monaco and VS Code offer two quick fixes for an input both chosen and bound on the same toolbar action item: remove the `choose` line or remove the matching `parameter` line. Neither alternative is preferred. |
| PLAY0518, PLAY0519, PLAY0520, PLAY0526 | Typed-example syntax, duplicate assignments, type resolution and non-event example routes. The TypeScript compiler emits the same declared arguments as C# for these checks. Example kind mismatches and semantic example values remain C# checks. |
| PLAY0341–PLAY0344 | Guarded-action syntax. Both editors preserve compiler diagnostics. |
| PLAY0345–PLAY0348 | Scoped validation of guarded screen actions and guarded interaction alternatives (`on click`, `double click` and `select` with `when` branches, including named behaviors at each `uses` site): nearest data subject, nested field paths, command argument properties and collection cardinality, and provable shadowing with a 64-disjunct expansion cap. Unknown or ambiguous shapes remain undecided. Monaco forwards these checks for buffers; VS Code also resolves declarations across workspace files compiled together. |
| PLAY0834–PLAY0851 | State machine and workflow declarations, graph reachability, outlets, expiry, and references to declarations and read-model properties. Both editors forward these findings; references resolve against the assembled documents when available. |
| PLAY0391 | A unique constraint names a missing direct event field. Checks declared events across all generations, including inline events and merged files. Unknown/imported events, dotted paths and removed-generation fields remain undecided here. |
| PLAY0478 | Information advising an explicit destination for plain event productions when there is exactly one required scalar command identifier. Operations, inline events, conditional productions and explicit destinations are excluded. Advice does not change routing. |
| PLAY0465 (query-error shape) | Exactly one actionless query and one error, without results, no result, denial or other outcomes. Both editors forward the shared shape check; ESM v18 admission and concept-rule execution remain native C# checks. |
| PLAY0453 | Malformed read-model absence assertions in `numbers exact` mode. Legacy numeric mode deliberately skips malformed `then no readmodel` assertions without a diagnostic, preserving its existing parser behavior. |
| PLAY0607–PLAY0620, PLAY0687, PLAY0694 | Public/private event boundaries on the assembled model: scoped operational inputs and outputs, imports, seeds, direction, exactly one local public output type, event-target projections and reducers, and `source events` captures, including captures whose events come from several origins. Both editors forward these diagnostics. Unresolved and ambiguous references remain unclassified; legacy Translate slices without public metadata retain inbound behavior, and PLAY0694 warns when such a slice reacts to an event its own capture appends. Event-target projections and `source events` captures are checked like any other operational edge. These checks do not admit public events for execution. |
| PLAY0538–PLAY0545 | Refusal-branch and no-event assertion syntax, scoped constraint resolution, selector coverage, refusal-value scope and types, and redelivery observer/occurrence matching. Monaco forwards these diagnostics for buffers; VS Code also reports them for files compiled together in a workspace folder. Redelivery and explicit no-event assertions execute from ESM v17; refusal branches and `$refusal` values execute from ESM v19. |
| PLAY0621, PLAY0625 | Malformed `exposure` and `instance` declarations. Both compilers report them. |
| PLAY0167, PLAY0295–PLAY0299 | Unknown policy references, `$eventContext` paths and unresolved dynamic dictionary keys. Monaco and VS Code report these through local line validation (`validateLines` from `@cratis/screenplay-language`), not through the TypeScript compiler. |

Compiler diagnostics expose the [declared argument contract](diagnostics.md#for-tool-authors). The Monaco marker API and VS Code diagnostic API have no general diagnostic `data` field; their diagnostic codes stay unchanged. The displayed message includes the [valid form or hint](diagnostics.md#valid-forms), when available. An unknown type with a verified suggestion can be replaced using a quick fix.

Shared invalid-source cases live in `Source/Screenplay/Compiler/Conformance/diagnostics.json`; both compilers are checked against their codes, lines and order.

## C#-only checks

These checks are not computed by the TypeScript compiler or by the editors' ordinary validation:

| Codes | Why the C# tool is required |
|---|---|
| PLAY0521–PLAY0525, PLAY0351 | Example name collisions, kind mismatches, value admission, complete step fixtures and missing read-model identifiers. PLAY0524 includes the authored specification path, step keyword, authored step index, missing property and effective type, plus example and case names when applicable. These arguments are available through C# and MCP, not ordinary local editor validation. |
| PLAY0666 | Warns when a reaction or reducer filter excludes every statically known producer's effective route. Handlers and foreign origins remain unknown. |
| PLAY0690 | Compares known nominal producer destinations with reducer-backed instance queries, or warns about several identity domains in one reducer. Unknown provenance suppresses the comparison. Both editors preserve supplied native warnings; local TypeScript validation does not compute them. |
| PLAY0661, PLAY0662 (scoped checks) | Resolve declared read-model keys and require complete compatible single-instance lookups across reads, queries, screens, forms and absence fixtures. |
| PLAY0532–PLAY0537 | Opt-in [completeness checks](completeness.md), selected through CLI `--check` or MCP `checks`, after error-free whole-application compilation. The TypeScript completeness API supports data bindings (PLAY0530/PLAY0531), personas (PLAY0574–PLAY0576), purposes (PLAY0602–PLAY0606), privilege (PLAY0652) and enum pinning (PLAY0671), including their diagnostic-code aliases and `all`; the remaining checks are C#-only. PLAY0536 is blocked on TypeScript interaction/behavior syntax: `Syntax/Screens.ts` retains only `on`/`uses` markers, without event or behavior names. These are not ordinary parser warnings. |
| PLAY0546 | The semantic binder checks negated claim targets for nullable, missing or non-string values. TypeScript has no executable semantic binder. |
| PLAY0686 | Retired by ESM v16, which carries event `id` pins as stored names. Both editors still preserve warnings supplied by earlier native compilers; ordinary TypeScript validation does not bind the ESM. |
| PLAY0622–PLAY0624, PLAY0626–PLAY0632, PLAY0654–PLAY0656, PLAY0722 | Screen-composition references on the assembled model. The TypeScript compiler parses the syntax but does not resolve composition references or the blueprint catalog. |
| PLAY0788–PLAY0790, PLAY0792–PLAY0799 | Root templates and profile shells resolve against the blueprint catalog. |
| PLAY0573 | C# synthesizes persona callers when it expands specifications and verifies them at binding. The TypeScript compiler checks persona references, not caller synthesis or policy satisfaction. |
| PLAY0208–PLAY0216, PLAY0913 | Form declaration and field checks need form bodies, which the TypeScript parser treats as opaque. |
| PLAY0201–PLAY0207, PLAY0229–PLAY0232, PLAY0244, PLAY0261–PLAY0263, PLAY0713 | UI profile, theme and layout checks need declaration bodies the TypeScript parser does not read for these checks. |
| PLAY0702–PLAY0712, PLAY0714–PLAY0715 | Sample data checks need pack declarations the TypeScript parser treats as opaque. |
| PLAY0124–PLAY0126, PLAY0169, PLAY0170, PLAY0183, PLAY0826–PLAY0832 | Authentication, onboarding and seed checks need declaration bodies the TypeScript parser treats as opaque. |
| PLAY0187–PLAY0190 | The TypeScript parser treats reducer bodies as opaque. |
| PLAY0050–PLAY0053 | The TypeScript parser treats query performer bodies as opaque. |
| PLAY0037–PLAY0041, PLAY0054, PLAY0059–PLAY0060, PLAY0076, PLAY0092, PLAY0142, PLAY0151, PLAY0171, PLAY0175, PLAY0177–PLAY0180, PLAY0191–PLAY0192, PLAY0195 (reaction invocations and screens), PLAY0245, PLAY0247–PLAY0248, PLAY0251–PLAY0252, PLAY0282–PLAY0287, PLAY0290, PLAY0292–PLAY0293, PLAY0300–PLAY0306, PLAY0308–PLAY0318, PLAY0321, PLAY0323, PLAY0325–PLAY0326, PLAY0330–PLAY0339, PLAY0369, PLAY0381, PLAY0383, PLAY0410–PLAY0412, PLAY0442–PLAY0444, PLAY0447–PLAY0448, PLAY0450, PLAY0452, PLAY0466–PLAY0467, PLAY0816, PLAY0859–PLAY0860, PLAY0888–PLAY0889, PLAY0942–PLAY0943, PLAY1151–PLAY1164, PLAY1242–PLAY1245 | Awaiting a TypeScript port or alignment with the C# diagnostic code. See the [editor diagnostics parity tracker](https://github.com/Cratis/Screenplay/issues/1547). |

The opt-in C# repair bridge is not a general C# validation service. In VS Code it can fetch the completeness verdicts and PLAY0546 for you: see [C# completeness checks in VS Code](vscode.md#c-completeness-checks). Elsewhere, run the CLI or MCP checks for C#-only verdicts. Public-event repair capabilities and ESM, Stage and Chronicle support remain required before the full feature ships.

Browser Monaco does not offer Find All References or rename. It reaches C# repair tools only through its host's repair provider, which does not expose `read-occurrences` or `propose-rename`. Use [VS Code with the C# server](vscode.md#rename-and-find-references) for those commands.

This boundary follows the TypeScript compiler's syntax/authoring scope, not executable admission: a check may be C#-only even when C# reports it before binding. See [Diagnostics](diagnostics.md) for conditions and severities, [guarded actions](screens.md) for their meaning, and [reaction refusals](reactions.md) for their executable admission boundary.
