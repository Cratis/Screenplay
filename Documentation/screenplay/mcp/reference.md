---
title: Screenplay MCP server reference
description: Reference for every Screenplay MCP server tool, with its arguments, limits and validation policy, plus the embedding API for hosts.
---

This page is the reference for the server's tools. To use the server through an
assistant, start with [the MCP server overview](index.md), and see
[Create a model](create.md), [Explore a model](explore.md), [View a model](view.md)
and [Edit a model](edit.md) for prompts.

## Start here

If you are using the server through an assistant, read [the MCP server overview](index.md) first. When you call tools yourself, call `open-workspace` first, then `describe-application` for a summary and `diagnostics` for its problems. Changes go through a `propose-*` tool and an explicit `apply`; see [Edit a model](edit.md).

## Protected command read admission

Uuid `==` and `!=` select ESM v28 in command `require` and `produces when` (a protected read path is admitted only in `require`). Both operands are required scalar Uuid values; two concepts must be the same concept, a bare Uuid compares with any Uuid concept, and a literal must be canonical lowercase hyphenated or it reports `PLAY0273`. Ordering, optional operands, other concepts, text, `$context`, reaction `where`, validation rules and concept rules remain refused with `PLAY0268`.

Date/DateTime comparisons select ESM v26 in command `require`, `produces when` and command/property rules. Conditions use required scalar command properties of the same primitive or a literal; rules use a literal only. Date compares calendar dates; DateTime compares UTC ticks, including equality across offsets. Literals canonicalize to `yyyy-MM-dd` or UTC with seven fractional digits and `Z`. Invalid literals or an offset-less DateTime literal report `PLAY0273`; refused whole comparisons report only `PLAY0268`. Compared DateTime input needs an explicit offset or Z before rules, even in skipped conditions. Concept rules, reaction `where`, read paths, context and `today` remain refused. Targets must admit v26 and tick precision or refuse it; client validators omit date ordering. Other equality stays ordinal.

Application-root `command reads protected` sets the optional `ApplicationSyntax.commandReadMode` enum (`Protected`) and executable `commandReadMode: "protected"` (ESM v25). `describe-application` summary exposes `commandReadMode` and `commandReadReadiness`. Absence of the preamble retains legacy command-read refusals, even at later versions. A target must separately admit the version; authoring readiness does not prove target realization.

`SemanticCommand.reads` records `name` (alias or view name), `readModel`, `key` (input property or declared identifier when `by` is omitted), and `presence: "required"`. Admission requires a required scalar non-generated string, string-concept or GUID input key. A projection must be finite, non-empty, keyed by event-source identity, and handle removals. ESM v75 adds `stream` for reads that select one stream and `reducer` for reads of a single unfiltered reducer. A passive per-stream `ReadModel.stream` declares the source and stream kind; its reads must match that kind and supply the declared stream id. Refused shapes report `PLAY0781` with a reason; missing identifiers, reads with concurrency, unknown paths and ambiguous paths report `PLAY0782`–`PLAY0785`. `ReadsSyntax.byParts` remains unadmitted for protected command reads.

Single-level `Read.property` or `alias.property` paths bind in `validate` → `require` operands and produces mapping sources only. Missing required state rejects with `Validation` before derive/provide, requirements and mappings. A commit-time settlement rejection with category `Constraint` takes precedence over a protected-read conflict. For every other settlement outcome, matching intervening facts return `Conflict` / `DecisionStateChanged` with no facts; irrelevant facts remain in the committed world. A refused decision keeps its captured refusal, and an invalid prefix-extension rejects with `Contract` before settlement. Reaction reads are unchanged.

`PLAY0786` offers one reviewed opt-in repair at the first legacy command read. Discover it with `read-workspace view=repairs`, then use `propose-repair` with canonical formatting consent and the current workspace/catalog revisions. The repair adds the preamble to the domain document, or the sole document; ambiguous multi-document roots are refused. Every read must pass executable admission. A refused proposal lists compiler reasons, including `PLAY0781`; no partial plan is returned. Review with `read-proposal` before explicit `apply`. The action changes absence and conflict behavior, is not eligible for fix-all, and does not support pinned attachment evidence. Discovery and proposal never write files.

## Atomic reaction batch admission

