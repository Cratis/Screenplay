---
title: Editor diagnostic support
description: Cratis Screenplay editors use TypeScript for local checks; the C# compiler validates the whole application and executable readiness.
---

A clean editor buffer is not a compiler verdict. Monaco and the VS Code extension use the [TypeScript compiler](typescript-compiler.md) for local syntax and selected authoring checks. The [C# compiler and CLI](tool.md) remain the authority for whole-application validation and executable readiness.

The diagnostic catalogues share the C# names and codes. A catalogue entry does not promise that the TypeScript compiler runs that check.

## Shared checks

| Codes | TypeScript and editor support |
|---|---|
| PLAY0037–PLAY0041, PLAY0142, PLAY0171, PLAY0175, PLAY0177–PLAY0180, PLAY0282–PLAY0283, PLAY0369, PLAY0410–PLAY0412 | Command concurrency blocks, declared reads and aliases, validation rules and targets, and requirement bodies. The key-type check requires a resolvable view and a known incompatible key; it does not infer an external view’s key. |
| PLAY0273 (read-model members) | Both compilers reject known read-model shapes used as member types outside the value-type namespace. Monaco and VS Code show the shared error once, preserve assembled compiler locations and suppress competing generic unknown-type warnings at that member. Top-level composites are resolved after file composition. Undeclared member names are not rejected at compile time. A slice-local `type` is skipped with Warning PLAY0029 at its header; referencing it fails semantic binding (`screenplay specs`) with PLAY0273 at the member, as does any name outside the value-type namespace. Semantic binding remains a C# check. See [member value types](readmodels.md#member-value-types). |
| PLAY0530, PLAY0531 | Opt-in data-binding completeness (`data-bindings`, `PLAY0530` or `PLAY0531`): conflicting visible screen bindings and query return-type/cardinality mismatches. The TypeScript `completenessDiagnostics` API computes these after error-free compilation. Both editors preserve supplied findings; ordinary validation does not request completeness checks. |
| PLAY0574–PLAY0576, PLAY0602–PLAY0606, PLAY0652 | Opt-in persona (`personas`), processing-purpose (`purposes`) and reaction-privilege (`privilege`) completeness. The TypeScript `completenessDiagnostics` API computes these after error-free compilation; each diagnostic-code alias selects its whole check, and `all` includes them. Both editors preserve supplied warnings and Information findings; ordinary validation does not request completeness checks. |
| PLAY0803 | Both compilers and local editor validation warn about exponential ambiguity in admitted `matches` patterns, with the same subexpression, location and suggestion. Analysis silently skips patterns above 256 expanded positions or 500,000 construction/edge-pair steps; it does not check polynomial ambiguity. |
| PLAY0804, PLAY0805 | Both compilers report an `anonymous` policy condition that is combined with another condition or negated; the editor shows the compiler's diagnostic. |
| PLAY0667–PLAY0671 | Enum numbering syntax, uniqueness and int32 bounds. PLAY0671 is an opt-in completeness Information hint for unnumbered enums used by event properties; editors preserve it when supplied with completeness diagnostics, but ordinary validation does not report it. Numbering is opt-in through a refactoring, not an automatic correctness repair. |
| PLAY0663–PLAY0666 | Command-only production routes, redundant overrides, and observer filter syntax, source/stream resolution and event-only triggers. An observer filter warns when it excludes every statically known producer’s route; unrouted productions count as excluded, and handlers and foreign origins suppress the warning. |
| PLAY0660, PLAY0661, PLAY0662, PLAY0351 | Read-model key declarations and scoped key checks for projections, reads, queries, screens and specification fixtures. See the C#-only exceptions below. |
| PLAY0647–PLAY0649 | Reaction `runs as` syntax, gated invocations without identity and unused identity. Both editors forward the TypeScript checks; declared identity suppresses PLAY0557. PLAY0650–PLAY0651 are C# bound-gate analyses, and PLAY0652 is the opt-in `privilege` completeness finding. Supplied C# findings are preserved. |
| PLAY0633–PLAY0646 | Identity declaration, source, duplicate-name, built-in-name and keyed-query/type/authorization checks. Both editors forward these checks from the assembled TypeScript model; caller detail paths are completed and validated alongside token built-ins. The C# binder admits scalar command event mappings in v81 and reports PLAY0268 for other executable reads. |
| PLAY1237 | Both editors report a declared detail used in a policy, row filter, availability gate or provide source. Use a token claim when deciding access. |
| PLAY0810 (`$identity`) | Both editors report a performer query argument sourced from `$identity`. Use a caller-supplied argument instead. |
| PLAY1238–PLAY1239 | Update-only projection handlers need a single event with an inline payload key and belong directly under the projection. |
| PLAY0054, PLAY0059–PLAY0060, PLAY0076, PLAY0092, PLAY0191–PLAY0192, PLAY0284, PLAY0287, PLAY0381, PLAY0383, PLAY0447–PLAY0448, PLAY0452, PLAY0859–PLAY0860 | Both compilers check source-family headers, projection directives and field coverage, duplicate or passive read models, and event generations and fields. Both editors forward the TypeScript findings; the three header checks come from the dedicated source-family parsers. For PLAY0191, TypeScript detects duplicate projection builders. C# also includes reducers when checking for duplicate builders. |
| PLAY0285–PLAY0286, PLAY0292–PLAY0293, PLAY0466–PLAY0467, PLAY0816 | Both compilers check unreachable specification outcomes and invocations, enum values and structured assignments in specification steps, and unknown triggers, trigger values and captures. Both editors forward the TypeScript findings. The editor defers negative reachability proofs when file imports may be missing and does not infer effects from handler bodies or opaque expressions. |
| PLAY0151 | A `$causedBy` expression names an unknown property. Both compilers check the path against the event-context catalog; both editors forward the TypeScript error. |
| PLAY0514, PLAY0515 | Projection target and personal identifier checks. Both editors preserve compiler diagnostics. |
| PLAY1151–PLAY1164 | Both compilers report duplicate shapes, free screens, data needs, adoptions and provisions; missing or invalid provisions; and free screens not adopted by any slice. Both editors show the compiler diagnostics. |
| PLAY1242–PLAY1245 | Both compilers check `open dialog screen` actions and toolbar dialog targets for scope, dialog fit, and missing, unknown, duplicate or conflicting key bindings. Both editors show the compiler diagnostics. |
| PLAY1276 | Both compilers warn about a toolbar item that passes a parameter, or an `open dialog` action that passes a `with` argument, to a dialog template. Both editors show the compiler warning. |
| PLAY1289 | Both compilers warn when a read model's identifier is inferred only because its lists are looked up by its other `*Id` properties. Both editors show the compiler warning. |
| PLAY1293–PLAY1300 | Both compilers report a retired `{env:NAME}` value, a bad stored secret name or `{key}` placeholder, and a bad capture `response`, `paging` or `pages` setting. Both editors show them. |
| PLAY1142 | A projection or reducer copies a `secret` concept into a read-model property. Both compilers report it; both editors forward the TypeScript check. |
| PLAY1148 | A `tag` or `no tags` expectation is misplaced, repeated, mixed or not a literal. Both compilers report it. |
| PLAY1220 | Both compilers warn about host-language operators or calls outside inline code and capture backtick guards. Monaco and VS Code show the shared warning. There is no automatic repair: the intended rule or inline implementation must be authored explicitly. |
| PLAY1259 | Both compilers reject rehearsal selection and override policies that need a subject, command or query data, or recorded state. Monaco and VS Code show the error at the policy reference, including policies resolved across workspace files. |
| PLAY0209 | A module declares two forms with the same name in one file. Both compilers report an error on the second form and leave it out of later checks. Both editors forward the TypeScript error. |
| PLAY1263 | Both compilers report an error on the first `available` gate declared by a query with a `performer`. Both editors forward the TypeScript error. Move the gate to the enclosing slice or answer the query without a performer. |
| PLAY1228 | Both compilers report a toolbar `choose` line that names an unknown or generated command input, and the editors show it. There is no repair. |
| PLAY1229 | Monaco and VS Code offer two quick fixes for an input both chosen and bound on the same toolbar action item: remove the `choose` line or remove the matching `parameter` line. Neither alternative is preferred. |
| PLAY0518, PLAY0519, PLAY0520, PLAY0526 | Typed-example syntax, duplicate assignments, type resolution and non-event example routes. The TypeScript compiler emits the same declared arguments as C# for these checks. Example kind mismatches and semantic example values remain C# checks. |
| PLAY0300–PLAY0306, PLAY0308–PLAY0318, PLAY0321, PLAY0323, PLAY0325–PLAY0326 | Behavior declarations and arguments; interaction actions, binding guards, result continuations, interval floors and application trigger name collisions. Both editors preserve compiler diagnostics. |
| PLAY0330–PLAY0339 | Interaction targets, triggers and events, behavior attachments and arguments, and actions after unconditional navigation. Scoped command, screen and query lookups warn on ambiguity (PLAY0198). Both editors forward these checks and resolve references across assembled documents when available. |
| PLAY0341–PLAY0344 | Guarded-action syntax. Both editors preserve compiler diagnostics. |
| PLAY0345–PLAY0348 | Scoped validation of guarded screen actions and guarded interaction alternatives (`on click`, `double click` and `select` with `when` branches, including named behaviors at each `uses` site): nearest data subject, nested field paths, command argument properties and collection cardinality, and provable shadowing with a 64-disjunct expansion cap. Unknown or ambiguous shapes remain undecided. Monaco forwards these checks for buffers; VS Code also resolves declarations across workspace files compiled together. |
| PLAY0195 (reaction invocations), PLAY0245, PLAY0247–PLAY0248, PLAY0251–PLAY0252, PLAY0326, PLAY0442–PLAY0444, PLAY0450 | Trigger declarations, reaction references and values, duplicate conditions, and reaction reads. Both editors forward the TypeScript diagnostics. |
| PLAY0290, PLAY0888–PLAY0889, PLAY0942–PLAY0943 | Redundant imports, duplicate users and storylines, and unresolved persona and storyline references. Both editors forward the TypeScript diagnostics. |
| PLAY0834–PLAY0851 | State machine and workflow declarations, graph reachability, outlets, expiry, and references to declarations and read-model properties. Both editors forward these findings; references resolve against the assembled documents when available. |
| PLAY0391 | A unique constraint names a missing direct event field. Checks declared events across all generations, including inline events and merged files. Unknown/imported events, dotted paths and removed-generation fields remain undecided here. |
| PLAY0478 | Information advising an explicit destination for plain event productions when there is exactly one required scalar command identifier. Operations, inline events, conditional productions and explicit destinations are excluded. Advice does not change routing. |
| PLAY0195 (screen command references) | Both compilers warn when a screen action, guarded alternative or fallback names an unknown command. Ambiguous names report PLAY0198. Both editors forward these findings, including references resolved across assembled files. |
| PLAY0465, PLAY0468 (query specification validation) | Both compilers report result assertions without `when query`, missing outcomes on specifications that use `when query`, conflicting result and no-result assertions, malformed query rejections, and unknown `when query` arguments. Scenario steps may omit an outcome. Both editors forward these findings. |
| PLAY0453 | Malformed read-model absence assertions in `numbers exact` mode. Legacy numeric mode deliberately skips malformed `then no readmodel` assertions without a diagnostic, preserving its existing parser behavior. |
| PLAY0607–PLAY0620, PLAY0687, PLAY0694 | Public/private event boundaries on the assembled model: scoped operational inputs and outputs, imports, seeds, direction, exactly one local public output type, event-target projections and reducers, and `source events` captures, including captures whose events come from several origins. Both editors forward these diagnostics. Unresolved and ambiguous references remain unclassified; legacy Translate slices without public metadata retain inbound behavior, and PLAY0694 warns when such a slice reacts to an event its own capture appends. Event-target projections and `source events` captures are checked like any other operational edge. These checks do not admit public events for execution. |
| PLAY0538–PLAY0545 | Refusal-branch and no-event assertion syntax, scoped constraint resolution, selector coverage, refusal-value scope and types, and redelivery observer/occurrence matching. Monaco forwards these diagnostics for buffers; VS Code also reports them for files compiled together in a workspace folder. Redelivery and explicit no-event assertions execute from ESM v17; refusal branches and `$refusal` values execute from ESM v19. |
| PLAY0621, PLAY0625, PLAY0629 | Both compilers report malformed `exposure` and `instance` declarations and template content that names an undeclared slot. |
| PLAY1111 | Both compilers parse extension lock files and report malformed entries. Lock-file parsing does not check installed extension contracts. |
| PLAY0167, PLAY0295–PLAY0299 | Unknown policy references, `$eventContext` paths and unresolved dynamic dictionary keys. Monaco and VS Code report these through local line validation (`validateLines` from `@cratis/screenplay-language`), not through the TypeScript compiler. |

Compiler diagnostics expose the [declared argument contract](diagnostics.md#for-tool-authors). The Monaco marker API and VS Code diagnostic API have no general diagnostic `data` field; their diagnostic codes stay unchanged. The displayed message includes the [valid form or hint](diagnostics.md#valid-forms), when available. An unknown type with a verified suggestion can be replaced using a quick fix.

Shared invalid-source cases live in `Source/Screenplay/Compiler/Conformance/diagnostics.json`; both compilers are checked against their codes, lines and order.

## C#-only checks

The TypeScript compiler does not compute these checks. Some cover a context not included in an otherwise shared check; others require executable binding, project files, or native validation. Editors may still display findings supplied by a host.

| Codes | Why the C# tool is required |
|---|---|
| PLAY0521–PLAY0525 | Example name collisions, kind mismatches, value admission and complete step fixtures. PLAY0524 includes the authored specification path, step keyword, authored step index, missing property and effective type, plus example and case names when applicable. These arguments are available through C# and MCP, not ordinary local editor validation. |
| PLAY0292–PLAY0293, PLAY0466 (native-only contexts) | Outside specification steps, native checks also validate structured mappings such as capture append values. Executable binding can resolve semantic types that TypeScript does not bind. Trigger types registered only by a native host are not available to the editors. |
| PLAY0690 | Compares known nominal producer destinations with reducer-backed instance queries, or warns about several identity domains in one reducer. Unknown provenance suppresses the comparison. Both editors preserve supplied native warnings; local TypeScript validation does not compute them. |
| PLAY0661, PLAY0662 (exceptions) | Form populate and submit lookups remain C#-only: TypeScript does not parse form bodies. C# also checks date/time text in projection keys using invariant `DateTimeOffset` parsing; the editor does not substitute browser date parsing. TypeScript scoped resolution uses the short name of imports (no distinct import alias). |
| PLAY0532–PLAY0537 | Opt-in [completeness checks](completeness.md), selected through CLI `--check` or MCP `checks`, after error-free whole-application compilation. The TypeScript completeness API supports data bindings (PLAY0530/PLAY0531), personas (PLAY0574–PLAY0576), purposes (PLAY0602–PLAY0606), privilege (PLAY0652) and enum pinning (PLAY0671), including their diagnostic-code aliases and `all`; the remaining checks are C#-only. PLAY0536 is blocked on TypeScript interaction/behavior syntax: `Syntax/Screens.ts` retains only `on`/`uses` markers, without event or behavior names. These are not ordinary parser warnings. |
| PLAY0546 | The semantic binder checks negated claim targets for nullable, missing or non-string values. TypeScript has no executable semantic binder. |
| PLAY0622–PLAY0624, PLAY0626–PLAY0628, PLAY0630–PLAY0632, PLAY0654–PLAY0656, PLAY0722 | Screen-composition references on the assembled model. The TypeScript compiler parses the syntax but does not resolve composition references or the blueprint catalog. |
| PLAY0788–PLAY0790, PLAY0792–PLAY0799 | Root templates and profile shells resolve against the blueprint catalog. |
| PLAY0573 | C# synthesizes persona callers when it expands specifications and verifies them at binding. The TypeScript compiler checks persona references, not caller synthesis or policy satisfaction. |
| PLAY0208, PLAY0210–PLAY0216, PLAY0913 | Form declaration and field checks need form bodies, which the TypeScript parser treats as opaque. |
| PLAY0201–PLAY0207, PLAY0229–PLAY0232, PLAY0244, PLAY0261–PLAY0263, PLAY1274 | UI profile, theme and layout checks need declaration bodies the TypeScript parser does not read for these checks. |
| PLAY0713 | Duplicate `sample data`, `active`, `shape ... maps to ...` or `bind ... to ...` directives inside a UI profile are checked only by the native profile parser. |
| PLAY0702–PLAY0712, PLAY0714–PLAY0715 | Sample data checks need pack declarations the TypeScript parser treats as opaque. |
| PLAY0124–PLAY0126, PLAY0169, PLAY0170, PLAY0183, PLAY0826–PLAY0832 | Authentication, onboarding and seed checks need declaration bodies the TypeScript parser treats as opaque. |
| PLAY0187–PLAY0190 | TypeScript retains reducer targets, rule event references and filters for authoring checks, but does not perform the native reducer header and rule-body syntax checks. |
| PLAY0050–PLAY0053 | The TypeScript parser treats query performer bodies as opaque. |
| PLAY0195 (form command references) | The TypeScript parser preserves form text and reads interaction attachments, but does not retain the `for` command as a structured reference. |
| PLAY0468 (missing required query arguments) | Missing required keyed-query and filter arguments are checked during executable specification binding, not application validation. TypeScript does not bind executable specifications. |
| PLAY0806–PLAY0807 | The native compiler resolves an `anonymous` policy across composite and enclosing authorization gates. The shared PLAY0804 and PLAY0805 checks cover combining and negating `anonymous` conditions. |
| PLAY0269–PLAY0271, PLAY0274 | The semantic binder classifies deferred, report-only and preserved legacy syntax, and checks that semantic locations map to supplied source documents. |
| PLAY0288–PLAY0289 | Native workspace operations report source normalization after printing and an empty authoring workspace. A buffer parse does neither. |
| PLAY0350, PLAY0352–PLAY0357, PLAY0389 | Executable specification binding admits nulls and actionless specifications, resolves structured values and string keys, and checks authorized actions for a caller fixture. TypeScript can check the shared actionless-query shape but does not bind specifications. |
| PLAY0268, PLAY0273 ([presence tests](commands.md#test-whether-a-property-was-supplied)) | The semantic binder decides where `== null` and `!= null` are admitted and which optional mappings the condition proves. The TypeScript checks do not report either. |
| PLAY0589 | Native specification expansion rejects a table in the singular expansion API; TypeScript does not perform that expansion. |
| PLAY0380, PLAY0445, PLAY0449 | These checks depend on executable projection lowering, validation of older executable models, or the event generations a model can execute. |
| PLAY0390, PLAY0392–PLAY0393, PLAY1211–PLAY1212 | Semantic constraint binding checks event references, constraint identity, casing and the types and routes used by interval constraints. |
| PLAY0398–PLAY0399 | The native binder checks reducer transition bodies for completeness and resolves their rule events for uniqueness. |
| PLAY0650–PLAY0651 | The native binder checks reaction role use and whether a reaction identity can satisfy an invoked command's effective gate. |
| PLAY0682–PLAY0684, PLAY0688–PLAY0689, PLAY0691–PLAY0692 | The native binder admits value generation and analyzes entropy, rule consistency and the support of generation strategies within its analysis budget. |
| PLAY0695–PLAY0697, PLAY0800, PLAY0823, PLAY1256 | Command binding checks pending described-command implementations, admissible result contracts and possible events, required handler attachments and approval support. |
| PLAY0781–PLAY0786 | Decision-read admission resolves protected reads and identifies models eligible for the native migration repair. TypeScript's shared checks cover the declarations, not executable protection. |
| PLAY0810 (`$context`), PLAY1240–PLAY1241 | The semantic binder refuses `$context` sources on performer query arguments and checks caller-sourced key parts of bound queries. |
| PLAY0852–PLAY0853 | Calendar binding checks IANA time-zone names against the native registry and resolves time-zone members against the declared context. |
| PLAY1202–PLAY1205 | Semantic projection binding checks template targets, keys, and whether templates can execute in graph mappings or `every` and `all` blocks. |
| PLAY0430–PLAY0434, PLAY0952, PLAY1231 | These checks inspect attachments, screen visuals or navigation logos relative to the model root, including path safety, existence, size limits and readability. |
| PLAY1107–PLAY1110, PLAY1112–PLAY1113 | The native extension tools verify lock entries, restored contracts, compatibility and static placeholders. A lock-file syntax check alone cannot verify a restored extension. |
| PLAY1174–PLAY1175, PLAY1187–PLAY1190 | The native host resolves the declared default locale against the model files and the host's locale override. It checks `.strings` catalogs for missing keys, inconsistent placeholders and malformed entries. |

The opt-in C# repair bridge is not a general C# validation service. In VS Code it can fetch the completeness verdicts and PLAY0546 for you: see [C# completeness checks in VS Code](vscode.md#c-completeness-checks). Elsewhere, run the CLI or MCP checks for C#-only verdicts. Public-event repair capabilities and ESM, Stage and Chronicle support remain required before the full feature ships.

Browser Monaco does not offer Find All References or rename. It reaches C# repair tools only through its host's repair provider, which does not expose `read-occurrences` or `propose-rename`. Use [VS Code with the C# server](vscode.md#rename-and-find-references) for those commands.

This boundary follows the TypeScript compiler's syntax/authoring scope, not executable admission: a check may be C#-only even when C# reports it before binding. See [Diagnostics](diagnostics.md) for conditions and severities, [guarded actions](screens.md) for their meaning, and [reaction refusals](reactions.md) for their executable admission boundary.

## Retired and reserved diagnostics

PLAY0686 is no longer emitted: ESM v16 carries event `id` pins as stored type names. Both editors still preserve warnings supplied by earlier native compilers.

The C# compiler keeps these codes reserved and does not report them, so neither compiler emits them. A code is never reused. The reason for each is in [Diagnostics](diagnostics.md).

| Codes | Why neither compiler reports them |
|---|---|
| PLAY0035, PLAY0176 | Retained for compatibility: a handler may declare unconditional `produces`, and repeated reads without aliases are PLAY0410. |
| PLAY0127, PLAY0139, PLAY0272 | Never reported, or replaced by PLAY0183 for an authentication provider with a configuration body. |
| PLAY0224, PLAY0740, PLAY0742, PLAY0745–PLAY0747, PLAY0808 | Navigation regions and feature or module toolbars are outlets since Screenplay 6. Outlet diagnostics such as PLAY0897, PLAY0903, PLAY0904, PLAY0905 and PLAY0761 replace them. |
| PLAY0278, PLAY0281 | Projection variant checks are now PLAY0382 and PLAY0384. |
| PLAY0982 | ESM v79 gives performed and graph queries operation identities, so agents may expose them. |
| PLAY1201 | Replaced by the diagnostics for specific refused template targets, placements and parts. |
| PLAY0978–PLAY0979 | Reserved for model comparison reports of a newly exposed agent operation or a loosened agent token requirement. Compilation does not emit them. |