Application source and AST proposals preserve the optional `ApplicationSyntax.reactionProductionMode` enum (`Atomic`). Application-root `reaction batches atomic` selects ESM v22; absence preserves legacy per-fact semantics even in newer versions. `describe-application` summary exposes `reactionProductionMode` and `reactionProductionReadiness`; construct readiness is separate from target realization. Direct productions and each selected refusal branch form separate atomic batches. Invoked commands remain independent. Direct routes and closing constraints are still unadmitted (#770). A target must explicitly admit v22 or refuse it.

## Key and route admission

Typed source and AST proposals retain read-model key marks, named query/read key parts, production routes, observer filters and protected read stream clauses. Flat composite read-model identities use every named key part. Optional single-instance queries write `keyParts`; root projection and removal keys write `kind: "parts"`, without a composite type. Fixture identities reuse composite values; named absence parts expose their own declared field types. Missing/invalid projection keys report `PLAY0661`/`PLAY0662`; composite protected command reads remain `PLAY0781` / `by-parts`. Production route overrides and observer filters select ESM v10. Source inventories include production route references. Declaration details retain the authored lookup parts and filters.

`PLAY0661` repairs command reads only when missing parts have unique same-named compatible inputs. Queries and trigger reads are not repaired. `PLAY0664` removes an identical production route through a typed proposal. Both require canonical formatting consent and explicit Apply. The saved-file attachment-evidence pin contract remains limited to PLAY0166 and PLAY0478. See [Authoring tools](authoring-tools.md).

## Extension contracts

A system that names an extension (`extension "<reference>" [version <range>]`) gets its abilities and triggers from the package's contract, read from `screenplay.lock` beside the model root and the local contract cache (see [extension contracts](../extension-contracts.md)). The MCP server is an editor: on opening a model root it restores references the lock does not pin, when `SCREENPLAY_EXTENSION_SOURCE` names a package source, and reports a reference that is not restored yet as a warning (`PLAY1107`, `PLAY1108`, `PLAY1110`) instead of an error, so the model stays readable until restore has run. The tools' counts and revisions include the contract's abilities; a lock that pins another contract changes them.

## Installation and scope

The server is included in the `cratis/screenplay` Docker image and in the
`Cratis.Screenplay.Tool` .NET tool. It runs as `screenplay mcp <root>`, or as `screenplay mcp` alone, which picks the model
folder per workspace from `open-workspace`'s `path`, the client's roots or the working
directory ([choose where the model lives](install.md#choose-where-the-model-lives)):

```bash
docker run -i --rm -v "$PWD/specifications:/model" cratis/screenplay mcp /model
```

or, with the tool installed through `dotnet tool install --global Cratis.Screenplay.Tool`:

```bash
screenplay mcp ./specifications
```

See [installation and client configuration](install.md). One physical root
is one application, whether it has one source file or hundreds of nested files.
Symbolic links are rejected. An empty root can be opened to create its first model.

A root supplied at startup restricts the connection to that model and the same
relative model folder in registered Git worktrees of its repository.
`open-workspace.path` accepts either a worktree checkout directory (resolving
that relative model folder) or its exact model directory. Git's shared directory
and registration back-pointer must agree by physical identity. Unrelated roots,
unregistered pointers and different model folders return `RootChangeRefused`;
missing or malformed metadata also refuses switching. A startup root named `Source` or
`src` that holds no model (no `.play` files at its top or one level down, no
`.screenplay` state or pending journal) also lets `open-workspace.path` and
`semantic-diff` paths name a folder beside it that is missing, empty, or holds its own
`.play` files or `.screenplay` state; links, the parent and folders inside the root
stay refused. A valid worktree without
the corresponding model directory reports the missing relative folder.
Submodules and `--separate-git-dir` checkouts cannot switch roots because they
lack linked-worktree `commondir` metadata; serve their model through a separate
connection instead. Symlinks remain forbidden. Start a separately authorized
connection to switch applications. Dynamic servers retain
the root selection described above.

Only one workspace is active. Switching roots clears the workspace, cached
identity state and retained proposals; reopening also clears proposals. A proposal
from root A cannot be applied in root B, even if their revisions are identical
(`UnknownProposal`). Reads and writes use the currently opened root, including
its own `.screenplay` identity state and recovery journal, unless `workspaceJson`
is explicitly supplied to import identities into a root without persisted state.
A pending journal blocks only its own root. After an opened worktree is removed,
an explicit path can return to the configured root without restarting. If the
startup root itself is removed, start a new connection: switching is refused
because worktree membership is proven from the startup root's Git metadata. No
named simultaneous workspaces are exposed. See [worktree setup](install.md#work-on-another-branch-in-a-worktree).

For a single client-offered project, default discovery uses the common ancestor
of folders holding `.play` files, then `Source`/`src` when it already holds `.play`
files or a `.screenplay` folder, then `<project>/Screenplay`.
Existing `.screenplay/identities.json` or `.screenplay/pending.json` at any
ancestor-or-self directory between the offered project and that discovered folder
keeps the workspace bound to that state directory. Both endpoints are included;
an empty metadata folder or backup artifact alone does not count. Metadata path
checks reject symbolic links and reparse points before checking state presence.
With several state directories on that path, the one nearest the offered project
wins. `open-workspace` and the `workspace-state` status view report
`rootBindingConflict` with `kind: "WorkspaceRootConflict"`, `boundRoot`, ordered
`stateRoots` (nearest the offered root first), `pendingRoots` (state roots holding
`pending.json`, in the same order), and an explanatory `message`. The field is
omitted when there is no conflict. Failed tool responses also carry the conflict,
and their error message names the bound root and competing state roots.
A pending journal at any state root on the discovered path blocks opening, reads
and writes at the bound root, including visualization and a journal created after
opening or proposing. `workspace-state` remains available to inspect the conflict.
For a competing root's recovery, first call `open-workspace` with that root's explicit
`path` (opening still returns `PendingOperation`), inspect `workspace-state` there,
then explicitly call `recover-workspace` with its operation ID. A recovery call at
the outer root cannot recover a nested journal. No identities or recovery journals
are migrated, and no fallback folder is created when existing state selects a root.
Inspect competing workspaces using explicit paths before deciding which to keep.
Explicit paths and roots
fixed at startup, including `.cratis/ai.json` configuration, are unchanged.

Only `apply` and `recover-workspace` mutate files. Keep client approval enabled
for both. Source queries, schemas, proposals and status checks are read-only.
If metadata inspection fails after a verified apply, its response keeps the applied
outcome and session revision, retains the previous root-conflict snapshot, and
reports the inspection failure in `metadataProblem`. Repair that metadata before
continuing; do not retry the completed apply.

## Processing purposes

Use `kind: "Purpose"` to read a declared [processing purpose](../purposes.md). `declaration-details` summaries expose its `processingPurpose` fields and the direct `purposes` references of modules, features and slices. Reference and dependency inventories include role `purpose`. These are report-only declarations, not executable behavior or legal advice. `diagnostics` can opt into coverage prompts with `checks: "purposes"`.

`processing-record` pages one row per declared purpose, including its declared legal and retention fields, reachable concept categories and marker-declared protection mappings, DPIA prompts and erasure-exception/crypto-shredding findings. Its response includes `notice`, `coverage`, optional controller fields, `sourceRevision` and `rows` (`totalCount`, `offset`, `items`, `nextOffset`, `revision`). It requires error-free source, not successful executable binding. Supply controller information as `controllerName`/`controllerContact`, never through model syntax. Echo `sourceRevision` as `expectedSourceRevision` after the first page. Counts are capped at 200 and row pages are byte-bounded; an oversized individual row is refused rather than truncated. These declarations are not legal advice or proof of runtime protection.

## Generated values and responses

For `kind: "Concept"`, the `declaration-details` summary includes `generation` only when you authored `generate`. It reports:

| Field | Contract |
| --- | --- |
| `strategy` | Authored strategy name. |
| `modifiers` | Only the authored `prefix`, `case`, `size`, `alphabet`, `count` and `encoding` values; implicit defaults are not added. |
| `entropyBits` | Random bits for UUID, UUIDv7, ULID, TypeID, NanoID and bytes; for pattern and random, `log2(supportCount)` from the compiler's exact distinct support. Null for opaque rule implementations or invalid/unsupported inputs, including empty/single-character alphabets and non-positive sizes/counts. Prefixes, encodings, date tokens and appended checksum digits add no entropy. |
| `supportCount` | Exact JSON integer for pattern and random when support assessment succeeds; omitted otherwise. Pattern date tokens use the minimum conditioned support over the compiler's 100-year UTC assessment horizon, starting in the current UTC year. Counts can exceed Int64 or a client's safe integer range; preserve the raw number rather than rounding through floating point. |
| `entropyUnknownReason` | Present only when entropy is unknown: the compiler's message for malformed patterns/ranges, support-budget exhaustion or empty support; an opaque-implementation reason for rule generation. |
| `derivedPattern` | Anchored regex describing the strategy's generated values, or null when no regular shape is established. For `pattern`, it is the same deterministic, bounded expression the `PLAY0688` repair would write: date segments and checksum digits appear as digit runs, so it describes the shape rather than proving containment. Independent of whole-model admission when generation can bind; exact numeric mode (#285) cannot bind and leaves it unknown. |
| `derivedPatternUnknownReason` | Present only when `derivedPattern` is null. |
| `rules` | One entry per validation rule, in authored order; omitted when there are no rules. Each entry has `rule` (for example `matches`, `minimum`, `length`, `notEmpty`, `checksum`, `predicate`), source `line` and `column`, and `status`: `proven`, `refuted` or `unproven`. Refuted rules include `witness`; unproven rules include `reason`. `diagnosticCode` appears when the compiler reports the corresponding `PLAY0688` error or `PLAY0689` warning. A refuted declarative rule with a `PLAY0688` diagnostic at its location includes `repair: "PLAY0688"`, discoverable via `read-workspace` with `view: "repairs"` / `propose-repair`. |
| `valuesAtOnePercentCollision` | JSON number estimating the count at 1% birthday collision probability, or null for unknown entropy. Large counts use scientific notation and can exceed a client's floating-point range. |
| `executable` | `status` is `admitted` only when the whole model produced an executable model and no error targets this concept/generation; `refused` when compiler errors target it; otherwise `notAssessed`, with `reason`. `diagnosticCodes` lists only errors at this concept/generation. An empty list alone does not imply admission. |
| `arguments` | Authored strategy arguments; omitted when none are set. `pattern` and `checksum` are strings. `range` is `{ "text": "1..9", "minimum": 1, "maximum": 9 }`, with exact Int64 bounds, or `{ "text": "…" }` when parsing fails. `rule` is the rule name; its ValueGeneration requirement is listed by `read-workspace` with `view: "implementation-requirements"`. Replaces `previewArguments`. |

`propose-ast` can replace `ConceptSyntax` with a `generation` member of kind `GenerationSyntax`, or omit/null that member to remove it. `propose-source` accepts the equivalent complete source document. With `CanonicalizeTouchedDocuments`, both print canonical `generate` source; `propose-source` with `PreserveExactSource` retains the supplied text. Both report compiler executable diagnostics independently of authoring acceptance. `generate sequence` reports `PLAY0682`; pattern, random, attached rule generation and String-concept checksum validation are admitted as ESM v21. A generation rule requires exactly one direct file/tagged fence and carries a ValueGeneration requirement with Now/Tenant context; reference execution uses fixtures, never the body. Generation support exhaustion is PLAY0691 and empty conditioned support is PLAY0692. Generated-concept rules use the same proof engine as compiler diagnostics.

`read-workspace` with `view: "repairs"` offers these revision-bound actions:

| Diagnostic | Title | Eligibility and subject |
| --- | --- | --- |
| `PLAY0683`, `PLAY0684` | Raise generation to at least 64 random bits | NanoID: smallest size reaching 64 bits for its alphabet. Bytes: count 8. Subject is the concept, even when it lives in another document than the diagnosed property. |
| `PLAY0688` | Replace the refuted rule with derived `matches` | Subject is the concept. Replaces the diagnosed rule, preserving its message and severity. For checksum patterns the same proposal explicitly adds checksum validation if absent. Derived matches must be deterministic and bounded; ambiguous expressions have no repair, with a reason on refusal. The new rules also validate input and stored values, not only generated fixtures. |
| `PLAY0683` | Add a unique constraint for the generated property | Exactly one production maps the command property to exactly one event property. Subject is the command property; the constraint is added to its slice. Not offered for identifiers. |

Pass the selected action's `diagnosticCode` and `subject` to `propose-repair` with `formatting: "CanonicalizeTouchedDocuments"`. The subjects distinguish the two `PLAY0683` actions without another tool or argument. Both require individual review through `read-proposal`, then explicit `apply`; neither supports pinned attachment evidence. Discovery and proposal never write files. The saved-file VS Code repair picker does not expose these entropy actions.

For `concept Code : String` with `generate nanoid`, `validate` and `length == 20` on four successive lines, the generation summary includes this excerpt:

```json
{
  "derivedPattern": "^[A-Za-z0-9_-]{21}$",
  "rules": [
    {
      "rule": "length",
      "line": 4,
      "column": 5,
      "status": "refuted",
      "witness": "---------------------",
      "diagnosticCode": "PLAY0688",
      "repair": "PLAY0688"
    }
  ]
}
```

Proof status describes all possible generated values, not executable admission or predicate execution. A strategy or rule that cannot bind is `unproven` with a reason; it does not invent a compiler diagnostic. A binding-contract error leaves the pattern unknown and all rules unproven with the binding failure as their reason, without failing the details request. In exact numeric mode (#285), which cannot bind, the derived pattern is unknown and every rule is unproven with that binding refusal as its reason. A rule can be reported refuted without `diagnosticCode` when the compiler does not check it, for example a UUID concept not used by a generated command property; no repair is then reported. Executable diagnostics report Refuted (`PLAY0688`, error with strategy and witness) and Unproven (`PLAY0689`, warning with reason) rules. The `PLAY0688` derived-`matches` replacement requires individual review and canonical formatting; it does not support pinned evidence or fix-all. When the generation declaration has a checksum, the repair also adds the matching checksum validation if it is missing. Monaco has no independent proof engine or derived-pattern quick fix; it forwards the host's diagnostics.

Reaction `declaration-details` summaries add `runsAs`: the declared `kind`, exact `roles`, source `location`, `readiness` note and `crossBoundaryRoles` (roles referenced only by effective command gates outside the reaction's own module). It covers returned and invoked commands, not imperative pipeline calls inside implementation bodies. Cross-boundary roles are allowed without a diagnostic. Clock and application triggers may declare the identity, but have no Arc realization in Stage yet; the note reports this without a source warning. `syntax-schema` includes the init member `ReactionSyntax.runsAs` and `ReactionIdentitySyntax` (`syntaxKind: "system"`, roles); `propose-ast` may set or remove it under the ordinary review/apply contract. Reaction, slice and model readiness no longer refuse reaction command identity. The executable-model export includes `runsAs: {"kind":"system","roles":[...]}` only when declared, with ordinally sorted roles (possibly empty), selecting released ESM v10. Claim conditions evaluate to unknown for the system identity. `diagnostics` accepts `checks: "privilege"` for the event-producer comparison (`PLAY0652`).

Event `declaration-details` summaries expose `subject: { "source": "eventSource" }` by default, or `{ "source": "property", "property": "<name>" }` for a trailing event-property `subject` mark. Property pages expose `isSubject`; `syntax-schema` describes optional `PropertySyntax.isSubject`, omitted when false. This is report-only lineage metadata (`PLAY0270`), not executable subject propagation or provider output. Rename and inline extraction preserve the mark.

`declaration-details` exposes `isGenerated` on property pages and a command `response` view with typed scalar/block syntax, source property names, declared and inferred field types, and command-scoped `syntaxOnly`/`executionReadiness`. Generated values are not request/form inputs. Specification details and `find-fixtures` distinguish `generatedValues` and `thenReturns` from ordinary `whenCommand` values. These are syntax facts, not evaluated results.

Discover `CommandSyntax.response`, `RecordCommandResponseSyntax.fields`, `ScalarCommandResponseSyntax.source`, `ResponseFieldSyntax` and `PropertyResponseSourceSyntax` with `syntax-schema`. Use the existing `read-ast` handles and typed Add/Replace/Remove operations under `propose-ast`, with `validation: "Executable"` for the admitted subset, or `"Authoring"` for full-language syntax. Add a response to the command's `response` member, replace or remove its node to change or clear it, and add/replace/remove record fields through `fields`. Field types are nullable for inference. Source locations remain server-owned; response fields have no ESM identities.

Discover `ToolbarButtonSyntax.choices`, `ToolbarItemSyntax.choices` and `PropertyChoiceSyntax` with `syntax-schema`. The ordered `choices` member appears in typed syntax only when authored. `choose <input> from query <Query> show <field>` supplies a non-generated input on a slice-opening toolbar button or action item; it does not enter the executable model. See [toolbar pickers](../screens.md#pick-a-command-input-on-a-toolbar).

Discover `GraphQuerySyntax.collects` and `GraphCollectSyntax` (`property`, `from`, `hop`, `returns`) with `syntax-schema`. A collect is written `<property> = collect <root> -[alias:]TYPE-> [alias:]Label` inside a graph query's `return`; the member is omitted when a query collects nothing, so a flat query reads and writes the same AST as before. `propose-ast` adds, replaces and removes collects through the ordinary typed operations. A query that collects selects ESM v54 in the executable-model export (decision 0163); malformed or misfitting collects report `PLAY1144` to `PLAY1147`. See [graph projections](../projections/graphs.md#collect-nested-rows).

Discover `ShapeSyntax`, `ScreenNeedSyntax`, `UsesScreenSyntax`, `ScreenProvisionSyntax` and `ScreenProvisionMappingSyntax` with `syntax-schema`. A shape is a top-level typed contract (`properties`), a free screen is a `ScreenSyntax` on the application, a module or a feature (`screens`), a need is a `ScreenNeedSyntax` directive (`data <Shape>[] [as <alias>]`), and a slice adopts a screen with `usedScreens` (`uses screen`, each with `provisions` and their `mappings`); every member is omitted when empty, so a model without free screens reads and writes the same AST as before. `propose-ast` edits them through the ordinary typed operations, and `Authoring` validation reports `PLAY1149` to `PLAY1164`. A model that holds an adopted free screen selects ESM v56 in the screen-admitting executable-model export (decision 0165). See [authoring tools](authoring-tools.md#author-a-free-screen-and-its-adoption).

Workspace and catalog revisions, expected nodes, preview and explicit acceptance still apply. Inspect `read-proposal` before `apply`; discovery and preview never write. Generated values, responses, fixtures and return expectations are admitted as ESM v7. Response-only commands report `syntaxOnly: false` and null `executionReadiness`; a command that also uses operations, attached file/inline handlers or exact numeric mode remains unadmitted. Pending handlers require unconditional event productions in ESM v23; response-only pending handlers are refused (`PLAY0696`). Generated properties on concepts with rules select V20; Refuted rules fail binding, Unproven rules warn, and opaque predicates remain Unsupported during reference execution. Null readiness is not proof that the whole application binds or that reference execution has every generation fixture. Canonical `executable-model` byte pages include `generated`, `response`, `generatedValues` and `thenReturns` when present. Pin `expectedModelRevision` and `expectedAttachmentManifestRevision` on continuation; stale revisions refuse without a page. Form response scopes and an official renderer response type remain downstream work. Inline-event extraction can prove its executable-byte invariant for admitted response-bearing commands; other refusal and comment-preservation rules still apply. Rename with `PreserveTrivia` to retain response comments; canonical rename can refuse a proposal that would drop comments. See the [response contract](../commands.md#generated-values-and-responses).

## Persona specification callers

`declaration-details` for `kind: "Persona"`, `view: "caller"` returns `caller`, policy `contributions` (kind, value, optional claim type, policy and location), and `refusal`. The caller is always authenticated. Refusal carries a policy, location and reason: `negation`, `nonLiteralClaim`, `roleClaim`, `opaqueImplementation`, `unresolvedPolicy` or `noPolicies`. `negation` covers a `not` over anything but roles, and a role that is both needed and excluded. A required role-URI claim refuses synthesis; an `or` skips alternatives requiring it. See [persona callers](../personas.md#persona-callers-in-specifications).

`find-fixtures` reports `role: "givenCaller"`, `origin: "persona"`, and the supplying `persona` and `policy` for synthesized caller atoms. `find-references` and rename index `given caller as` as a persona reference. `diagnostics` accepts `checks: "personas"` for opt-in coverage warnings and ambiguity information; it never runs this check implicitly.

## Specification tables

A specification summary includes typed `parameters` and `caseCount`. Its paged `cases` view returns `name`, `effectiveName`, `effectiveAddress`, `location` and `values`. Searching specifications lists an authored table once; resolving a derived address returns the table with `case` set.

`find-fixtures` accepts a table or derived `specification` address and an optional `case` name. Effective values add `table`, `case`, `origin: "case"` and `caseParameter`. Parameter references are available through `find-references`; table, case and parameter renames update their references and derived identities. A table address in `run-specifications` scope selects every row; a derived address selects one. Failure keys use derived addresses and source-bound failure messages name the case.

## Typed specification examples

Use `kind: "Example"` with `search-declarations`, `declaration-details`, `find-references` and `dependencies`. Example details report the authored underlying type and destination, with paged `values` and `generatedValues` views. Specification references point to the example; the example's `exampleType` dependency points to its underlying event, command or read model.

`find-fixtures` expands [typed examples](../specifications.md#typed-specification-examples) before selecting values. Each assignment reports its effective `target`, `value`, source `location`, and `origin`: `authored`, `example`, or `override`. `example` names the supplying declaration; `overriddenValue` holds the expression value replaced by an override, or null. Generated fixtures and destinations carry the same provenance. Expressions remain syntax, not evaluated results. Example resolution errors refuse the query rather than returning unexpanded values as effective fixtures. Omitted properties are not invented.

## Event source and stream inventories

`read-workspace` offers `event-sources`, `event-streams`, `event-source-details`, `event-stream-details` `command-routes` and the paged `event-source-diagnostics` evidence view. Supply `expectedRevision`; continuation pages also pin `expectedCatalogRevision`. Detail views require the exact `authoringKey` from the matching kind's inventory. Keys include application, kind, full owner path and name; physical handles remain separate. Duplicate sources make every child owner ambiguous, even if one duplicate alone declares that child. Detail requests return typed refusal rather than selecting a survivor. The physical inventory retains partial declarations and route candidates from errorful files without granting write eligibility. `inventoryComplete` and authoring diagnostics disclose incomplete parsed extent; otherwise noncolliding ownership is `incomplete`, not falsely `unique`, and confident details refuse with `IncompleteSource`. Parser/import and whole-assembly diagnostics are retained. Unresolved import placement is reported without an authoritative owner or key.

Detail pages use `detailShape: "compact-header-v1"`. The first `declaration` item is a compact header, not a full `syntax` subtree. Sources include `streamCount`; subsequent `stream` items page children in their physical parent's authored order. A stream that declares a [prefix](../event-sources.md#stream-id-prefixes) also carries `streamIdPrefix` in its declaration summary. Use `fullSyntax` to request full content separately through `read-ast`. `metadata` reports UTF-8 `idBytes` and `descriptionBytes`; values above 4096 bytes are omitted explicitly, not shortened. Follow `originalSource` to `read-document` byte pages for those exact values. Source inventory pages are bounded by both item count and serialized bytes, so `nextOffset` can advance by fewer than `limit` items. An oversized single identity item refuses with an actionable byte-read alternative; reducing the item count cannot shrink that item.

Generic source details, source dependencies and editor navigation use the same source-only physical confidence as the inventories. Unresolved placement candidates are not discarded before checking duplicate parents. Unknown root extent refuses confident selection even when one surviving declaration is readable; nonrouting event and operation resolution keeps its existing rules. `confidenceReasons` explains source inventory ownership, and reference edges expose `sourceConfidenceReasons`.

`declaration-details` adds source `streams` and command `route` views. The route view retains `authoredRoute` and every `ambiguousStreamCandidates` node; it does not claim effective routing. Dependencies include `commandEventSource`, `commandStream`, `specificationEventSource`, `specificationStream` and nominal identifier/key type links. Specification route references point at the qualified `Source.Stream` operand and belong to the specification, so `find-references` on either the source or stream includes its authored event routes. These classification links do not add slice dependency-graph edges or change timeline order. Source references are application-exact; stream references are exactly `Source.Stream`, without suffix guessing.

Sources, streams, scalar/composite command routes and specification routes are admitted by ESM v8. Inventories report construct readiness separately from `executionAvailable`, which requires successful whole-workspace binding. Catalog semantic IDs identify admitted declarations; logical authoring keys and physical handles remain separate. An invalid or partly unadmitted workspace never reports executable availability merely because it has a source declaration. Old syntax JSON omissions retain additive defaults. Use [typed authoring edits](authoring-tools.md#event-source-and-stream-authoring) or `propose-rename` for sources and streams with bound command and specification route repair; automatic routing diagnostic repairs remain unavailable. Strict malformed draft syntax content or merged syntax export refuses with `InvalidSyntaxJson`; a compact `read-ast` query can still expose replacement handles. `export-workspace` preserves exact original bytes, including invalid-but-editable drafts, rather than converting them to typed syntax.

Query `by` keys and supplied filter values obey their concept rules after authorization in every reference ESM version. Omitted optional filters are not validated. A violation is a Validation rejection, not an absent instance. One actionless queried call with one `then error` and no other outcome selects ESM v18; both `when query` and `then query … arguments` spellings use existing `thenQueries`/`thenErrors` members. Source tools preserve the malformed fixture without evaluating its rules during binding. `run-specifications` requires exactly Validation for this shape; Contract, Unauthorized and Unsupported do not pass. Consumers must explicitly admit v18. See [Query validation rejections](../specifications.md#query-validation-rejections).

## Embedding API

The `Cratis.Screenplay.Mcp` library targets .NET 10 and .NET 11 and references the Screenplay
compiler. Hosts can embed the server without launching or installing another
executable. The standalone `screenplay mcp <root>` command remains supported and
delegates to the same server. Cratis CLI/AI-distribution integration is delivered
separately; installing this library alone does not configure an AI client.

The public entry point is
`Cratis.Screenplay.Mcp.ScreenplayMcpServer.Run(string root, TextReader input, TextWriter output)`.
It returns `void` and serves one sequential connection until input reaches EOF.

| Contract | Behavior |
| --- | --- |
| Root | Existing physical application directory; the same scope and limits as the standalone command |
| Streams | Caller-owned; never disposed by the server; the caller selects UTF-8 encoding for stdio |
| Output | JSON-RPC responses only, flushed after each response; no console logging or encoding changes |
| Failures | Startup, transport and request-size failures propagate; request errors remain protocol responses |
| Effects | No installation, update or network operations; only explicit apply/recovery requests mutate model files |

`McpFailure` identifies server admission failures such as a rejected root or an
oversized request. File-system and stream exceptions also propagate unchanged.
Internal protocol, root and tool types are not public embedding APIs. Hosts own
process exit codes and any diagnostics outside the protocol stream.

## Model understanding

Syntax queries work independently of executable backend support. Inspect
`success`, diagnostic counts and coverage. Invalid source can produce a partial
index; it is never silently presented as a valid complete model.

`describe-application` summary reports model-wide `syntaxOnly` and
`executionReadiness`, including source declarations without routed commands.
Declaration details report the member's constructs and referenced command actions,
not unrelated global declarations. A plain command can therefore have
`syntaxOnly: false` while its application is syntax-only; neither that field nor a
null member readiness message proves the whole model executable.
Event sources, streams and direct-property/literal command routes are admitted by the
executable semantic model **v8**. Property paths remain unadmitted (`PLAY0268`), and file/inline handler commands require a constrained implementation attachment (`PLAY0800`); generated route sources fail binding with `PLAY0273`. `EventSource` declarations have application addresses;
`EventStream` addresses include their physical source owner (for example,
`Account.Transactions`). Command, specification and slice readiness lists every unadmitted feature when
property-path routes, operations ([#301](https://github.com/Cratis/Screenplay/issues/301)), computed query fields ([#1600](https://github.com/Cratis/Screenplay/issues/1600)), unadmitted handlers or exact numbers ([#285](https://github.com/Cratis/Screenplay/issues/285)) are present,
including dependencies on referenced commands. Generated values and responses are admitted from ESM v7, generated concept rules from v20, and structured generator extensions from v21; these are not listed as unadmitted. Exact numeric mode affects readiness across the application. `syntaxOnly` is a boolean;
`executionReadiness` is a nullable string that names each unadmitted feature and, where available, its tracking issue.
Ambiguous route/property syntax remains blocking; readiness never selects a route. Summary adds `describedCommandCount` and `describedCommandReadiness`: pending command handlers with unconditional `produces` are admitted by ESM v23, but reaching a body is Unsupported (`ImplementationBody`) in reference execution. `syntax-schema` describes this result-contract v1 rule, information `PLAY0695`, binding errors `PLAY0696` (no productions) / `PLAY0697` (conditional cardinality), and the need for explicit v23 consumer admission. File/inline handlers require a constrained implementation attachment (`PLAY0800`).

| Tool | Selection | Result |
| --- | --- | --- |
| `describe-application` | `view`: summary, children or declarations; optional `parent`, scope/kind/document filters | Compact counts or paged logical navigation |
| `find-declaration` | Required exact `name`; optional kind/scope/document | Paged matches; `includeContent: true` returns whole declarations with typed syntax in byte-bounded pages |
| `search-declarations` | Optional `name`, `match`: exact/prefix/contains, kind/scope/document | Compact scoped search |
| `declaration-details` | `address`, `kind`; optional `view` | Summary (including `description` and `documentation` wherever supported) or paged properties, occurrences, commands, specifications, produces, enum values, module/feature dependencies; explicit syntax view |
| `processing-record` | Optional `controllerName`, `controllerContact`, `offset`, `limit`, `expectedSourceRevision` | Paged declaration-derived controller inventory; not legal advice |
| `migrate` | Required `from` version; optional `to` (defaults to the compiler's version) and root-relative `document` | Read-only [migration](../migration.md) report: selected files with their changes, outcomes, reviews and remaining diagnostics. An optional top-level `diagnostics` array reports application and unselected-file diagnostics; errors affect the overall `outcome`. Both lists include fix `guidance` when available. With `document`, the report includes its migrated source when changed. Nothing is written |
| `find-references` | `address`, `kind` (including `Property`) | Paged resolved incoming references, ambiguities and incomplete property links, with owners/roles |
| `dependencies` | `address`, `kind` (including `Property`), direction incoming/outgoing; optional descendants/document | Direct indexed dependencies and resolution candidates; property outgoing follows mapping counterparts |
| `dependency-graph` | Optional view, from/to levels, scope, direction, kinds, includeTestOnly, evidenceLimit | Inferred slice/container/context edges, ordering cycles, story-order suggestions, unresolved references or checked dependency declarations |
| `find-fixtures` | Specification address, role, property, value, scope/document | Paged effective assignments with type, value, location and authored/example/override origin, including `when append` event payloads (`whenAppendedEvent`) and `for` destinations (`whenAppendedEventDestination`) |
| `find-assertion-gaps` | Optional scope/document | Slices without specifications declaring a `then` assertion, including `then denied` |
| `run-specifications` | Optional proposalId, exact specification address or semantic id, scope, offset, limit, expectedSourceRevision | Deterministic reference execution with passed, failed and unsupported results |
| `find-specification-obligations` | Optional module/feature/slice scope, document | Per-declaration specification obligations with met/unmet status and matching specification owners |
| `slice-readiness` | Optional scope, document, paging, includeExecution, admission, expectedToolVersion, expectedTargetVersion | Six independent evidence steps per slice, pinned to one source revision |
| `find-modeling-smells` | Optional scope/document, eventFanOutThreshold/propertyFanInThreshold | Information-level modeling questions; no compiler diagnostics |
| `trace-lineage` | Required property or screen field `address`; optional `direction` (`upstream`, `downstream`, `both`), offset, limit, expectedSourceRevision | Paged hop tree from the subject to where its value goes and where it comes from, with closed roles and break statuses |
| `diagnostics` | Optional `checks` (comma-separated names, codes, or `all`), `scope`, document | Paged diagnostics, severity counts, scoped declaration counts and affected scopes. [PLAY1220](../diagnostics.md#raw-expressions) is an ordinary warning, not an opt-in check or an automatic repair. [PLAY1259](../diagnostics.md#rehearsals) is an ordinary error on rehearsal selection and override policies that need command or query data |
| `read-document` | Required relative `path` | Exact original UTF-8 byte pages |
| `merged-document` | `view`: source, syntax or both | Canonical merged byte pages or explicitly requested typed AST |
| `list-storylines` | Optional storyline `name` | Every storyline with its title, description and steps in order; each step has its kind, reference, note and status `resolved` (with the element's kind, address and location), `ambiguous` (with candidates) or `missing`. See [storylines](../storylines.md). |
| `ui-profiles` | Optional profile `name` | Each ui profile's root template, shell options, appearance, selected theme and the theme and mode it resolves to, new screens default and shell diagnostics (PLAY0790-PLAY0799), the own templates applicable as root or new screens default, and the accepted appearance values; also the application's [design system](../design-system.md), every theme with its values and its resolved tokens and components per mode, and the design diagnostics (PLAY0916-PLAY0930) |
| `recommend-layout` | None | Size-admissible layout choices and recommendation |
| `syntax-schema` | Optional concrete `kind`; otherwise `offset` / `limit` | Paged names or a summary and typed schema fragment for one kind |
| `semantic-diff` | Each of `before`/`after` selects active workspace, path or export; legacy `beforeWorkspaceJson`/`afterWorkspaceJson` supported; optional offset/limit/expectedSourceRevision/includeAgentExposure | Paged authoring-structure comparison (or opt-in agent-exposure-diff/1) without rebinding the workspace |

The `syntax-schema` tool exposes [`approve by`](../commands.md#approval-by-role-preview) for source authoring. Executable validation refuses it with `PLAY1256`.

Names and kinds are case-sensitive. Logical address example:
`Projects.Registration.RegisterProject.RegisterProject`, kind `Command`.
Modules/features combine physical fragments; all contributing locations remain
available. Duplicate leaf declarations remain visible with diagnostics.

With `includeContent: true`, `find-declaration` may return fewer than `limit` matches to stay within the source page byte budget. Continue by passing `nextOffset` as `offset` and `sourceRevision` as `expectedSourceRevision` until `nextOffset` is null. If a single declaration cannot fit, the tool returns `ResponseTooLarge` rather than truncating it. Use `read-document` byte pages or select narrower `read-ast` children instead.

Navigation `scope` includes descendants unless `descendants: false` is specified. Dependency
aggregation uses `descendants: true` explicitly and does not imply transitive
runtime impact. For a property, pass `kind: "Property"` and append its member name to the owner's
address, for example `Projects.Registration.RegisterProject.RegisterProject.name`.
Properties remain absent from declaration listings. Event members at that address belong to the
current generation; historical shapes use `Owner.generationN.member` and carry `historical: true`
in their target details.

Property links cover explicit production, capture-append and projection mappings, case-insensitive
projection AutoMap, declarative conditions, query filter and lookup parameters, command read keys,
projection `from`, parent and removal keys, join `on` fields, screen/form bindings,
specification/example fixtures and assertions, and seed event assignments. Seed assignments
have role `fixture`, are owned by the seed entry, and resolve to the event's current
generation; the seed group's `for` event source id is not a property. Roles are
`mapping-source`, `mapping-target`, `automap`, `condition`, `key`, `screen-binding`, `fixture`,
`assertion`, `response`, `opaque` and `unclassified`. Links retain owner, location, resolution candidates and a resolved `otherEnd` when
known. An unresolved counterpart or opaque occurrence makes the property's `complete` result false,
with incomplete evidence retained at its source location. `dependencies` outgoing follows direct
mapping counterparts, not transitive property chains. Nested composite paths remain incomplete
evidence, not resolved member chains. Legacy command `reads` retains alias and qualified-view
candidates as incomplete evidence: the binder does not admit those reads. Event-source captures
link `$.member` through their declared `source events` inputs; external source items remain
incomplete. Policy readers include commands gated at module, feature and command levels, including
logical combinations of policies. These are authored links, not proof of executable admission.

Constraint property keys and command stream-id mapping sources are classified as `key`; command
response property sources are classified as `response`. Production route overrides are separate
from event payload mappings. Both dependency directions retain all direct mapping counterparts,
including mappings with multiple sources.

Opaque text naming a property is reported as `opaque`, never resolved as code. After the typed
indexers run, a completeness backstop scans each declaration referencing the property owner,
including the owner itself, query/example indirections and effective policy caller contexts.
It compares whole-word identifiers case-insensitively in the declaration's typed source text and
comments, counting quoted text conservatively. Every occurrence not covered by a classified link
is reported as `unclassified` incomplete evidence with owner, location and `reasons`. Same-named
properties in unrelated declarations do not affect completeness. External code contents and
external registrations remain outside coverage; results state their coverage. Declaration dependency graphs retain their explicit
declaration-reference coverage; property links do not add inferred slice edges.

### Discover typed syntax

Call `syntax-schema` without `kind` to page the concrete kind names. Pass an exact
name such as `ApplicationSyntax` to get that kind's summary, property types,
defaults and required fields. The fragment leaves out the full `$defs` catalog;
when a member references `#/$defs/ModuleSyntax`, call `syntax-schema` with
`kind: "ModuleSyntax"`. `offset` and `limit` apply only to the kind list. The
fragments are for authoring discovery, not standalone validators. The .NET
[`SyntaxSchema.For(kind)` API](../ast-authoring.md#typed-syntax-json) still returns
all definitions for validation.

For an application-root [`context` block](../context.md#application-declared-context-members),
inspect `ApplicationSyntax.context`, `ApplicationContextSyntax`, and `ContextMemberSyntax`.
These nodes declare named time-zone inputs, not values; a specification supplies the zone
for `calendar from $context.<member>` with `given time zone`.

A typed AST can describe source the executable semantic model (ESM) does not
admit. Use `read-workspace` with `view: "executable-diagnostics"` to inspect
binding refusals such as `PLAY0268`; see the [versioned ESM schemas](../executable-model-schema.md)
and the construct guides for admission details, including [commands and clock
operands](../commands.md#calendar-and-clock-operands), [concepts](../concepts.md),
[reactions](../reactions.md), [graphs](../graphs.md) and [screens](../screens.md).

The syntax schema describes `QueryParameterSyntax.matching` and `ScreenTableSearchSyntax`. A matching filter requires ESM v61. Property dependencies include the read-model properties on the left of its comparisons.

### Specification obligations

`find-specification-obligations` derives authored obligations, not runtime coverage. A **met** obligation says that a matching specification exists, not that behavior is fully covered or that the specification passes. Items carry a stable `ruleId`, resolvable `declaration` owner (address/kind), rule `location`, `subject`, `description`, `severity`, nullable `reason`, `status`, and matching `specifications`. The list is capped at 20 with `specificationCount` and `specificationsTruncated`; inspect the relevant slice's specification details for the complete inventory. Pages enforce both item and serialized-byte budgets.

| Rule ID | Obligation and matching evidence |
| --- | --- |
| `SPEC001` | Command success: a resolved `when` command, an outcome assertion, no error or denial |
| `SPEC002` | Each `require`: a resolved command action and exact explicit rejection message |
| `SPEC003` | Each command or concept validation rule: exact explicit rejection message; concept rules use commands accepting that concept |
| `SPEC004` | Authorized command/query (including module/feature gates): its resolved action and `then denied`; query actions use `when query` or one `then query` with no results and no other action |
| `SPEC005` | Each value-unique constraint: prior claim event, equal literal composite key through production mappings, different known destinations, and rejection |
| `SPEC006` | Read model: state/absence assertion or results asserted through a resolved query returning that view |
| `SPEC007` | Each projection `remove with`: append its resolved event or execute a command producing it; root removals require absence of the affected view, while child/nested removals require an assertion of the affected collection/object path. Variant-local removals match only that variant's view |
| `SPEC008` | Reaction: drive its event by append/command, fire its named or built-in trigger, drive a same-slice clock schedule, or explicitly redeliver to it; assert a declared produced event (including invoked-command events) or same-slice `then no events` |

Examples are expanded before matching. Ambiguous references do not meet obligations. Rejection rules without an explicit message remain `info`/`unmet`: a bare `then error` cannot distinguish individual rules. Opaque validation blocks report one information-level obligation rather than invented code rules. Syntax-only owners retain authored presence status but carry `info` and the executable-readiness reason. Competing claims use literal fixtures and direct command-to-event property mappings; unknown expressions do not prove an equal claim. A constraint's explicit message must match; without one, any rejection suffices alongside the competing-claim evidence. This is a deterministic presence heuristic, not simulation or proof of causation.

Optional `scope` must name exactly one module, feature or slice; unknown/ambiguous scopes reject. Scoped results include referenced concept validations and value constraints on selected events, even when declared at application level. Concept rejection evidence is matched across all commands accepting the concept, independent of the selected scope. `document` filters obligation owners by contributing source path. Use `offset`, `limit` (default 50, maximum 200) and `expectedSourceRevision`; continuation requires the first page's `sourceRevision`, and stale source is refused. The report preserves the compilation verdict and never adds compiler diagnostics.

### Slice readiness

`slice-readiness` is read-only. It reports slices in address order from one source snapshot. `scope` selects a unique module, feature or slice address; `document` limits the slice list to a contributing root-relative `.play` path, not the evidence considered for each slice. Page with `offset` and `limit` (default 50, maximum 200); continuation requires the first page's `sourceRevision` as `expectedSourceRevision`.

Each `page.items` entry has `sliceAddress`, `sourceRevision` and the six `steps` in the order below. Each step has `step`, `status` (`pass`, `fail` or `unknown`), `evidence` and `reason`. The steps are separate verdicts, not a deployment decision:

| Step | What counts |
| --- | --- |
| `authoring` | Authoring errors located in the slice. The response also summarizes application-wide diagnostics. |
| `binds` | Semantic binding of the workspace. A binding error attributed to the slice fails this step; binding blocked elsewhere is unknown. |
| `obligations` | Authored matches from the specification obligation rules; this is not execution or full coverage. |
| `specs` | Only with `includeExecution: true`: run the selected slice's specifications in memory using the reference runner and the host's existing execution limits. Disabled, unbound, unsupported, absent, cancelled or timed-out execution is unknown. |
| `stageAdmission` | Only matching caller-supplied evidence for this slice. Screenplay does not run `cratis render --check` or infer admission from an application-level result. |
| `implementations` | Always unknown until Screenplay #307 defines the implementation lock contract. |

Supply `admission` as an array of up to 256 records, each with a unique `sliceAddress`, `sourceRevision`, `toolVersion`, `targetVersion` and `status` (`pass`, `fail` or `skipped`). An entry counts only when its revision exactly matches the snapshot and its versions exactly match the request's `expectedToolVersion` and `expectedTargetVersion`. Omitted expected versions, revision or version mismatches, missing slice entries and skipped results are unknown. A matching verdict is labeled `caller-supplied`, not independently verified.

### Advisory modeling smells

`find-modeling-smells` is separate from compilation. Every finding has `severity: "info"`, a stable `ruleId`, a resolvable `declaration` owner, nullable `property`, and a `question`, never a prescription or a compiler warning. Its findings do not change the compilation verdict, including with `--warnaserror`. Identical syntax does not prove identical business meaning.

| Rule ID | Review question prompted by |
| --- | --- |
| `SMELL001` | Event name ending in `Updated`, `Changed`, `Edited`, `Saved`, `Modified`, `Deleted`, `Synced` or `Received` |
| `SMELL002` | Command name starting with the PascalCase word `Update`, `Edit`, `Save`, `Set`, `Manage`, `Get`, `Load` or `Fetch` (not longer words such as `Settle`) |
| `SMELL003` | Nonempty event property set identical to another event produced by a different command |
| `SMELL004` | Command producing more distinct resolved events than `eventFanOutThreshold` |
| `SMELL005` | Read-model property fed by more distinct resolved events than `propertyFanInThreshold` |
| `SMELL006` | Event property that nothing reads: no projection, reducer, reaction, condition or specification refers to it |

Names are case-sensitive. Property sets compare declared names, type names, collection and optional modifiers, independent of order. Descriptions, intent, payload values and code are not compared. Fan-out counts event targets, not repeated production clauses or operations. Fan-in follows explicit projection mappings and known-event automap, `every`/`all`, joins, nested/child property paths and variants, including synthesized `enters on` handlers. Effective automap excludes aggregate-only `from` blocks, explicitly mapped targets and consumed join sources; it matches compatible declared properties by case-insensitive name. An explicit mapping in an `all` block counts only the events whose payload supplies the value, that is, events declaring the first property of a path the mapping reads; literal, context, counter and clear mappings in `all` add no feeders. Unresolved references, imported event shapes and opaque code are not guessed. Thresholds default to 5 and accept integers from 1 through 200; a count equal to the threshold is not flagged.

`SMELL006` treats every indexed reference to an event property as a read, resolved through the same property links as `find-references`: automap, projection and reducer sources, keys, reaction and production conditions, opaque code references and specification assertions. Writes do not count: production and capture mappings, seeds and specification `given`/`when append` fixtures. Every property of an event counts as read when a reducer `on` rule or a reaction trigger with a `file` or inline code body handles that event, because the index cannot see into that code. Public contract events are skipped, because other services read them. Superseded event generations are skipped, so only the current shape is questioned.

`related` declaration evidence is capped at 20, with `relatedCount` and `relatedTruncated`. Pages use the same bounded item/byte budgets and revision contract as the obligations report. Scope must name one module, feature or slice; document filters finding owners. The report is read-only and has **no per-declaration suppression yet**. Choosing a source annotation or an external address/rule-ID suppression contract remains a separate language/tooling decision; no new `.play` syntax is accepted by this report.

### Field lineage

`trace-lineage` answers "where does this value come from, and where does it go?" in one call, using the same property-link index as `dependencies` and `find-references`. Pass an `address` that names one of:

- a command, event or read-model property: the owner's address followed by the member name, for example `Lending.Catalog.BookCatalog.CatalogEntry.title` or `Lending.Catalog.AddBook.AddBook.title`;
- a screen field: the address of the screen or form followed by the property the field, column or binding names, for example `Lending.AddBookInput.title` or `Lending.Catalog.BookCatalog.BookCatalog.title`.

An address that names nothing, or several, is refused. `direction` is `upstream` (where the value comes from), `downstream` (where it goes) or `both`, the default. Downstream follows the same mappings forward: a command property to the event properties its productions set, an event property to the read-model properties its projections set and the command properties a reaction's `invokes` sets, then a read-model property to the queries and screens that show it. A screen field that feeds a command (a form input) has only a downstream; a field that shows a read-model property has only an upstream. The subject of a screen field trace has role `screen-field`. Downstream through a command with a `handler` stops at an `opaque` break, because the handler owns what is produced. The CLI prints the same trace with `screenplay lineage` (see [the tool](../tool.md#trace-a-values-lineage)).

The result is a flat page of **hops**. A hop is a declaration member or the authored clause that connects two members. Each hop carries `id`, `parent` (null for the subject), `depth`, `direction` (`subject`, `downstream` or `upstream`), `role`, `status`, `kind` and `address` (resolvable through `declaration-details`; null only for literal, context and operation values) and `location`. Projection mappings add `mode` (`explicit` or `automap`) and `block` (`from`, `join` or `all`). The order is deterministic: the subject, then everything downstream depth-first, then everything upstream depth-first, siblings sorted by address and location. Several children under one hop are **branches**: real sources that all apply, such as two events feeding one property.

| Role | Meaning |
| --- | --- |
| `screen-field` | The subject when the trace starts at a screen or form field |
| `query`, `screen-display` | Downstream: a query returning the read model; a screen or form binding showing the property |
| `read-model-property`, `event-property`, `command-property` | Members along the trace; a command property is the model's input boundary |
| `projection-mapping` | Projection clause, explicit or AutoMap, in a `from`, `join` or `all` block |
| `production-mapping`, `capture-mapping`, `invocation-mapping`, `interaction-mapping` | Command or reaction `produces`, capture `append`, reaction `invokes`, screen action argument |
| `code` | A reducer, handler, trigger body or performer query |
| `screen-input`, `literal`, `context`, `operation`, `capture-source`, `external` | Terminals: a form field for the command, a constant, a `$context` or `$eventSourceId` value, a count/increment/decrement/clear, an outside source-item path, an event with an origin produced by nothing local |

`resolved` and `repeated` (a member already reached, with `repeatOf`) are not breaks. Every other status is a break: a leaf with a `reason`, past which the trace does not continue.

| Status | Meaning |
| --- | --- |
| `missing` | A hop that should exist does not; the placeholder's `role` names the absent clause, and it carries the producer's address when a producer exists but does not map the member |
| `ambiguous` | One authored name resolves to several declarations, listed as `candidates`; none is followed |
| `incomplete` | The index holds the link but cannot resolve it, for example a nested path, a child or nested projection scope or a raw expression |
| `opaque` | The next step is code; the hop names the declaration that owns it and the trace does not guess what the code reads |
| `truncated` | The budget of 500 hops or depth 24 is spent |

Every page repeats a summary computed over the whole trace: `hopCount`, `complete` (true only without breaks), `truncated`, `breakCount` and `breaks` (id, status, role, address and reason; at most 50, with `breaksTruncated`). Hops page with `offset` and `limit` (default 50, maximum 200) inside the standard byte budget; a continuation page requires `expectedSourceRevision`, and stale source is refused. The trace follows the current event generation and treats event-source identity as a `context` terminal. It is advisory and MCP-only: it does not prove runtime behavior, does not measure scenario or specification coverage, and does not apply structural completeness rules. See [decision 0099](https://github.com/Cratis/Screenplay/blob/main/decisions/0099-trace-lineage-reports-hops-as-a-paged-tree-with-closed-break-statuses.md).

### Reducer identity diagnostics

Ordinary `diagnostics` includes [`PLAY0690`](../diagnostics.md#reducer-instance-identity) as a Warning, with the query or reducer's source location. It compares statically known nominal producer destinations after observer filtering. It does not bind the executable model, read reducer attachment contents or execute opaque code. Unknown provenance suppresses the conclusion that depends on it. Severity summaries, scope/document selection and paging use the same rules as other source diagnostics; no `checks` option is needed.

### Role diagnostics

Ordinary `diagnostics` reports [`PLAY1258`](../diagnostics.md#roles) as an error on an assignable role that carries an `operator only` role, directly or through other roles.

### Completeness diagnostics

`diagnostics` accepts `checks` as comma-separated check names: `data-bindings`, `input-surfaces`, `field-origins`, `query-keys`, `event-consumers`, `navigation`, `personas`, `purposes`, `privilege` and `enum-pinning`, their diagnostic codes (for example `"PLAY0671"`), or `"all"`. An unknown name is an invalid parameter, and the error lists the accepted names. Selected findings are warnings and information merged into the ordinary severity summary and paged, source-revision-bound response, including scope and document filtering. Checks run only without whole-application source errors; `completenessStatus` otherwise reports `completeness checks skipped: the model has N error(s)`. `completenessCoverage` is `structure only; a finding is a prompt to look`. See [Completeness checks](../completeness.md) for exact rules and exemptions. No executable admission or code analysis is implied.

### Scoped diagnostics

Call `diagnostics` with `scope: "Projects.Registration.RegisterProject"` to check a module, feature or slice by its full case-sensitive dotted address. Descendants in the module, feature and slice hierarchy and declarations that directly reference them are included; same-named types, concepts and event sources are not descendants. An unknown, empty or ambiguous scope is refused with a clear invalid-parameters error. Unlike navigation tools, diagnostics always includes descendants and does not accept `descendants`.

The whole application is still compiled for reference resolution. The `summary` severity counts and `success` describe the selected scope and its direct dependents before document filtering or paging; the page contains diagnostics from that set, while `wholeApplicationSuccess` preserves the full compilation verdict. `declarationCount` counts the requested scope and its descendants, and `dependentDeclarationCount` counts additional direct dependents. `affectedScopes` lists their owning scopes (an empty string means application-level). `unresolvedEventConsumers` separately reports `referenceCount` and `scopes` for unresolved event references outside the reported declarations (an empty scope string means application-level). Their former targets cannot be proved after a rename or removal, so they do not change `affectedScopes`, scoped diagnostic counts or `success`; their errors remain part of `wholeApplicationSuccess`. `possiblyAffectedReferenceCount` counts only the remaining unresolved references outside the reported declarations, excluding both direct dependents and the unresolved-event category. `dependencyCoverage` states the reference index's limits. Scope-only fields are omitted from unscoped `diagnostics` responses. An optional `document` narrows only the returned page, not `success`, `summary`, the declaration population or affected scopes. An empty document page can therefore accompany `success: false` when the scope has an error in another document, matching unscoped diagnostics filtering.

Dependents are declarations, not entire slices, and inclusion is not transitive. Ambiguous reference candidates and unresolved references matching names declared in scope are included conservatively as direct dependents. Unattributable event consumers are reported in their separate category, and other unresolved references contribute to the possibly-affected count; neither category expands the diagnostic selection. Code, imports and other unindexed references do not establish impact. Diagnostics outside declaration ranges fall back to the file's import placement or selected slice. Diagnostics without a path or valid line are application-wide and included in every scope. This is not executable readiness or a replacement for a whole-application check. Use the affected scopes to choose wider checks. The `read-workspace` `diagnostics` view accepts the same optional `scope`, returns the same counts, impact and summary alongside its workspace envelope, and pins pages with `expectedRevision`. Without `scope` it remains a whole-workspace view. `scope` is rejected for other workspace views; `executable-diagnostics` remains whole-workspace.

Pages keep the existing `offset`, `limit` and `expectedSourceRevision` contract. Incremental/watch caching is not part of this filter.

Fixture values are syntax, not evaluated expressions. Text filtering is invariant
and exact. Field types come from their own unambiguous declaration, not a global
field-name lookup. Assertion presence is not runtime coverage. These syntax queries do not execute
specifications; use [`run-specifications`](#execute-specifications) to check outcomes. Compact specification summaries include `thenDenied` independently of
error counts and `whenAppendedEvent` independently of the `when` command. Appended
event references and dependencies carry the `whenAppendedEvent` role, not
`thenEvent`. Fixture roles are `givenEvent`, `whenAppendedEvent`, `whenRedeliveredEvent`, `thenEvent`,
`whenCommand`, `givenReadModel`, `thenReadModel`, `queryArguments`, and
`queryResult`; each role also has a `…Destination` form for explicit `for`
destinations. Event roles additionally expose `…Stream` (`property: "stream"`, qualified source/stream text), `…StreamId` (`property: "streamId"`, literal value), and `…NoStream` (`property: "no stream"`, `value: true`) rows from effective routes. Route, id, part and no-stream rows carry the route's authored/example/override origin and the example name. A whole-route replacement reports `overriddenValue` once, on the stream or no-stream row, as the replaced route's authored text. They share the occurrence ordinal with its payload and destination; a payload property named `stream` or `streamId` remains a separate ordinary event-role row. Composite routes expose one `…StreamIdPart` row per authored mapping, with `property` equal to the part name and its literal `value`, in authored order. Stream inventory and declaration summaries expose `streamIdParts` as ordered name/type declarations. Parts have AST handles but no declaration or semantic identity; typed proposals edit the three `streamIdParts` collections through `syntax-schema` and `propose-ast`. Missing routing lines produce no route rows, not default or inferred routing. `no stream` is legal on `then` events, redelivery locators and event example declarations; it is refused on effective `given` and `when append` steps. Route rows describe syntax, not execution results. Specification routes are admitted from ESM v8; the selected consumer must support that capability.

## Dependency graph

`dependency-graph` infers dependencies from explicit references inside slices. Edges
point from the consumer to the producer: A → B means A depends on B. It does not
inspect code, expression identifiers, property paths or runtime behavior. References
outside slices, such as module-owned forms, do not acquire an inferred slice owner.
Use `dependencies` for a declaration's scoped indexed references instead.

| Argument | Type | Default | Values / limits |
| --- | --- | --- | --- |
| `view` | String | `edges` | `edges`, `cycles`, `order`, `unresolved`, `declarations` |
| `from` | String | `module` | `slice`, `feature`, `module` |
| `to` | String | `module` | `slice`, `feature`, `module`, `context` |
| `scope` | String | Whole application | Exact, unambiguous module, feature, slice or context address; includes descendants |
| `direction` | String | `outgoing` | `outgoing` filters consuming nodes; `incoming` filters producing nodes in the edges view |
| `kinds` | String array | All kinds except test-only references | Any subset of the kinds below |
| `includeTestOnly` | Boolean | `false` | Allows specification references, including imported specification facts |
| `evidenceLimit` | Integer | `3` | `0`–`20` references per edge; counts remain complete |
| `limit` | Integer | `50` | `1`–`200` items |
| `offset` | Integer | `0` | Page offset; continuation requires `expectedSourceRevision` |
| `expectedSourceRevision` | String | None | The exact `sourceRevision` returned by the first page |

Kinds are `usesFactsFrom` (projections, reducers, constraints and concurrency event
lists), `reactsTo` (named event triggers), `decidesFrom` (read-model reads), `asks`
(command invocations and actions, including guarded alternatives and execute
fallbacks), `shows` (queries and screen navigation),
`verifiedWith` (specification events and commands), and `outsideTheModel`
(imported event contracts without a local producer). References to shared
application types, concepts, policies and triggers are excluded and counted.
Unresolved graph references never become edges. Reference capture for `reads`,
concurrency dimensions and event lists, and reducer headers and rules follows
.NET's UTF-16 identifier recognition: supplementary-plane letters are not word
characters in these declarations and do not create captured names.

`view: "declarations"` pages opted-in containers in syntax order. Each item has a `container`, header `location`, `declarations` (target text, resolved address, location and status `used`, `provisional`, `unused` or `invalid`) and counted `edges` grouped by consumer, producer, kind, coverage status and covering declarations. An edge is `declared`, `provisional` or `undeclared`, with its `coveringDeclarations` and an `evidence` array of reference names, roles, locations and ambiguous alternatives. `evidenceLimit` bounds that array per edge (default `3`, maximum `20`); `evidenceCount` stays complete and `evidenceTruncated` reports omitted references. A limit of `0` returns counts and coverage without evidence. Ambiguous ownership is always provisional, even when no declaration covers a candidate; it never raises an undeclared warning. A declaration used by certain evidence remains `used` even if other evidence is ambiguous.

This view checks each container against its own declarations, including descendant consumers. It always counts `usesFactsFrom`, `reactsTo`, `decidesFrom`, `asks` and `shows`; `kinds`, `includeTestOnly`, `direction` and level selectors apply to the inferred views, not to this inventory check. `evidenceLimit` bounds only the returned evidence, never the inventory check. Internal edges and producers in a proper ancestor's own slices are excluded. `scope` selects checked containers, including descendants. Use `declaration-details` with `view: "dependencies"` and kind `Module` or `Feature` to page authored dependency syntax, or [declared dependencies](../slices.md#declared-dependencies) for diagnostic rules.

Event names resolve to the earliest slice declaring the event, including inline
events and generations. Other names resolve to the earliest declaring slice;
read-model reads prefer projection/reducer builders, including variant outputs,
then fall back to shape declarations. Resolution ignores case and uses authored
order, with syntax order as fallback. This differs from the case-sensitive,
scope-aware resolution of `dependencies`. Multiple qualifying slices retain
`ambiguous: true` and the alternatives; repeated generations in one slice do not
create alternative owners. Same-slice references are dropped.

The response includes `success`, `sourceRevision`, `orderSource` (`authored` or
`syntax`), diagnostic summaries, coverage counts and `page`. Failed compilation
can leave a partial graph; it is not evidence that all dependencies are known.
An edges page has `source` and `target` with declaration kinds and dotted addresses,
`sliceEdges` (distinct consumer/producer pairs, regardless of kind), `references`,
`byKind` reference counts, distinct `consumers` and `producers`, and ordered
`evidence`. Each reference includes its consumer, producer, kind, role, name,
ambiguity, alternatives, test-only flag and source location. `evidenceCount` is
uncapped; `evidenceTruncated` tells you whether more evidence exists. Context
addresses use `context:Shipping`, so they cannot collide with a feature named
Shipping. Contexts are not local declarations; local node addresses and kinds
can be passed to `declaration-details` or `find-references`.

Container edges exist only between disjoint containers. Equal nodes and
ancestor/descendant pairs are excluded, including a feature and its own
sub-feature. Mixed levels work in the edges view; `cycles` returns no groups for
mixed levels. Same-level cycle items contain ordered `members`. The `order` view
pages per-container `container`, suggested `children` and `changed`, independently
of from/to levels. The `unresolved` view pages consumer, kind, role, name and
location. Scope filters cycle members, order containers or unresolved consumers;
direction applies only to edges. Scope resolves to one node before filtering its
actual descendants. An unknown address or an address shared by different node kinds
(for example, a slice and its sibling feature) returns JSON-RPC `-32602`. For an
ambiguous address, use an unambiguous ancestor or descendant scope, or omit scope.
Coverage also lists unused imports.

Cycles and order use only `usesFactsFrom`, `reactsTo` and `decidesFrom`. After
removing internal cycle edges, the suggestion puts producers first, with authored
rank breaking ties and cycle members retaining their relative order. It never
applies an edit or changes executable bytes, revisions or identities. The core
story traversal visits each feature's own slices before its sub-features.

The graph can find cycles that [timeline diagnostics](../imports.md#timeline-diagnostics)
do not report: `PLAY0517` observes projection and named-trigger event flow only.
For example, Library's Catalog consumes loan events while Loans reads CatalogEntry,
so the graph finds {Catalog, Loans}; the `decidesFrom` edge is outside `PLAY0517`.
See [Explore a model](explore.md#see-how-modules-and-features-depend-on-each-other)
for prompts.

## Event model board

Hosts that render MCP Apps views (`io.modelcontextprotocol/ui`) are also offered
`visualize-model`, which draws the application as an event model board, and the
`ui://screenplay/event-model-board.html` resource it is drawn with. With a
`proposalId` or a `sketch` of whole `.play` documents, the board shows what the
change would make of the application, and the result lists the drawn declarations
it adds and removes. Nothing is written.

A full result includes an opaque `revision` for its base documents. When polling
the disk model, pass that value as `knownRevision`. If the base still matches,
the tool returns `structuredContent.unchanged: true` and the revision without
returning the model. Omit `knownRevision` to always get the full disk model.
Calls with `proposalId` or `sketch` always return the full result.

See [See a model as an event model board with MCP](view.md).

## Paging and snapshots

Source queries return `sourceRevision`. When requesting a page after offset zero,
pass it as `expectedSourceRevision`. Changed bytes reject continuation, including
same-length edits. Current-workspace reads likewise require `expectedRevision`.
Caching never substitutes timestamps for exact disk checks.

Pages expose counts and continuation. Scope/filter/select the page before
requesting expensive typed content. Large single items or whole-tree responses
exceeding the response budget reject with a bounded alternative; they are not
silently truncated.

`read-document`, merged `source`, proposal content and workspace export use base64
byte pages. Offsets/limits count **decoded bytes**, not characters or base64 text.
Original-document reads preserve comments, BOM and line endings; merged source
is canonicalized.

## Execute specifications

`run-specifications` also runs the `specification` blocks written inside [state machines](../statemachines.md) and [workflows](../workflows.md) (ESM v36) and the graph specifications written in a slice with `given graph` or `then graph` ([graphs](../graphs.md), ESM v38). Their results are addressed `<StateMachineOrWorkflow>.<Specification>` or `<Slice>.<Specification>` and carry no semantic id; a document-scoped run does not include them.

`run-specifications` is read-only. It executes scenarios through the in-memory reference evaluator without applying or mutating proposals, writing files, executing attached code or contacting external services. With no `proposalId`, it runs the current model: an opened workspace keeps its identities; reopen it after source edits. Without an opened workspace, the tool reads the current root and its persisted identity state.

With `proposalId`, it runs that outstanding proposal's retained candidate, including its identity catalog and planned renames or advancements. The snapshot is not refreshed from disk: an externally changed base still runs the candidate you proposed, not the newer current model. This does not make a stale proposal applicable. Unknown, discarded or applied proposals return `UnknownProposal`; reopening the workspace also discards outstanding proposals.

All arguments are optional:

| Argument | Type | Meaning |
|---|---|---|
| `proposalId` | string | Outstanding proposal from this connection; omitted to execute the current model |
| `specification` | string | Exact, case-sensitive dotted module/feature/slice/specification address, or semantic id in the selected model |
| `scope` | string | Case-sensitive dotted module, feature or slice prefix; selects descendant specifications |
| `verbose` | boolean | Include full expected and actual snapshots on failure; defaults to `false` |
| `offset` | integer | Result offset, default `0` |
| `limit` | integer | Page size, default `50`, range `1`–`200` |
| `expectedSourceRevision` | string | Pin `sourceRevision` from the first response; required for nonzero offsets. With `proposalId`, pins candidate source, not current source |

A selection matching no specification is invalid parameters, not a pass. If both selectors are supplied, their intersection is used. Results are sorted by address. Counts and the overall outcome cover the complete selection, not just the returned page. Continue using `page.nextOffset` and pin `sourceRevision`; changed source refuses continuation. Responses exceeding the server's byte budget refuse rather than truncate.

A proposal run also returns `proposalId`; its `sourceRevision` identifies the candidate's source bytes. Use that same proposal ID and source revision for every continuation page. A wrong revision returns `StaleSourceRevision`.

The response contains `sourceRevision`, `outcome`, `discovered` (all specifications), `selected`, `executed`, `passed`, `failed`, `unsupported`, `executableDiagnostics`, `planIssues` and `page`. `executed` excludes unsupported scenarios. Each page item contains `address`, `semanticId`, `outcome` (`passed`, `failed`, `unsupported`), `executionOutcome`, comparison `failures`, and nullable `capability` and `reason`. `executionOutcome` is the evaluator's normalized result, so an expected rejection or denial can pass. Unsupported scenarios name the blocking capability and declared reason. A plan-admission failure returns its typed `planIssues` and marks selected scenarios unsupported.

A state-machine specification whose appended fact triggers an attached entry body includes `unevaluated`. This array identifies each body the reference evaluator did not execute. The state and other entry effects are still checked; `unevaluated` alone does not mark the specification failed or unsupported. Results without an unevaluated body omit the field.

When the evaluator reports a command, event, or read-model property type mismatch, `members` names the affected payload property. The message names the expected type. It may give an example or list up to five declared enum values. If a concept declares its own validation rules, the message omits the primitive example. For example: “Command property 'dueDate' expects DateTime with seven fractional digits and an explicit offset or Z (for example 2026-12-31T00:00:00.0000000Z); received '31.12.2026'.” The preview can be truncated; values of `pii` (or `personal`) and `secret` concepts are withheld. A raw `datetime-local` value lacks an offset and is not accepted as a `DateTime`.

Captures with `source events` run from typed `given` events and `when append` in ESM v9 and later. Incoming fields overlay per-key history; first arrival is added, unchanged state appends nothing, and captures run after settled reactions in semantic-identity order. Record fixtures over events are compile errors (`PLAY0701`); existing canonical `whenCapture` and `givenCaptures` over events execute as Unsupported. Keys must be required on every source event (`PLAY0700`); empty text keys reject execution. Children and nested scopes over events remain Unsupported. No reference run proves Chronicle redelivery deduplication or observer ordering.

An unbound model returns `outcome: "unbound"`, executable diagnostics and `page: null`, never an empty passing list. Failed, unsupported and unbound responses set `isError: true`; failed takes precedence over unsupported in the overall outcome. By default, `failures` contains only failed assertions and execution messages. Property differences show expected and actual values. Fact and query count mismatches list the actual names, without values; query identity mismatches identify which parts differ without showing arguments. Identical-looking lines are numbered so mismatches on different rows remain visible even when their keys are withheld. Set `verbose: true` to add full expected and actual snapshots and, when safe, effective fixture provenance for example-based scenarios. Both modes withhold values of `pii` (or `personal`) and `secret` concepts. A bound model with zero specifications has zero discovered: a pass is not a coverage verdict. See [`screenplay specs`](../tool.md#run-the-models-specifications) for the same evaluator from the command line.

## Release baseline

The committed `.screenplay/release-baseline.json` records which event revisions a
release admitted. It is independent of source, workspace, semantic and catalog
revisions. Admit with the [CLI](../tool.md); MCP never writes or repairs it.

`open-workspace` and `workspace-state` report `releaseBaseline`:

| Member | Contract |
| --- | --- |
| `status` | `absent`, `valid` or `unreadable`; unreadability never blocks opening or reading |
| `revision` | `brev1:` canonical hash; `brev1:absent` without a file, null when unreadable |
| `reason` | Unreadable reason, otherwise null |
| `entries` | Admitted revision count, null when unreadable |
| `violations` | Changed or missing revision count; null when the current model cannot bind |
| `checkFailure` | Check refusal when a valid baseline cannot be compared, otherwise null |

`list-release-baseline` requires an open workspace. It takes `offset`, `limit`
(default 50, maximum 200) and `expectedReleaseBaselineRevision` (required on
continuation). The response has `releaseBaseline` and `page`. Each entry has
`event` (contract ID), `revision`, `eventType`, `lastAddress`, `admittedIn`,
`admittedAt`, `status` and `path`. Status is `unchanged`, `changed` (with its first
differing stored path), or `missing`; `unknown` means the current model cannot
bind. An unreadable baseline returns its status with `page: null`, not an empty
verified set.

Property `generations[]` and event `eventRename` results carry
`mutability: {basis, releaseBaselineRevision, admittedIn}`:

| Basis | Property edits | Event rename |
| --- | --- | --- |
| `noBaseline` | Exactly one of `newGeneration` or `eventNeverPersisted` | Pins by default |
| `notInBaseline` | No flag defaults to `inPlace`; either explicit flag is honored | Does not add a pin |
| `baselined` | Only explicit `newGeneration`; otherwise `BaselinedRevisionImmutable` | Preserves stored name; `eventNeverPersisted` refuses |

`releaseBaselineRevision` is null only for `noBaseline`; `admittedIn` is set only
for `baselined`. `eventRename.pinAdded` reports whether the rename inserted a pin.
If any historical revision is admitted, a logical event rename preserves its pin.

Every proposal checks the complete candidate's resolved contracts before retention.
`BaselinedRevisionChanged` and `BaselinedRevisionMissing` refusals list all affected
revisions as `violations` (`kind`, `event`, `revision`, first differing `path`).
Shared concept, type or enum changes also count; descriptions and type names do
not. An unreadable baseline refuses event-contract changes with
`UnreadableReleaseBaseline`, but permits non-contract edits.

Proposals record `releaseBaselineRevision`. `read-proposal view=release-baseline`
reports retained baseline status, violations and a page of original event revisions
with their mutability; pin `expectedReleaseBaselineRevision` on continuation.
All proposal tools, `read-proposal` and `apply` accept that optional pin. Apply also
checks the retained baseline and resolved contracts again, returning
`StaleReleaseBaseline` if the baseline changed. Semantic-diff bytes are unchanged;
its retained disk baseline is not the release baseline.

## Model notes

Notes live outside source and executable revisions in the committed
[model notes sidecar](../model-notes.md). `open-workspace` and the `workspace-state`
status view include `notesRevision` and `notes: { status, reason, count }`.
Statuses are `ok`, `absent` and `unreadable`; reason is null when readable, revision
and count are null when unreadable. The absent revision is `nrev1:absent`.
Unreadable notes never block model opening or source edits.

`open-workspace` also returns `applicationIdentity`, the canonical `app1:…` text
needed by the Application part of a typed address; the domain name is not an identity.

`list-model-notes` requires an open workspace and returns `notesRevision`, `view`
and `page` (`revision`, `totalCount`, `offset`, `items`, `nextOffset`). Filters are:

| Argument | Values and default |
| --- | --- |
| `anchor` | `{ semanticId }` (including an orphan's ID), `{ application: true }`, a dotted `{ address, kind }`, a typed `{ kind, parts }` address or a current source handle |
| `scope` | Optional dotted module/feature/slice; descendants and ancestor notes |
| `kind` | `question`, `task`, `note`, `issue`, `evidence`; omitted selects all kinds |
| `state` | `open` (default), `resolved`, `orphaned`, `all` |
| `ref` | Exact reference identifier in `refs` or `resolution.ref` |
| `view` | `items` (default), `findings`, `evidence` or `evidence-gaps` |
| `evidenceIds` | Optional array of up to 10,000 nonempty strings, only for `evidence` and `evidence-gaps` |
| `offset`, `limit` | Item pages; at most 200 items, also bounded by serialized bytes |
| `expectedNotesRevision` | Optional on the first page; required when offset is greater than zero |

An item carries `note`, current `address`, `state` and nullable `orphanReason`.
Identified notes on ambiguous containers or their descendants also carry
`ambiguous: true`; they remain resolved. An unfiltered read, or an existing
`semanticId` filter, can inspect them even though new targeting is refused.
Orphans retain their durable note, return a null current address and reason
`unknown` when the catalog lacks the identity. `findings` returns one finding per
selected unresolved question: `noteId`, `severity: "info"`,
`code: "model-note.open-question"`, `message` and owning slice/container `address`.
These are host findings, not PLAY diagnostics. Use `state: "all"` to include
orphaned unresolved questions in a findings query.

`evidence` lists each live slice, command, event contract, read model and specification
in scope. Entries contain `semanticId`, `address`, `evidence` (references deduplicated
by ID) and `noteIds`. Only matching `evidence` notes anchored directly to the element
count toward its coverage. `evidence-gaps` returns just the entries with no evidence.
Both views return `unusedEvidenceIds`: the distinct supplied IDs not cited by matching,
non-orphaned evidence notes, sorted ordinally, or `null` if `evidenceIds` is omitted.
Matching notes on other anchors, such as properties or the application, also count
as citations. As in `findings`, continuation checks only `notesRevision`, not catalog
changes between pages.

`propose-model-notes` pins `expectedRevision`, `expectedCatalogRevision` and
`expectedNotesRevision`, and requires 1–200 `operations`. Each operation has
`operation` and these additional fields:

| Operation | Fields |
| --- | --- |
| `add` | Required kind, text, author, and exactly one anchor or target; optional refs |
| `edit` | Required id; optional kind, text, refs (replaces the whole refs list) |
| `resolve` | Required id and resolution: by, text, author; optional semanticId, ref. specification/description require semanticId; external-decision requires ref |
| `reopen` | Required id; clears resolution |
| `reanchor` | Required id and exactly one anchor or target |
| `remove` | Required id; explicitly removes the note |

Anchors are `{ semanticId }` or `{ application: true }`. A target can also be an
address (`{ address, kind }` or the typed address used by move) or a current
`{ revision, documentId, path }` source handle. Dotted Module, Feature and Slice
addresses select logical declarations across imported files. Module and Feature
headers repeated at the same address merge into one declaration, whether written
explicitly or supplied by import placement. Other declarations are not collapsed;
genuinely ambiguous dotted addresses refuse.

Discover a typed address from `read-ast`'s `address` or `read-workspace view=semantics`.
You can also build it from names and the `applicationIdentity` returned by `open-workspace`. For example, a Module target has this shape
(replace the Application key with that response's exact value):

```json
{
  "kind": "Module",
  "parts": [
    { "kind": "Application", "key": "<applicationIdentity from open-workspace>" },
    { "kind": "Module", "key": "Orders" }
  ]
}
```

Modules, nested Features and Slices gain deterministic identities before binding
when every document parses and places. Dotted, typed and handle targets anchor to
those containers without substitution. In-slice declarations still need binding;
unidentified declarations fall back to their nearest identified owning
slice/feature/module/application. Both `add` and `reanchor` report **every**
such substitution in `substitutions`, including when reanchor leaves the note
unchanged. Each entry carries the original `target`, resolved `anchor`, resolved
`address` and `reason`; review it before applying. Document and authoring-key
anchors refuse. References use `{ id, url? }`; URLs must be absolute HTTP(S) and
are never fetched. Text and author are nonempty, trimmed and at most 16384
characters. Each note has at most 100 references. The sidecar permits at most
10000 notes and 4 MiB UTF-8. Author is unverified free text; ID and timestamps are
server-generated, not client inputs.

`open-workspace` and `workspace-state` report `containerIdentities` when container
identity targeting has problems. It contains `complete`, `containers` entries
(`address`, `reason`, `assigned`) and `documents` entries (`path`, `reason`).
Container reasons are `ambiguous`, `idCollision` or `incomplete`; document reasons
are `unparsed` or `unplaced`. Incomplete source prevents all new assignments until
every document parses and places. Existing assignments are retained. New targets
on unavailable containers or descendants refuse with the same reason in every
form, including semantic-ID anchors. Repeated Module/Feature fragments count as
one logical declaration; duplicate Slices do not.

The response includes `success`, `proposalId`, `notesRevision`,
`afterNotesRevision`, `addedNotes` IDs, `substitutions`, `changeCount: 0`,
`stateChange` and review guidance. A failed batch retains nothing and writes nothing.
`read-proposal view=notes` returns before/after notes revisions and a page of
`{ id, before, after }` pairs; pin `afterNotesRevision` as `expectedNotesRevision`
on continuation. Existing `apply` journals the retained notes plan; it verifies
notes revision and exact original bytes without requiring another notes parameter.
Source/AST/rename/move/property proposals and proposal reviews add `orphanedNotes`
IDs for notes their resulting catalog would orphan, plus `notes` status/reason/count.
If notes are unreadable, `orphanedNotes` is null (unknown), not an empty proven set,
and `notes.status` is `unreadable` with its reason. Unknown note `view` or `state`
values are rejected as `InvalidArguments`, including direct server-side calls.
Rename and move never rewrite
the notes file.

`UnreadableNotes` refuses note reads or writes without auto-repair.
`NotesRevisionDrift` refuses stale notes proposals/apply; paged revision mismatch
uses the usual stale revision error. `StaleRevision` covers workspace/catalog
changes. `PendingOperation`, `RecoveryRequired` and `UnknownProposal` retain their
[recovery behavior](recovery.md). Invalid operation shapes/targets are invalid
arguments or failed requests, never successful partial batches.

## Workspace tools

| Tool | Required arguments | Optional arguments |
| --- | --- | --- |
| `repair-capabilities` | None | None |
| `open-workspace` | None | `applicationName`, `path`, `workspaceJson`, `includeContent` |
| `read-workspace` | `expectedRevision` | view (`source-map` for compiler source locations; `repairs` for typed diagnostic repairs; `implementation-requirements` for code attachment requirements; `executable-model` for canonical ESM bytes), offset, limit, `expectedModelRevision`, `expectedAttachmentManifestRevision`, `screens` |
| `read-ast` | `expectedRevision` | documentId, path, kind, name, semanticId, view, includeContent, offset, limit |
| `read-occurrences` | `expectedRevision` and one selection | `target` handle, or one of `path`/`documentId` and both `line`/`column`; `offset`, `limit` (1–200) |
| `propose` | Expected workspace/catalog revisions, operations | Explicit migrations/retirements, includeContent; legacy single-operation form supported |
| `propose-ast` | Expected revisions, formatting | operations, documents, validation, referencePolicy, migrations/retirements, includeContent |
| `propose-source` | `expectedRevision`, `expectedCatalogRevision`, `formatting`, `documents` | validation (`Authoring` default or `Executable`), referencePolicy (`Safe` default or `Draft`), semanticRenames, eventRenames, retiredSemanticAddresses, retiredEventAddresses, includeContent |
| `propose-repair` | `expectedRevision`, `expectedCatalogRevision`, `diagnosticCode`, `subject` handle, `formatting` | `line` for a `PLAY0565` concept-line repair or one `PLAY0825` authorize directive, `pinRepairEvidence`, `expectedRepairEvidenceRevision`, includeContent; use the discovered `requiredFormatting`. `PLAY0479`, `PLAY0565` and `PLAY0653` support `PreserveTrivia` or explicit `CanonicalizeTouchedDocuments`; other repairs require `CanonicalizeTouchedDocuments` |
| `propose-rename` | Expected revisions, target handle, expectedName, newName | formatting, validation, includeContent, `eventNeverPersisted` (boolean, default false) |
| `propose-move` | Expected revisions, target address, newParent address | targetHandle, newParentHandle, formatting, validation, includeContent |
| `propose-property` | `expectedRevision`, `expectedCatalogRevision`, `action`; rename/remove: `target`, `expectedName` (rename also `newName`); add: `owner`, `expectedOwnerName`, `name`, `type` | `alsoRename` or `alsoRemove`; add: `optional`, `hops`, `fixtureValue`; `newGeneration`, `eventNeverPersisted`, formatting (`PreserveTrivia` default), validation (`Authoring` default), includeContent |
| `propose-records` | `expectedRevision`, `expectedCatalogRevision`, Pascal-case `name`, `properties` (one or more `name:Type` strings) | `references`, `search`, `slices`, `into`, `module`, `feature`, `plural`, `includeContent`; see [Scaffold a standard record](authoring-tools.md#scaffold-a-standard-record) |
| `propose-number-enum-members` | `expectedRevision`, `expectedCatalogRevision`, unnumbered enum `subject` handle, `formatting` | validation, includeContent; only `CanonicalizeTouchedDocuments` is admitted; never renumbers numbered or mixed enums |
| `propose-extract-inline-event` | `expectedRevision`, `expectedCatalogRevision`, inline event `subject` handle, `formatting` | validation, includeContent; only `CanonicalizeTouchedDocuments` is admitted |
| `propose-inline-event` | `expectedRevision`, `expectedCatalogRevision`, standalone event `subject` handle, `formatting` | validation, includeContent; only `CanonicalizeTouchedDocuments` is admitted; refuses unless meaning is provably preserved |
| `expand-layout` | Expected revisions | layout (`single`, `module`, `feature`, `slice`; default `slice`, one file per slice), validation, formatting, referencePolicy, includeContent |
| `read-proposal` | proposalId | `expectedRepairEvidenceRevision`, view (`agent-exposure-diff` for explicit allowlist findings; `semantic-diff` for structural impact; `implementation-requirements` for attachments; `notes` for note before/after items; `release-baseline` for mutability and violations), documentId, offset, limit, expectedSourceRevision, expectedNotesRevision, expectedReleaseBaselineRevision |
| `export-workspace` | expectedRevision | proposalId, offset, limit |
| `workspace-state` | None | view, proposalId, expectedStateRevision, offset, limit |
| `list-release-baseline` | None | offset, limit, expectedReleaseBaselineRevision |
| `list-model-notes` | None | anchor, scope, kind, state, ref, view, evidenceIds, offset, limit, expectedNotesRevision |
| `propose-model-notes` | expectedRevision, expectedCatalogRevision, expectedNotesRevision, operations | None |
| `discard-proposal` | proposalId | None |
| `apply` | proposalId, expectedRevision, expectedCatalogRevision | includeContent, `expectedRepairEvidenceRevision`, `expectedReleaseBaselineRevision` |
| `recover-workspace` | operationId | None |

`expand-layout` guards relative module, feature and slice sibling order in each
scope before creating a proposal, using the timeline's ordering root: the sole
document, an importing `application.play`, or the unique importer not itself
imported. An import-less `application.play` can coexist with that importer. With
no ordering root, expansion uses path order and discloses this in the existing
proposal `review` text. Imported children retain their parent-relative positions
among other container members on collapse, and header comments stay with their
physical declarations. Order does not change executable-model bytes or identities.

Use `propose-source` for whole `.play` text, `propose-ast` for typed node/document
edits, and `propose` for executable-only exact byte operations. The two authoring
tools require explicit formatting consent and share identity continuity, reference
policy and proposal review. `propose-source.documents` accepts `create-document`
(`path`, `stableKey`, `source`, optional `encoding`: `Utf8` or `Utf8WithBom`),
`replace-document` (`documentId`, `source`), `remove-document` (`documentId`),
`move-document` (`documentId`, `path`) and `rename-document-key` (`documentId`,
`stableKey`). It accepts no node `operations`. Each document is targeted at most
once per batch. Source is parsed with final-set import placement and then passed
to the typed authoring transaction. Parse/import errors return `SourceParseFailed`
with located `authoringDiagnostics` and no proposal ID; other validation failures
use the ordinary authoring rejection. Accepted source-only models can report
`executableReady: false`; `Executable` never falls back to `Authoring`. Review
with `read-proposal`, including exact bytes, dropped comments and introduced
executable errors, before `apply`. See [whole-source authoring](authoring-tools.md#propose-whole-source-documents).

`tools/list` supplies nested argument schemas. Revisions, IDs and handles come
from the server; do not infer them from names or line numbers.

`read-workspace` views: documents, semantics, eventContracts, diagnostics,
executable-diagnostics, source-map, repairs, implementation-requirements, handler-intents, handler-intent-details, named-rule-intents, named-rule-intent-details, typed-contexts, executable-model, api-description, ui-contract and capability-manifest. The `source-map`
view pages the compiler's semantic entries ordered by semantic ID: `semanticId`,
`role` (Declaration or Description), identity `origin`, `documentId`, `path`,
and exact `span` (zero-based UTF-16 start/length and one-based start/end
line/column). `available` is true only when compilation succeeded; otherwise
entries are empty. `executableDiagnosticsCount` and `executableDiagnosticsView`
(`executable-diagnostics`) are always present, including when the map is available;
read that paged view for errors and warnings. An empty page alone is not evidence
of successful compilation. Continuations require the current `expectedRevision`
as usual. Attachment changes can alter compilation availability between pages
without changing the workspace revision. The
`implementation-requirements` view pages implementation requirement envelopes
by role, owner address, optional member, language or
file, `RequirementId`, context/result contract versions, `RequiredCapability`,
`AttachmentResolution`, content hash, semantic/document ID and source line/column.
Each item also carries `bodySpan` (start/end-exclusive UTF-16 offsets and one-based
start/end line/column) and `bodyLines` (run-length-encoded `{line, column, count}`
entries: each run starts at the one-based original `line` and dedented starting
`column`, and covers `count` consecutive lines with that column; adjacent lines
with different columns start new runs). The existing `line`/`column` identify the directive,
not the code body. For inline code the offsets refer to the `.play` document; for
a resolved `file` they refer to the attached file, beginning at offset 0, line 1,
column 1, and `bodyLines` is empty. An inline block without parser positions
has `bodySpan: null` and an empty line map. An unresolved file has `bodySpan: null` and an
empty line map. Columns count UTF-16 code units; a tab is one column, and CRLF
occupies two offsets but one line break. Pagination remains by requirement, with
the usual response-size limit rather than a truncated body map.
A `QueryPerformer` item also carries `queryShape`: `readModel` (`name`, `semanticId` and `address`; the identity and address are null when the read model is unresolved), `cardinality` (`One`, `ZeroOrOne` or `Many`), `delivery` (`Live` or `Snapshot`) and ordered `arguments` — the caller-supplied `by` keys followed by the filters, each with `name`, `kind` (`Key` or `Filter`), `type` (as the executable model describes types, or null when unresolved) and `optional`. `authorization` says who may call the query, resolved as for any other query (the policies of the module, the feature path and the query, combined): `null` when no policy applies, `{ kind: "policy", name }` for a policy reference (a policy that is anonymous access is recognizable by name in the application's policies) and `{ kind: "And" | "Or", left, right }` for a combination. Every other role reports `queryShape: null`. The shape does not affect `attachmentManifestRevision` and is not exported into the canonical ESM.
The `typed-contexts` view pages descriptors in requirement and use-site order. Failed compilations expose only resolved command-handler shapes, explicitly `isWrapperReady: false`, with `available: false`; do not generate a wrapper from these. Each item carries requirement ID, role, context version, matching model revision (null for failed compilations), operation ID, ordered members, a transitive `types` table of concept/composite definitions, portable type (including shaped payload properties), nullability, derived status and semantic source identity/path (including literal `constantValue` and current `eventRevision` where applicable). The `implementation-requirements` view embeds only a small `typedContext: { count, operationIds }` reference, including count zero or multiple use sites; get members from `typed-contexts`. Unused policies have no wrapper-ready descriptor. Workspace and proposal views return `descriptorContractRevision: 1` and `available`; continuation requires `expectedDescriptorContractRevision: "1"` in addition to the usual workspace revision. An unknown contract revision refuses continuation. This revision is independent of `attachmentManifestRevision`, whose content-hash semantics are unchanged. Neither view exports descriptor bytes into the canonical ESM. A host must pair the sidecar and ESM from the same compilation and check provenance before rendering.

The MCP server loads implementation attachments from its trusted physical root for content hashing ([#244](https://github.com/Cratis/Screenplay/issues/244)), with warnings for refused files (`PLAY0430`–`PLAY0434`). It refreshes contents on each workspace operation, including when only the attachment changes; neither attachment text nor diagnostics enter persisted identity state or workspace revisions. For a file attachment whose contents could not be supplied, the content hash is empty;
bodied reducers no longer block binding. The `implementation-requirements` response includes `attachmentManifestRevision`, a deterministic hash of all requirement IDs, content hashes and resolution states. Legacy continuations (`offset > 0`) without `expectedAttachmentManifestRevision` remain valid but unpinned to attachment content. Clients can pin continuations by passing the response's revision as `expectedAttachmentManifestRevision`; when supplied, a changed manifest refuses the page with `StaleRevision`, even when `expectedRevision` is unchanged. Start again at offset zero after any refusal. Rejected compilations still expose
attachments without admitting an executable model. Document results contain root handles. `read-ast` returns
original occurrences, names, child counts and existing identities. Its `children`
view selects a parent document/path. Typed content is opt-in.

## Property change planner

`propose-property` supports `action: "add"`, `"rename"` and `"remove"` on command, current
event and non-key read-model properties. `target` and each additional selection
are original `read-ast` handles, with exact expected names. `alsoRename` and
`alsoRemove` contain `{target, expectedName}` objects for their matching action.
Only explicitly selected properties change; a resolved chain does not authorize
extra edits. Off-chain same-named fields appear in `notChanged` with `reason: "offChain"`.

For add, the required fields are:

| Parameter | Type and meaning |
| --- | --- |
| `owner` | Revision-bound `read-ast` handle of the command, current event or read-model declaration |
| `expectedOwnerName` | Exact original declaration name |
| `name` | New unqualified property name; existing names refuse |
| `type` | Authored type text, such as `String` or a concept name; does not create a concept |
| `optional` | Boolean, default false; use this flag rather than an optional suffix in `type` |
| `hops` | Array, default empty; each entry is `{at, name}` at another declaration or `{at, value}` at a `produces`, `from` or capture `append` block |
| `fixtureValue` | Optional literal source text; required when a non-optional addition has existing fixture or assertion occurrences |

Declaration hops use the owner's added type. Mapping hops supply the target's
value expression. AutoMap satisfies a same-named projection hop. Every selected
event producer and read-model consumer needs a mapping decision or a compatible
AutoMap source. Required fixture values are added to existing specification steps,
examples, query results and every seed entry of the selected event, including entries
without assignments; optional properties do not add fixture values. Missing required
`fixtureValue` refuses with `FixtureValueRequired` and lists the seed occurrences.
`target`, `expectedName`, `newName`, `alsoRename` and `alsoRemove` are invalid for
add; add-only fields are invalid for rename/remove. Off-chain hops refuse.

Reference policy is always `Safe`. Rename rewrites proven mappings and fixtures;
it inserts an explicit projection mapping when the unselected counterpart would
lose AutoMap. Remove refuses with remaining readers, removes writers and fixtures,
and marks removed assertion values `weakensAssertion: true`. Seed assignment renames
report `fixtureRewritten`, removals report `fixtureRemoved` with `weakensAssertion: false`,
and required additions report `fixtureAdded`. Unselected inputs
remain `chainCandidates`, not implicit removals. Type changes and nested composite
paths, read-model keys, opaque/unclassified text and unsupported spans are not
inferred or rewritten. Inline events require extraction first.

Without a release baseline, selected event fields require exactly one of
`newGeneration` or `eventNeverPersisted`. With a baseline, unadmitted current
revisions default to `inPlace`; admitted revisions require explicit `newGeneration`. The flags choose one mode for all selected events and select
no extra fields. Both true returns JSON-RPC `-32602`. The current generation alone
can be edited in place; older generations are immutable. Advancing creates one
new generation per selected event owner, retaining old property identities and
assigning new ones for the new shape. Command/read-model renames retain IDs.

The normal retained proposal response adds `property`, also returned by
`read-proposal` for every view:

| Member | Contract |
| --- | --- |
| `action`, `target` | Requested action; original property address for rename/remove or candidate property address for add, owner kind and optional generation |
| `changed` | Original address, owner kind, indexed role, `change`, source `location`, `weakensAssertion` |
| `notChanged` | Off-chain property address, kind and `reason: "offChain"` |
| `needsDecision` | Refusal reason, subject and candidate addresses/kinds/roles/locations |
| `chainCandidates` | Unselected chain address, kind, role and reason |
| `generations` | Required array of `{event, from, to, mode, mutability}`; canonical EventContract addresses, stable address order, one entry per selected event owner |
| `deployableWithoutTransformation` | False when any candidate event has several generations; no transformation is inferred |
| `evolutionDraft` | True when any `generations` entry has mode `newGeneration`: a source draft only, with no migrator declared and no deployment, replay or migration readiness |
| `extractedInlineEvents` | Required array of inline event addresses extracted into their slice by the same proposal; only removal with `newGeneration` extracts |
| `esmVersionChange` | Selected ESM version pair, or null if unchanged or unknown |
| `esmVersionKnown` | Whether the candidate bound, independently of authoring acceptance |

`change` is one of `renamed`, `removed`, `mappingRewritten`,
`explicitMappingInserted`, `fixtureRewritten`, `fixtureRemoved`, `added`,
`fixtureAdded`. Generation mode
is `newGeneration`, `eventNeverPersisted` or `inPlace`. Each event retains its own original
revision; in-place edits report equal `from` and `to`. `generations: []` means no
accepted planned event-contract edits, not a successful proposal. There is no
singular `property.generation` alias. This tool had no published singular result;
that does not establish compatibility with independent external implementations.

Refusals return `success: false`, no writable partial candidate, and a
`failureKind`: `HopNotOnChain`, `PropertyReadersExist`,
`EventContractChangeRequiresDecision`, `HistoricalGenerationImmutable`,
`InlineEventRequiresExtraction`, `AmbiguousPropertyReference`,
`OpaquePropertyReference`, `UnsupportedPropertySpan`, `SourcesRequired` or
`FixtureValueRequired`. Ordinary stale revision,
formatting, compilation and identity-migration checks still apply. Structural
edits need explicit canonical formatting consent; trivia preservation never falls
back silently. Review exact bytes, identities and `view: "semantic-diff"`, then
use the ordinary journaled `apply`.

## Rename occurrences

Discover `read-occurrences` with `tools/list`; it is not part of v1
`repair-capabilities`. Results carry workspace revisions, the selected `target`,
`rename.available` and any `rename.reason`, ambiguous `candidates`, and a `page`
of exact identifier spans. Each span includes `documentId`, `path`, a 1-based
`line` and UTF-16 `column`, UTF-16 `length`, and `role` (`Declaration` or
`Reference`). Continue at `page.nextOffset` using the same selection and revision.
The read reports targets as unavailable if the rename requires canonical formatting
or edits beyond identifier replacements and event pins. It returns no partial spans;
use `propose-rename` to preview those changes. The read does not validate a
replacement name or store a proposal. See
[Rename without hand-editing references](authoring-tools.md#rename-without-hand-editing-references).

## Handler intent inventory

### Command named-rule intent views

Use `read-workspace` with the current `expectedRevision` and `view: "named-rule-intents"`. Coverage is **CommandNamedRule** only. It works without successful ESM binding and pages occurrence handles, owner identity/origin, member, hint count and selected source. Pending entries have no requirement ID; provisional owner IDs are not authoritative. Equal attached rules retain their existing distinct `#n` allocation. Colliding physical owners claim no attachment identity, and unresolved placement appears as separate refusals.

`named-rule-intent-details` accepts either `subject` (a revision-local occurrence handle, including pending) or an attached `requirementId`, not both, and pages ordered hints. Continuations require `expectedCatalogRevision`; stale workspace/catalog revisions refuse. Selection is not execution evidence. Existing `implementation-requirements` and `typed-contexts` views expose the bound attached predicate contract without treating hints as code. Edit through `propose-ast`, preview and explicit `apply`; no inventory call reads code files, realizes intent or confirms it.

### Handler intent views

Call `read-workspace` with the current `expectedRevision` and `view: "handler-intents"`. Coverage is **CommandHandler** only, independent of ESM readiness. Paged entries expose owner address/ID, requirement ID, identity origin and explicit provisional status, hint count, file/language, derived pending/file/inline state, and the handler AST handle. `executableReady` is true only after successful whole-workspace binding with a matching Pending CommandHandler requirement. `admission` is `described` then, `refused` for a pending command that is not admitted, or `authoring-only` for file/inline handlers. True means ESM admission, not an implemented or executable body. The inventory selects links from syntax; it does not read implementation files or report confirmation/freshness.

For ordered hints, use `view: "handler-intent-details"` with `requirementId`, `offset` and `limit`. Both views require the returned catalog revision as `expectedCatalogRevision` on continuation, as well as `expectedRevision`. Stale workspace/catalog revisions refuse rather than mixing snapshots. No attachment-manifest pin is needed for these model-only views. `implementation-requirements` exposes `attachmentResolution: "Pending"`, ordered `hints`, `hintCount`, `provisional` and `ambiguous`. Successfully bound requirements are never ambiguous. Hints do not affect `attachmentManifestRevision`; they guide the fill, not the stub contract.

Discover `HandlerSyntax`, `ImplementationSyntax` and `ImplementationHintSyntax` with `syntax-schema`. Existing `propose-ast` operations edit hints, wrapper and payload under `validation: "Authoring"`; preview with `read-proposal`, then explicitly apply. Unwrapping retains an attachment, while unwrapping pending metadata is refused. No tool confirms code or invokes AI. Other owners' wrappers and the lock/drift lifecycle remain deferred. See [AST edits](../ast-authoring.md#handler-intent-edits).

## Canonical executable model export

Call `read-workspace` with `view: "executable-model"` and the current
`expectedRevision`. When compilation succeeds, the response has `available: true`,
`schema` (`cratis.screenplay.esm`), `schemaVersion`, `languageVersion`,
`semanticVersion`, `modelRevision`, `attachmentManifestRevision`, `totalBytes`,
and `page` (`revision`, `totalBytes`, decoded-byte `offset`, `byteCount`,
`bytesBase64`, `nextOffset`). `limit` is decoded bytes, 1–196608 (default 49152)
for this view; other workspace views use 1–200 items (default 50).
`expectedModelRevision` applies only to `executable-model`; `expectedAttachmentManifestRevision` applies only to `executable-model` and `implementation-requirements`. Other views ignore these arguments, and `implementation-requirements` ignores `expectedModelRevision`.
`screens: true` admits the model's screens to the paged model (see [UI contract](../ui-contract.md#screens-in-the-executable-model)). Admitted screens require at least ESM v42, or a later version when a screen needs one. Admission can raise the model's version but never lowers it, and a model without screens is unchanged. The argument applies only to `executable-model`. Pass it on every page so the pinned `modelRevision` stays the same. A screen reference the executable model does not hold refuses the call with `ScreensRefused` and the reasons.
Decode each `bytesBase64` page and concatenate in offset order until `nextOffset`
is null. For every subsequent page pass `expectedRevision`,
`expectedModelRevision` and `expectedAttachmentManifestRevision` from the first
response with `offset` set to the prior `nextOffset`. A changed revision refuses
continuation without bytes; restart at offset zero. The result is precisely the
canonical UTF-8 bytes from `SemanticModelSerializer.Serialize` and may be read
with its strict `Deserialize` reader. The 1 MiB structured-content response cap
still applies; the maximum byte page fits the cap.

If compilation failed, `available: false` points to `executable-diagnostics`
and contains no model bytes or last-good result. Successful compilation does not
promise any target can realize the model. The exported ESM alone is neither an
equivalence proof under [decision 0013](https://github.com/Cratis/Screenplay/blob/main/decisions/0013-equivalence-for-screenplay-code-round-trips.md)
(which also compares attachment hashes) nor a runnable attachment bundle: attachment
bodies are absent. The view is read-only, not a way to edit the ESM; use typed
workspace proposals for changes.

## HTTP API description and UI contract

`read-workspace` with `view: "api-description"` pages the OpenAPI 3.1 document of
the executable model's HTTP API: every command and query with its route, method,
payload, authorization and observable delivery. It is exactly what
`OpenApiDocument.Write(ApiDescription.For(model))` and
`screenplay export --format openapi` write. Without an executable model the
response has `available: false` and no bytes, as for `executable-model`.

`view: "ui-contract"` pages the stack-neutral `screenplay-ui/1` JSON of every
screen, exactly what `UiContractJson.Write(UiContractBuilder.For(workspace))` and
`screenplay export --format ui` write. It needs only the sources: without an
executable model it is still available, with `modelRevision: null` and no
identities or routes inside.

`ui-contract` and `executable-model` with `screens: true` report
[behavior the export leaves out](../ui-contract.md#behavior-the-export-leaves-out).
Every byte page has `undescribedBehaviorCount`. The first page also has
`undescribedBehaviors`, an array with the owner kind and path, behavior name
(if named), trigger, command and screen targets, and source location. The array
is empty when nothing is reported. These fields are outside `page` and do not
change the bytes it contains.

A screen that places an extension component (`component <System>.<Component>`)
carries it in the Scene layer with what the restored contract says about it, and
lists the extensions it needs in `extensions`, so a host can activate their
backends ahead of use. See [Extension components](../screens.md#extension-components).

Both views page decoded bytes like `executable-model`: `limit` is 1–196608 bytes,
the response carries `format` (`openapi-3.1.0` or `screenplay-ui/1`),
`modelRevision`, `totalBytes` and `page`, and every later page passes
`expectedRevision` and, when the first response had one, `expectedModelRevision`.
See [Describe the HTTP API](../api-description.md) and [UI contract](../ui-contract.md).

`view: "capability-manifest"` pages the [explicit agents allowlist](../agents.md#capability-manifest)
as `screenplay-capability-manifest/1`, exactly the bytes from `AgentCapabilityManifestJson.Write`
and `screenplay export --format capability-manifest`. It does not export the ESM and its contract version
is independent of ESM versions. A successful complete compilation and an `agents` block are required.
Otherwise `available: false` carries `refusal` (`CompilationErrors`, `NoAgentsBlock` or
`DescriptionTooLong`) and no bytes. `DescriptionTooLong` also names the `operation`; the manifest-only
limit is 1024 Unicode code points and nothing is truncated. An explicit empty block emits an empty array.
Descriptions are untrusted text; escaping is not prompt-injection protection. `approvalRequired: false`
is not authorization. Only the explicit allowlist, with the token-kind, token-scope and runtime authorization
checks, can constrain calls. Consumers must match exact canonical identity plus kind and fail closed on
absent or unknown contracts, shapes, properties or ambiguous registrations. Nested features remain an
ordered non-empty `features` array; see the [schema](../capability-manifest-v1.schema.json).

This view uses the same byte paging envelope (`format`, `modelRevision`, `totalBytes`, `page`). Pin
`expectedRevision` and `expectedModelRevision` on later pages. A continuation whose manifest becomes
unavailable refuses with `StaleRevision`, never bytes from another allowlist.

## Repair contract v1 and pinned evidence

`repair-capabilities` is read-only and takes an empty argument object. It needs
no open workspace. Its `structuredContent` identifies
`schema: "cratis.screenplay.mcp.repair-capabilities"`, `schemaVersion: 1`,
`repairContractVersion: 1` and the same assembly `serverVersion` as `initialize`.
The [narrow response schema](https://github.com/Cratis/Screenplay/blob/main/Documentation/screenplay/mcp/repair-capabilities-v1.schema.json) covers capabilities,
evidence metadata and the failure discriminator, not every MCP feature.

`PLAY1276` has no repair capability. Removing the parameter or argument, or opening a screen instead is the author's choice.

`PLAY1264` has no repair capability. Moving or removing `include unmatched joins` requires a decision about which instances should receive the mappings.

`PLAY0787` offers a canonical-formatting repair from an exact deprecated Studio text-rule pattern to the equivalent ordinal literal comparison, preserving the rule's message and severity. Discovery is read-only; review the revision-bound proposal before explicit apply.

The `diagnostics` and `executable-diagnostics` views expose optional [diagnostic guidance](../diagnostics.md#valid-forms). `propose-repair` can replace an unknown type for `PLAY0008`, `PLAY0165` or `PLAY0273` when there is a verified suggestion. Other occurrences of those codes do not offer a type replacement.

The contract advertises `PLAY0787`, `PLAY0166`, `PLAY0478`, `PLAY0563`, `PLAY0564`, `PLAY0614`, `PLAY0653`, `PLAY0661`, `PLAY0683`, `PLAY0684`, `PLAY0688`, `PLAY0701`, `PLAY0469`, `PLAY0516` and `PLAY0664` through `propose-repair`. `PLAY0469` removes a command identifier copied into an event payload. It changes the event contract and retires semantic addresses, so its capability entry sets `contractChange` and `retiresSemanticAddresses`; it requires individual review and canonical formatting and does not support pinned evidence or fix-all. `PLAY0516` and `PLAY0664` require canonical formatting and do not support pinned evidence. `PLAY0701` rewrites a given/when capture record to a given event/when append fixture only for a capture with exactly one `from` event, using the specification subject and preserving its fields. It requires individual review and canonical formatting and does not support pinned evidence or fix-all. Multiple `from` events have no repair, and `PLAY0700` always requires an authored key decision. `PLAY0688` replaces a refuted generated-concept rule with the strategy-derived `matches` pattern, preserving its message and severity; it requires individual review and canonical formatting and does not support pinned evidence or fix-all. `PLAY0661` completes missing command-read key parts only with unique same-named compatible sources; queries and trigger reads are not repaired. `PLAY0683`/`PLAY0684` raise NanoID size or bytes count to at least 64 random bits using the concept subject, including across documents. `PLAY0683` also offers a unique constraint using the command-property subject when exactly one production maps it to exactly one event property. Both generation repairs require individual review and canonical formatting and do not support pinned evidence. `PLAY0653` removes duplicate compliance markers from one concept header with `PreserveTrivia` and does not support pinned evidence. `PLAY0614` declares the translation direction (`inbound` or `outbound`) and is offered only when exactly one direction is consistent with the slice; it requires individual review and does not support pinned evidence. Guarded interaction repairs (`PLAY0563`/`PLAY0564`) require individual review and canonical formatting, refuse trailing-comment relocation, and do not support pinned evidence. The original `PLAY0166`/`PLAY0478` actions retain
`CanonicalizeTouchedDocuments` and optional evidence pinning v1. Existing
repairs outside this contract remain available to legacy clients. Feature support
comes from negotiation, not a CLI version or an ESM version. Initialize with MCP
`2025-06-18`, send `notifications/initialized`, check `tools/list`, then read the
capabilities. Consumers validate the fields they use, tolerate additive response
fields and refuse unsupported contract majors or malformed responses.

To opt in for either action:

1. Read `diagnostics` and `repairs` from `read-workspace`. Both return
   `repairEvidenceRevision`. Supply it as optional `expectedRepairEvidenceRevision`
   on further workspace reads so attachment drift refuses a page.
2. Send one selected `propose-repair` request with `pinRepairEvidence: true` and
   `expectedRepairEvidenceRevision`, alongside the existing revisions, subject and
   formatting consent. Both evidence fields are required together in this mode.
3. The retained response includes `repairEvidence: { beforeRevision,
   candidateRevision }`. These opaque, bounded `re1:` revisions cover source and
   catalog revisions plus the authoritative attachment loader's text inputs and
   loading/refusal diagnostics, including missing and unreadable states. They
   include inputs even when an unsuccessful or unsupported binding omits a compiled
   requirement. Unreferenced files and implementation locks are not evidence.
4. Preview every changed document and identity-state byte page, then explicitly
   apply. `read-proposal` returns the same evidence metadata. You may echo
   `beforeRevision` as `expectedRepairEvidenceRevision` on preview or apply;
   the server enforces the retained pin even when that optional field is omitted.

Pinned candidates never refresh readiness silently. Validation loads attachments
from the final candidate sources under the approved root, retaining those exact
inputs and loading diagnostics separately from the base snapshot. Unchanged missing,
unreadable, refused or oversized attachment warnings do not themselves invalidate
a pin; existing repair eligibility still applies. Fresh base and candidate loads
must match their validated evidence; otherwise retention returns
`RepairEvidenceDrift`, without creating a proposal or repeating the selected repair
transaction. Changed resolution or loading diagnostics are refused, not re-proven
by a refresh.

A pin also requires disjoint attachment inputs and planned writes. The server checks
all model-selected base and candidate references, including absent or unreadable
files, against source and parent-directory writes, identity state, the recovery
journal and the server-selected operation's staging, backup and rollback paths.
Rollback paths include every original document index, even unchanged documents;
the original sources also belong to recovery because rollback restores their
access settings. Overlap returns `RepairEvidenceWriteConflict`
before any accepted preview is retained. Existing hard links and filesystem-resolved
case aliases count as overlap; uncertain missing-path aliases fail closed with the
same kind. On Windows, plausible DOS 8.3 tilde aliases also fail closed when a
planned long-file creation or replacement, or parent-directory creation, could
generate the missing name and filesystem metadata cannot prove separation. This
can conservatively refuse a name that the volume would not actually generate; unrelated missing
names remain eligible. The server does not impose Windows short-name rules on
Unix filesystems. This is not a ban on `.play` attachments: a file outside the
recovery-owned source set remains eligible if otherwise disjoint. No attachment,
implementation lock or directory is written to establish disjointness.
Capabilities advertise `evidence.plannedWriteOverlap` and
`evidence.plannedWriteOverlapFailureKind` for this opt-in refusal.

All proposal-backed previews recheck both snapshots under the approved root, as
does the final pre-install check after staging, including write-overlap admission.
Pinned installation keeps the validated candidate; it does not refresh proof after
writing. Drift requires rediscovery and a
fresh selected proposal. You can discard a stale proposal without reading it.
Workspace/catalog revisions, exact `.play` set/bytes and identity-state preimages
remain independently authoritative. Workspace and ESM serialization are unchanged.
Legacy requests without either evidence field retain attachment refresh behavior.

Tool failures add `failureKind` while preserving `success`, `error`, `message`,
conflicts and recovery fields where already present. JSON-RPC errors preserve
`code` and `message` and add `error.data.failureKind`. Admission kinds include
`InvalidJson`, `InvalidRequest`, `UnknownMethod`, `InvalidArguments`,
`FormattingConsentRequired`, `UnknownRepair`, `UnsupportedRepair`, `UnknownProposal`,
`RootChangeRefused`, `StaleRevision`, `DiskDrift`, `IdentityStateDrift`,
`RepairEvidenceDrift`, `RepairEvidenceWriteConflict` and `LimitExceeded`. `ProposalRejected` retains its detailed
conflicts; `PendingOperation` requires workspace-state inspection. Apply failures
report `ApplyRolledBack`, a specific refusal kind, or `RecoveryRequired` as
appropriate. A failed explicit `recover-workspace` also returns
`failureKind: "RecoveryRequired"` with its existing status, conflict and retained
recovery instructions. `RequestFailed` and an unfamiliar kind must not be
interpreted as proof that an apply made no changes. Never parse message prefixes.

Cancellation notifications are ignored (`cancellation.supported: false`). EOF,
process failure or `ApplyOutcomeUnknown` after dispatch leaves the outcome unknown;
never retry apply automatically. Reconnect, inspect `workspace-state` and require
separate approval for recovery. Journaled apply assumes an exclusively owned root;
the pre-install evidence check is not a kernel-atomic lock across files or a
crash-atomic multi-file guarantee. Nondestructive tool annotations do not authorize
writes or substitute for user-approved roots and explicit Apply.

## Diagnostic repair workflow

Page `read-workspace` with `view: "repairs"` and the current `expectedRevision`.
Each item includes `diagnosticCode`, diagnostic `location`, a revision-bound
`subject` handle, a typed operation summary, `requiredFormatting`, optional `title`,
`canFixAll` and `retiredSemanticAddresses`. A contract-changing `PLAY0469` repair
has `canFixAll: false` and lists the payload property's retirement. Supply the code and subject to
`propose-repair` with both current revisions and explicit
`formatting: "CanonicalizeTouchedDocuments"`. The server regenerates the repair
from the current compiler diagnostics, never from a message string or supplied
text edit. The `validate csharp` repair is an identity replacement: canonical
printing performs the migration by reprinting the **whole touched document**.
Whitespace and other legacy forms in the file can also change. A repair that
would drop a comment anywhere in that document is refused with a typed
`RepairWouldDropComments` conflict. Missing formatting consent fails with
`FormattingConsentRequired`; `PreserveTrivia` cannot perform the migration.
Unknown, ambiguous and unsupported repairs fail closed; stale workspace/catalog
revisions return typed conflicts. A successful response retains the same proposal
as `propose-ast`: use `read-proposal` to inspect exact before/after bytes,
then call `apply` explicitly. Neither discovery nor
proposal writes. Available repairs are `PLAY0166` (infer an undeclared produced
event), `PLAY0478` (change routing from an allocated destination to the command's
identifier, with an explicit routing-change title and `canFixAll: false`), `PLAY0469`
(remove an inline identifier payload copy), `PLAY0471` (remove a redundant event
pin), and `PLAY0397` (`validate csharp` migration). See the
[repair conditions](authoring-tools.md#fix-a-diagnostic) before choosing one.
Discovery verifies acceptance and comment preservation for the first four, with
their routing, consumer or model-preservation checks. `PLAY0397` discovery identifies
the recipe only; its proposal may still be refused. These no-input repairs never
choose production destinations. `PLAY0470` is separately advertised in
`repair-capabilities.intentActions`, not `actions`, and discovered through
`read-workspace` with `view: "repair-intents"`.

For `PLAY0470`, `propose-repair` requires `destinationIntent`:
`{version: 1, productions: [{subject, for, route}]}`. Supply exactly one entry for
every event-production occurrence of the diagnosed command, including conditional,
repeated-event and already-explicit occurrences. `subject` is the production handle;
`for` is a non-null typed `ExpressionSyntax` from `syntax-schema`. `route` is either
`{kind: "Legacy"}` or `{kind: "Named", source: <handle>, stream: <handle>}` using
the exact uniquely resolved declaration handles. The containing command is the
request's `subject`. Both revisions and `CanonicalizeTouchedDocuments` consent
are required. `destinationIntent` is rejected on unrelated repairs.

Intent discovery exposes command and production handles, actual diagnostics,
existing expressions, conditions, authored/effective route context, version and
review requirements. Page the entire command before selecting; the server never
supplies missing intent or copies a sibling. The only edits fill missing `for`
members. Existing explicit expressions must be structurally equal and named routing
must remain unchanged. Fix-all and pinned repair evidence v1 are unsupported.
Validation is always `Executable`; an unrelated workspace blocker refuses the
whole proposal, with diagnostics and no applyable subset.

Read retained `production-destinations` and `production-destination-identities`
views through `read-proposal`. Each result has `summary` and a bounded `page`:
count is limited to 200 and source rows to 192 KiB per page. A single oversized row
is refused without truncation. The summary states `baselineExecutableAvailable:
false`, `preservationProven: false`, candidate versions and binding success, command
default/route, counts and identity continuity. Rows disclose original omission or
expression, submitted expression/route, resolved property/type and candidate
routing. `MadeExplicit` and `ExplicitUnchanged` describe syntax; effective routing is
`EstablishedFromInvalidModel`, never an invented before-destination. Authoring and
executable diagnostics use their existing proposal views.

Only explicit `apply` installs the exact retained proposal. Retention and the last
pre-install check independently refuse attachment overlap with source, identity,
journal, staging, backup and rollback writes, including physical aliases and
uncertain alias resolution. Source/file-membership, catalog/state or referenced
attachment availability, bytes and diagnostics drift invalidate the preview;
request and review a new proposal, never silently re-plan. These checks do not
extend ordinary unpinned repairs' guarantees. `RolledBack` is failure with verified
restoration; `RecoveryRequired` preserves recovery evidence and blocks ordinary
operations. Inspect `workspace-state` after an unknown outcome and never retry or
recover automatically. See the
[explicit-intent procedure](authoring-tools.md#establish-production-destinations).

## Editing and validation

`propose-ast` creates, replaces, removes or moves typed nodes/documents in one
atomic proposal. Disjoint edits in one file compose before validation. Typed
whole-document replacement can repair parser-invalid source without node handles.

### Logical parent moves

`propose-move` accepts `target` and `newParent` as `{kind, parts}` semantic addresses,
using the same typed parts returned by the identity inventories. Copy the complete
address, including its application identity. Optional `targetHandle` and
`newParentHandle` must resolve to the same logical declarations. Both expected
revisions are required. Formatting defaults to `PreserveTrivia`, validation to
`Authoring`; formatting consent and executable validation work as for rename.

It moves a Slice to a Feature, a Feature to a Module or Feature, or one Command,
EventContract, ReadModel, Projection, Query, Reaction or Capture to another Slice.
Modules, screens, constraints, specifications on their own and inline
`produces event` declarations do not move; a declaration written in more than one
fragment refuses. Every assigned
subtree declaration gets an automatic semantic migration and every affected event
contract an event migration. Event names and identity pins do not change. Qualified
typed references, including container `depends on` references and interaction
`navigate to`, `execute` and `refresh` operands, are repaired. Named-behavior
parameter operands stay unchanged; their declaration-valued `uses` arguments are
bound and repaired at the attachment's scope. Arguments used for multiple target
domains refuse with the behavior and parameter named.

No-op moves, collisions, capture or ambiguous references, descendant destinations,
disallowed parent kinds and any identity loss refuse with structured conflicts.
Inherited `authorize` and screen `on`/`uses` bindings must not change. Interaction
continuity compares resolved targets as well as attachment text, so identical
attachments that resolve to different screens, commands or queries refuse. When the
original model is executable, the candidate executable model is compared by
preserved identity, allowing only container ownership changes; differences refuse.
Authoring-only source still has inherited binding and reference continuity checked.

A declaration move carries the specifications of its source slice that cover only
it. A specification covers a declaration when it is a matching specification of one
of that declaration's `find-specification-obligations` obligations, or when its
`when` step names the declaration (command, query, appended event, redelivered
reaction, trigger or capture). Only declarations of the source slice count, and
coverage comes only from obligations and the `when` step; a `then` read-model or
result step counts because it meets SPEC006. A specification that covers
the moved declaration and a staying one refuses the move, naming both. After the
proposal, obligations are compared by rule, owner address (rewritten through the
move) and subject: an obligation met before that is unmet after, or a new unmet
obligation, refuses. The executable model comparison also allows the moved
declarations to change slice; reducers and constraints stay with their slice, and a
move that changes them refuses by name. Unqualified references are not rewritten: a
move that would change what one resolves to refuses and asks for it to be qualified
first. The report adds `specificationsCarried`, the current addresses of the carried
specifications.

Split subtrees move all fragments together. Inline and restated-header fragments
remain in their documents. Restated headers outside the file's import-placement
scope remain authored headers; only the actual placement scope is header-less.
Literal placing imports that directly own the moved fragment move to one authored destination
(or a single own-named file for a split destination); placing globs and ambiguous
split destinations refuse. An empty metadata-free wrapper fragment can be removed,
but the old logical parent remains. Files are never relocated; `expand-layout` is
a separate operation.

The proposal response and every `read-proposal` response include `moveReport`:
`identityMigrations` (domain, unchanged id, previousAddress and currentAddress),
`retired: []`, `referenceRepairs` and `fragmentsMoved`. Review the usual source,
dropped-comment and semantic-diff views before the existing `apply` tool.

`propose-rename` coordinates logical declarations, fragments, supported typed
references and assigned identities. Event sources, streams, composite stream id parts, examples and specifications are supported rename targets. A part's `EventStreamIdPartSyntax` handle selects its declaration and every bound mapping in command routes, specification routes, examples and redelivery locators. Part order, mapping order, values, encoded stored ids and catalog identities are preserved; sibling name collisions and unproven mappings are refused. Source rename migrates its catalog entry and owned streams atomically; existing pins stay unchanged, while unpinned renames change stored names. Pin before renaming a declaration with stored events; underlying event, command and read-model renames update example type references. Examples have no ESM identities. It preserves trivia by default. Ambiguity,
name capture, opaque text naming the old or new name, unsupported spans or resolver
disagreement that affects the target refuse automation. It is not global text replacement or automatic property-schema evolution. Systems and abilities are not rename targets; an `invokes System.Ability` reference does not block an unrelated rename.
Typed references include refusal-branch constraints and produced events, plus the event and reaction named by `when redelivered`. Reaction rename proposals update those references. Safe rename refuses constraints: their names are executable identity, so a rename starts an empty constraint index and changes default rejection messages. Use explicit coordinated typed edits when that contract change is intended. Refusal branches and `$refusal` values bind and execute from ESM v19; `when redelivered` and `then no events` bind and execute from ESM v17. Their indexed roles are `refusalConstraint`, `refusalProduces`, `whenRedeliveredEvent` and `redeliveryReaction`; redelivery dependencies are test-only `verifiedWith` edges, not timeline-order dependencies.
Source and stream renames repair bound command and specification routes and migrate catalog addresses while preserving their existing IDs. Existing pins stay untouched, and no pins are added automatically; add `id` with a typed edit when an external stored name matters. `eventNeverPersisted` has no effect on these renames.
Placement references are refused, not rewritten: renaming a slice, feature or module a hook names (`button` or `default ... slice <Slice>`, in a layout, template or a lower level's outlet), or a query a picker reads (`choose from query <Query>`), names the reference to change with coordinated typed edits. `propose-property` refuses renaming a read-model property a picker shows (`show <property>`). `find-references` reports the same references with the roles `hook`, `pickerQuery`, `changesOutlet` (a lower level's `outlet <name> inherits|extends|overrides`) and `show` (a slot's `show <Screen>`). Slot names and outlet item ids (`hide`, `before`, `after`) are local to the template that declares them and are not rename targets.

Event renames retain an existing `id` pin or insert the previous name by default.
`eventNeverPersisted: true` omits a new pin and removes a redundant pin equal to the current name; a pin naming an earlier identity is kept. A rename
that inserts a pin also refuses comment loss or duplication.

Event pins that differ from the display name select ESM v16 and carry the effective stored name as `storedName`; equal-name pins keep the earlier version and bytes. Consumers must explicitly admit that version or refuse the model. Proposal and `read-proposal` responses retain the compatibility `eventPinWarnings` array, now empty because `PLAY0686` is retired. Invalid pins, generation disagreements and stored-name collisions are binding errors; review those diagnostics before applying. Source and stream pins are unaffected.

`propose-extract-inline-event` moves a declaration into its owning slice and makes
an implicit destination explicit. It requires canonical formatting consent,
byte-identical canonical ESM, unchanged catalog assignments and every comment
preserved exactly once.

`propose-inline-event` is the opt-in reverse: it moves a standalone event into its
only production, under the same checks, and refuses with a reason when it cannot
prove that meaning is preserved. See [Inline a standalone event](authoring-tools.md#inline-a-standalone-event).

Two independent choices control AST authoring:

- **Validation:** `Authoring` requires valid full-language source and identity
  continuity. `Executable` also requires backend binding; strict `propose` stays
  executable-only.
- **Reference policy:** `Safe` is the default. It rejects new unresolved/ambiguous
  model references and unintended capture. `Draft` reports deliberate unresolved
  debt but does not waive structure, identities or existing-binding protection.

Identity migration refusals use conflict kind `InvalidIdentityMigration` and return
`identityMigrationIssues` on rejected `propose`, `propose-ast` and `propose-source`
results. Each item has `arguments` (input array names) and `address` with only `kind`
and typed `parts`, matching the MCP address schema. Stale renames identify both
endpoints in `semanticRenames` or `eventRenames`; invalid retirements identify
`retiredSemanticAddresses` or `retiredEventAddresses`. Missing continuity lists
rename and retirement as alternatives, not instructions to retire an identity.
Events have both semantic and event-contract assignments, so both must be addressed,
as must all assigned descendants. The conflict message contains the same details.

Source acceptance is not executable readiness or proof of business correctness.
Explicit valid reference edits differ from an untouched reference changing meaning.

Formatting policies are `PreserveExactSource`, `PreserveTrivia`, and
`CanonicalizeTouchedDocuments`. For `propose-source`, `PreserveExactSource` writes
supplied text verbatim after final-placement parse, intended-AST equality, merged
compilation and the usual identity, reference, source-transition and release-baseline
checks. Comments, alignment, blank lines, CRLF and a missing final newline are kept;
replacement BOM policy comes from the original, creation BOM policy from `encoding`.
It emits no `PLAY0288`. For example, replacing `application.play` with source that
adds `import "Notifications/Notifications.play"`, alongside creation of that file,
does not reformat the supplied surrounding text. `propose-ast` has no source witness
and exact mode still refuses edits requiring printing.

Verified `PreserveTrivia` patches cover identifiers, literal
values, whole property mappings and event-pin insertion/removal, and must reparse
to the intended AST; unsupported patches reject rather than silently canonicalizing.
Structural `propose-source` changes in trivia mode are refused with guidance to
use `PreserveExactSource`. `CanonicalizeTouchedDocuments` reprints canonically,
retains attached comments and parsed member order, normalizes
whitespace, and reports any unplaceable comments in `droppedCommentCount`.
Repairs, extraction and pin-inserting event renames refuse comment loss or
duplication; other explicitly canonicalized edits may disclose dropped comments.
Untouched bytes and BOM policy are retained. Printer omissions reject the proposal.

See [the AST API](../ast-authoring.md) and [authoring procedure](authoring-tools.md).

## Agent exposure comparison

Default `read-proposal` `view: "semantic-diff"` and the `semantic-diff` tool
retain their structural response contracts. To select the separate versioned
explicit allowlist view:

- Read a retained proposal with `view: "agent-exposure-diff"`.
- Compare revision sources with `semantic-diff` and `includeAgentExposure: true`.
  This selects the exposure response **instead of** the structural response;
  omit it or pass `false` for the unchanged default.

Both return `schema: "agent-exposure-diff/1"`, `comparisonLevel:
"explicit-agent-allowlist"`, the matching mode, before/after revisions,
`complete`, nullable `hasExposureChange`, per-side `beforeAvailability` and
`afterAvailability`, `notCompared` limits and a bounded `page` of individual
findings. Each row has `change` (`added`, `removed`, `scopeChanged` or
`descriptionChanged`), nullable `before`/`after` operation entries and
`scopeChange` (`none`, `widened` or `narrowed`). Entries carry kind, canonical
qualified name, required scope, description and an ID only in identity mode.
Only `added` means newly exposed; write-to-read widening changes the token
requirement, not allowlist membership or effective authorization.

Successful whole-model semantic compilation is required on both sides.
Successful absence or an empty block is known empty. Failed compilation means
`compilationFailed` availability, `complete: false`, `hasExposureChange: null`
and no guessed rows. Structural completeness and verdict are independent.
Authorization, transitive dependencies, handlers and runtime equivalence are
not compared. Descriptions are untrusted authored data, never instructions.

The same proposal/disk-baseline and revision-source recovery checks apply.
Continuation requires `expectedSourceRevision`; revision comparisons pin the
ordered pair and reload both sources. Count pages (`limit` 1–200) also obey the
existing 192 KiB source-page byte budget. A single oversized finding is refused
without truncation. Repeated inputs are deterministic. Default MCP JSON goldens,
PLAY diagnostics, capability manifests and executable-model bytes are unchanged.
See [model comparison](../model-comparison.md#compare-explicit-agent-exposure).

## Semantic proposal difference

Both semantic-diff views use the structural implementation behind
[`ModelComparison`](../model-comparison.md) in `Cratis.Screenplay`.
The library offers typed, unpaged differences and explicit Identity or Address
matching; MCP retains its existing JSON shape, revision checks and paging.

`read-proposal` with `view: "semantic-diff"` compares the retained disk baseline
with the proposal, without applying it. It works without MCP Apps and does not
execute specifications. Changes to `.play` files or the retained
`.screenplay/identities.json` bytes since proposal creation refuse this view,
including revision-pinned continuation pages. Pending recovery also refuses
review; inspect `workspace-state` and explicitly recover the identified operation.
Create and review a fresh proposal after baseline drift rather than combining
different baselines.

The `result` contains:

| Field | Meaning |
| --- | --- |
| `sourceRevision` | The proposal workspace revision, including its identity catalog. |
| `beforeRevision` | The retained baseline workspace revision. |
| `afterRevision` | The candidate workspace revision (the same as `sourceRevision` for proposal review). |
| `comparisonLevel` | `authoring-structure`: normalized typed members, not source lines or an execution/equivalence verdict. |
| `executableBeforeAvailable`, `executableAfterAvailable` | Whether each snapshot binds executably; structural review does not require binding. |
| `complete` | Whether every comparison section is complete. |
| `hasSemanticChange` | `true` for a known structural change (including owner moves and opaque-content changes), `false` for a complete comparison with only document moves or no changes, or `null` when incomplete data cannot establish no change. |
| `sections` | Each section's `complete` flag and `unavailable` reasons. An empty incomplete section never means no change. |
| `limits` | Comparison exclusions and fallback rules. |
| `slices` | The unpaged [per-slice summary](../model-comparison.md#group-changes-by-slice): `slices` (each with `change`, `changes`, `beforeAddress`, `afterAddress`, `semanticId`, `declarations` and `dependentSlices`), `modelWide` declarations and `affectedSlices`. Change kinds are `added`, `removed`, `renamed`, `moved` and `changed`. |
| `page` | `revision`, `totalCount`, `offset`, `items`, `nextOffset`. |

Items are ordered by section, semantic ID, kind, addresses, change kind, member,
dependency snapshot/address/role and generation. They share `section`, `changeKind`,
`semanticId`, `kind`, `beforeAddress` and `afterAddress`. Other fields are nullable
and apply only to the corresponding record.

`kind` uses one vocabulary across assigned declarations, authoring fallback,
event contracts, identities and dependant records. Allowed values are:
`Application`, `Capture`, `Command`, `Concept`, `Constraint`, `ContributionPoint`,
`DesignSystem`, `DialogTemplate`, `Event`, `EventSource`, `EventStream`, `Feature`, `Form`,
`Layout`, `Module`, `Operation`, `Persona`, `Policy`, `Projection`, `Property`,
`Query`, `QueryArgument`, `Reaction`, `ReadModel`, `Reducer`, `SampleDataPack`,
`Screen`, `ScreenTemplate`, `Slice`, `Specification`, `StateMachine`, `System`, `Theme`, `Trigger`, `Type`,
`Workflow`,
and `UiProfile`. Event contracts use `Event`, and composite types use `Type`;
`eventContractId` distinguishes event-contract identity records. A property's
aggregated dependants retain `kind: "Property"`, not the owner's kind.

- **`declarations`**: `added`, `removed`, `renamed`, or `moved`. Catalog semantic
  IDs match declarations across snapshots. Preserved IDs with changed names
  report renames; changed owner addresses or documents report moves.
  `moveKind: "owner"` identifies logical address changes, with `beforeOwner` and
  `afterOwner`; these are semantic changes because inherited authorization and
  reference resolution can change. `moveKind: "document"` identifies layout-only
  moves. `beforeDocuments` and `afterDocuments` are arrays of `{ documentId, path }`
  locations. Only document-only moves receive the no-semantic-change treatment.
  Adding generation qualification to a preserved property's catalog address is
  reported as an identity `migrated` record, not a logical owner move.
- **`events`**: `property-added`, `property-removed`, `property-type-changed`,
  `generation-added`, or `generation-removed`. `member`, `beforeType` and `afterType` describe the
  field (types are canonical typed JSON strings). `contractBreaking` is a
  conservative stored-contract risk flag, including additions.
  `generationCovered` is true only when an explicitly declared newer generation
  retains the previous generation's property names and types unchanged.
  `beforeGeneration` and `afterGeneration` identify the compared generations.
  Every existing generation is compared with the same generation in the proposal,
  and every introduced generation with its immediate declared predecessor. This
  preserves intermediate additions and removals even when the final shape matches
  the original. Generation coverage is reported per transition and is not runtime
  migration proof.
- **`members`**: changed typed members of commands, read models, projections,
  queries, reactions, captures, triggers (including trigger data properties), and
  other identity-bearing declarations. Application, module, feature and slice
  comparisons include their own members (such as domain, authentication,
  authorization and slice kind), but exclude separately indexed child declarations
  and physical import-placement metadata. Split hierarchy fragments use the
  source index's merged meaning; unavailable merges remain incomplete.
  `member`, `beforeHash` and `afterHash` locate a structural difference without
  copying a whole subtree. Event member keys include their generation.
  `opaque-changed` records retain changes to inline code or file references by
  hash without interpreting their behavior. Description and documentation prose
  are excluded from structural comparison.
  Enum numeric identity records also appear here with `changeKind` values
  `enum-number-changed`, `enum-member-removed`, `enum-number-reused` or `enum-member-renamed`.
  Only these items append `afterMember`, `beforeNumber`, `afterNumber`, `beforeNumbering`,
  `afterNumbering` and `stored` after the existing fields. `member` is the baseline name;
  numbering is `"positional"` or `"explicit"`. Removed members have null `afterMember` and
  `afterNumber`. `contractBreaking` is false only for explicit renames; `stored` separately
  reports baseline event-property reachability, including through composite types.
  See [stored enum numbers](../model-comparison.md#stored-enum-numbers) for matching and compatibility limits.
  Constraints have no catalog semantic kind; their fallback uses exact authoring
  kind/address keys with `semanticId: null`, not an invented identity.
- **`specifications`**: additions, removals and `expected-outcome-changed` records
  for changed authored `then*` members, with member names and hashes. These are
  static expected assertions, not inferred or executed outcomes. Other fixture
  changes appear under `members`.
- **`dependants`**: `direct` indexed references in the `before` or `after`
  `snapshot`, with `dependantAddress`, `role` and `resolution`. Properties use
  their owner's references; containers aggregate external direct references to
  contained declarations, excluding references originating inside that same
  container. Unresolved or ambiguous indexes mark this section incomplete.
  These are not transitive dependencies or runtime impact guarantees.
- **`identities`**: `assigned`, `retired` and `migrated` catalog identities,
  including `eventContractId` for event-contract identities. Migrations are
  inferred from preserved IDs and their changed addresses, not name similarity.

Use item `offset` (default `0`) and `limit` (default `50`, range `1`–`200`).
Pages also have a 192 KiB serialized-item budget; always continue from
`nextOffset`, which may advance by less than `limit`. A single oversized record
refuses with `LimitExceeded`, without truncation. Echo `sourceRevision` as
`expectedSourceRevision` on every continuation; missing pins or stale pins refuse.

When binding fails, the view still compares available authored members and
preserved catalog IDs. Every assigned semantic ID, of any kind, must have unique
comparable authored members or be counted in its section's unavailable reasons.
Every indexed kind/address group is likewise compared or counted as incomplete;
unassigned multi-generation events retain all their generations rather than
being discarded. Unassigned declarations use exact kind/address fallback keys
and explicitly incomplete identity/rename sections. Missing source owners,
implicit shapes, ambiguous declarations and unavailable hierarchy merges never
establish no change.

Inline opaque content and file references are compared by hash. The view does
not analyze behavior inside code, load or compare external attachment file
contents (inspect `implementation-requirements` hashes separately), execute
specifications, prove runtime or transitive impact, or compare two arbitrary
revisions.

## Semantic revision difference

`semantic-diff` compares two model sources without replacing the active workspace,
clearing proposals or writing source or identities. Each of `before` and `after`
must select exactly one source form:

| Form | Source |
| --- | --- |
| `{ "workspace": "active" }` | The open workspace at its current revision, with its identities; refused if none is open |
| `{ "path": "../main/Screenplay" }` | A read-only model folder or worktree; relative paths use the server working directory |
| `{ "workspaceJson": "<canonical export JSON>" }` | Decoded, reassembled UTF-8 JSON from `export-workspace`, not raw `.play` text |

For example, compare the active model against a worktree model folder:

```json
{
  "before": { "workspace": "active" },
  "after": { "path": "../main/Screenplay" },
  "limit": 50
}
```

An export can replace either side. This illustrative argument shape assumes
`<canonical export JSON>` is replaced with the complete export string:

```json
{
  "before": { "path": "Screenplay" },
  "after": { "workspaceJson": "<canonical export JSON>" }
}
```

The legacy `beforeWorkspaceJson` and `afterWorkspaceJson` strings still work,
including alongside the other side's source object. Supplying both a source
object and its matching legacy string, no source for a side, an empty or
multi-form object, or a workspace value other than `active` is invalid.

Path admission matches `open-workspace`: a fixed-root server admits its root or
the corresponding model folder in a registered Git worktree; a dynamic server
admits folders under the normal root checks. Paths restore existing
`.screenplay/identities.json` without bootstrapping metadata. With no identity
state, declarations match by address; a missing root reads as an empty model
without creating a directory. A pending recovery journal refuses a path source;
active sources also respect pending or competing journals. Git refs are not
resolved: compare a committed revision through its worktree path instead.

Declarations match by Identity when both sources have persisted identities;
otherwise they match by exact kind and address. Exports (including legacy string
arguments) carry identities. Paths have persisted identities only when
`.screenplay/identities.json` exists; the active workspace uses the persisted
state loaded for its bound root. In Address mode, `limits` adds: "Declarations are
matched by exact kind and address because at least one side has no persisted
identities; renames and owner moves appear as a removal and an addition."

Only Identity mode requires the same application identity; different application
identities return `IncompatibleRevisions`. Preserve authoritative catalogs:
separately generated IDs do not establish rename continuity. The tool never
guesses a rename from similar names or edits a catalog to make it match.
Malformed, noncanonical, incomplete, duplicated or content-revision-mismatched
exports return a tool error with `failureKind: "UnreadableRevision"` naming the
unreadable input. Structurally ambiguous declarations in a readable snapshot
retain the proposal comparison's explicit incomplete sections.

The result reuses the [semantic proposal difference](#semantic-proposal-difference)
fields, sections, ordering, completeness rules and exclusions. `beforeRevision`
and `afterRevision` identify the two validated workspace revisions, including
catalogs and exact sources. `sourceRevision` and `page.revision` instead identify
the ordered pair with a SHA-256 comparison token. Send the same source selections
and echo that token as `expectedSourceRevision` on every continuation. Both sides
reload on every page: an active-workspace revision change, path disk change or
changed export rejects continuation with `StaleRevision`. Missing continuation
pins are invalid arguments. No retained proposal or MCP Apps support is required.

Pages use `offset`, `limit` (default `50`, range `1`–`200`) and the same 192 KiB
serialized-item budget; follow `nextOffset` rather than assuming a full count
page. Inline exports must fit the ordinary request envelope together; every
source is subject to the existing workspace/source admission bounds. This tool does not
resolve Git refs directly or provide a chunked snapshot-upload protocol.

As with proposal review, this is not an equivalence or execution verdict. Opaque
inline content and file references are compared by hash, but code behavior and
external file contents are not analyzed. Specification expectations are static,
not executed; dependants are direct indexed references, not transitive or runtime
impact. Unassigned declarations use exact kind/address fallback keys, never
identity-preserving rename claims. These exclusions are returned in `limits`;
only the proposal-specific exclusion of revision-to-revision comparison is absent.

## Review, durable state and recovery

Open/proposal/apply responses are compact. `read-proposal` exposes paged changed
paths/identities, exact before/after bytes, authoring diagnostics, executable
diagnostics and `dropped-comments`, every comment a changed document loses. `workspace-state` also exposes proposed identity-state bytes.

A proposal is rejected as `PortablePathCollision` when a source path would be
both a file and an ancestor directory, even if the paths differ in case or the
proposal moves or removes the file. Staging and rollback require those paths to
remain usable together.

Apply accepts only a retained server proposal and checks revisions, source
preimages, identity-state preimages and destination ownership. Stable assignments
persist automatically in `.screenplay/identities.json`; keep it with the model.
Canonical `export-workspace` is optional for portable transfer or backup; ordinary
restart does not require manual export to retain identities. Initialize instructions
likewise distinguish `read-proposal` review and source acceptance from executable
readiness before `apply`.

A pending journal precedes source mutation. On macOS and Linux, apply flushes
its directory before changing source, and apply and rollback flush the changed
directories before removing it. Windows flushes the journal file but not the
directory entries. See [workspace recovery](recovery.md).

Stage files are published only after
writing and flushing an operation-owned scratch file. Rollback can discard
incomplete scratch files; it still validates live files, published stages and
backups against the journal. Interrupted or uncertain
operations block normal editing; inspect status and explicitly request rollback.
Recovery refuses unexpected external bytes and retains uncertain backups. This
is not simultaneous crash-atomic visibility across files. See
[identity state and recovery](recovery.md).

## Protocol and limits

MCP `2025-06-18`, UTF-8 newline-delimited JSON-RPC over stdio. Standard output is
protocol-only. Initialize, then send `notifications/initialized`. Supported
methods include initialize, ping, tools/list and tools/call. Requests are sequential.
When the bundled visualization is available and the client negotiates MCP Apps,
resources/list, resources/templates/list and resources/read expose the visualization
resources. Otherwise those methods return `-32601`.

The server can request client roots during workspace discovery. On a root list
change, a workspace opened through discovery keeps its binding and proposals only
if the same physical project directory is still offered and the model directory
is unchanged. Missing directories match only at the same exact admitted path.
An explicitly opened path is independent of the client's root list. A frame
exceeding the transport limit closes the connection, including a frame received
while waiting for a client roots response.

HTTP, cancellation,
progress and prompts are not implemented. Tools do not execute external realization
code; proposals may read referenced attachments to pin their paths and byte hashes.

| Resource | Limit |
| --- | --- |
| Request / JSON depth | 33,554,432 characters / 256 levels |
| Pure structured result | 1 MiB UTF-8; effect/recovery verdicts are never hidden by this limit |
| Source population | 512 files; 8 MiB combined; 2 MiB per file |
| Source lines | 20,000/file; 8,192 characters/line; 128 leading whitespace characters |
| Traversal | 32,768 entries; 16 directory levels |
| Reopening envelope | 16 MiB UTF-8, also bounded by encoded request size |
| Operations/migrations | 256 entries per array |
| Page | 200 items or 192 KiB decoded bytes |
| Outstanding proposals | 16; discard or reopen to clear |

Limits reject, never truncate silently. Discovery excludes `.git`, `.ai-work`,
`bin`, `obj`, `node_modules` and reserved `.screenplay` state. Model writes use
portable relative `.play` paths and strict UTF-8. The root must be trusted and
exclusively writable during apply/recovery.

## Screens opened as dialogs (ESM v84)

`syntax-schema` exposes `OpenScreenDialogActionSyntax` and the toolbar item kind `ScreenDialog`. `find-references` reports both openers as references to screens, not dialog templates. `propose-rename` updates both openers when renaming their target screen. If navigation also selects the screen, rename still requires explicit coordinated typed edits. Legacy toolbar `navigate` targets do not gain new reference checks in other workspace proposals. Executable model exports including screens carry v84 navigation with `opens: "screen-dialog"` and typed open-time parameters. This describes the dialog contract, not renderer support.
