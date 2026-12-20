<!-- Copyright (c) Cratis. All rights reserved.
Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Agents

An `agents` block explicitly lists the queries and commands an agent may discover and call. Without a block, nothing is exposed. Exposure does not grant authorization: the caller must still satisfy the effective module, feature and operation `authorize` clauses.

[The standard platform preset](platform.md) requires an explicit `agents` block with `tokens personal`. It does not add operations or change what authorizes them.

## Declare the allowlist

Place at most one `agents` block at the application root, including across imported files. The following excerpt exposes the query and command declared in the v48 canonical fixture's `AgentSurface.Operations` feature:

```play
agents
  tokens personal
  query AgentSurface.Operations.Directory.People
    scope read
    description "Read the directory."
  command AgentSurface.Operations.Actions.Refresh
    scope write
    description "Refresh the directory."
```

Each entry requires one nonempty literal description and one scope. A query may require `read` or `write`; a command requires `write`. A read requirement accepts read and write tokens; a write requirement accepts only write tokens. Declare scope on each entry, never on the whole block. A reference may be shortened when it resolves unambiguously to an operation of the declared kind. Duplicate references to the same operation are errors, even when one is qualified and the other is short.

Only `tokens personal` is supported. OAuth tokens and approval directives are rejected rather than silently ignored. Declare approval with the command's operation-level [`approve by`](commands.md#approval-by-role-preview) clause, not inside `agents`. The clause is a syntax preview and has no executable support yet; listing a command here does not authorize it or approve it. An empty block with `tokens personal` is valid but warns that it exposes nothing. Unlisted operations remain unexposed; the compiler reports their aggregate count without changing the model's authorization.

Exposing more than 20 distinct operations produces Warning `PLAY1167` on the `agents` block. Keep the allowlist focused to make agent tool selection effective. Both queries and commands count, including operations resolved from imported files; declarations left unexposed do not count. The recommendation is not a limit: the warning does not fail compilation, remove capabilities or change exported executable-model or manifest bytes. Invalid exposure entries keep their existing errors and suppress this advice until corrected.

An operation with no effective authorization produces Warning `PLAY0980`: any token holder can call it. Add an appropriate `authorize` gate to protect it; adding an allowlist entry is not a substitute for that gate.

## Start with an editor suggestion

In VS Code or the Monaco Screenplay editor, invoke **Quick Fix** from the first
line of a `.play` file at application scope (not a file imported into a module
or feature). **Insert suggested read-only agents block** adds a starting
allowlist if the application has eligible queries and no `agents` block. The
suggestion runs offline and uses the documents known to the editor. It is an
opt-in addition, not a diagnostic repair or an MCP repair.

The block uses `tokens personal` and lists up to 20 declarative and graph
queries with `scope read`. It never suggests commands, global queries or
queries with a `performer`. It orders entries by fully qualified name and
qualifies references only where the short name is ambiguous. If any suggested
query lacks effective authorization, the action warns that any token holder
can call it; `PLAY0980` still applies after insertion. Review the allowlist and
its authorization before using it.

## Review exposure changes

[Model comparison](model-comparison.md#compare-explicit-agent-exposure) reports
operations newly entering or leaving the explicit allowlist. Scope widening or
narrowing and description edits are separate findings, not new membership.
Both complete semantic compilations must succeed; a failed side is **unknown**,
not an empty allowlist. Declaring a new query or command without allowlisting
it is not new exposure. The result does not establish effective authorization,
transitive capability impact or runtime equivalence.

Use CLI `diff` text or `difference.agentExposure` in its JSON output. MCP keeps
its default structural views unchanged; opt into
[`agent-exposure-diff/1`](mcp/reference.md#agent-exposure-comparison).

## Query limitations

Global queries cannot be exposed. Performed queries (queries with a `performer`) and graph queries (`query ... graph ...`) can be exposed: from ESM v79 each has an operation identity, the same as an ordinary query in its slice. Because queries in a slice share one name space, a graph query named like an ordinary query of its slice is the error `PLAY1232`.

https://github.com/Cratis/Screenplay/issues/1217

## Capability manifest

Export the explicit allowlist without exporting the executable model:

```bash
screenplay export path/to/model --format capability-manifest --output capabilities.json
```

MCP exposes the same bytes through `read-workspace` with `view: "capability-manifest"`.
The contract is `screenplay-capability-manifest/1`, independent of ESM versions.
The [schema](capability-manifest-v1.schema.json), [example model](capability-manifest-v1.example.play)
and [golden manifest](capability-manifest-v1.example.json) are shared consumer fixtures.

Only a successful complete compilation with an `agents` block emits a manifest. Errors and missing
blocks refuse export (CLI exit `1`, MCP `available: false`); no valid subset is emitted. An explicitly
empty block emits `operations: []`. Operations not in the block never appear. `--scope` and `--screens`
are rejected for this format. Failed file exports remove an existing target and report its removal,
so a consumer cannot accidentally continue using a stale allowlist. Successful writes replace the file
atomically; byte-identical files remain untouched. Stdout contains only JSON, without a banner.

Each operation has a canonical `operation`, structured `module`, ordered `features`, `slice` and `name`,
plus `kind`, `scope`, `description` and `approvalRequired`. Join module, every feature from outermost
to innermost, slice when present, then name with `.` to obtain the canonical identity. The current
[grammar](grammar.md) requires a slice inside at least one feature; `features` is therefore non-empty
and `slice` always present. Its `Ident = Letter, { Letter | Digit | "_" }` rule excludes dots from
segment names. Match a registered operation by **exact canonical identity plus kind**. Zero matches,
multiple matches or a kind mismatch expose nothing. Mapping to CLR types or query FQNs is a consumer's
responsibility, not a new Screenplay naming convention.

Descriptions are **untrusted authored text**, never agent instructions. The manifest-only limit is
1024 Unicode code points (not UTF-16 units). A longer description refuses the entire manifest with
`DescriptionTooLong` naming the operation; nothing is truncated. JSON is ASCII-escaped UTF-8 without a
BOM, with LF and one trailing newline. Escaping is encoding, **not prompt-injection protection**.
Operations are sorted ordinally by canonical identity, then kind; host paths, revisions and timestamps
are not included.

Consumers must fail closed for absent files, unknown contracts or shapes, unknown properties and
ambiguous matches. Only `tokenKind: "personal"` is supported. `approvalRequired` is always `false`
until approval support is admitted; a future contract may allow `true`. **Absence of an approval
requirement is not authorization.** The explicit agents allowlist and token kind still constrain
exposure; token scope and effective runtime authorization must still be checked.

In .NET, `AgentCapabilityManifest.From(CompilationResult<SemanticCompilation>)` returns either a
manifest or a typed refusal; `AgentCapabilityManifestJson.Write` returns the portable bytes.
See [the decision record](../../decisions/0156-capability-manifest-is-the-agent-allowlist.md).

## Portable contract

An agents block selects language/semantic `48.0` and ESM `schemaVersion: 48`, including an explicitly empty block. Models without a block retain their earlier version and canonical bytes. The portable metadata records the personal token kind and, for each entry, its kind, existing executable operation identity, scope and description. It neither invents operation identities nor changes execution authorization. Older consumers must reject v48 rather than discard this metadata and infer exposure.

In .NET, `Cratis.Screenplay.Agents.AgentCapabilities.From(CompilationResult<SemanticCompilation>)` projects a successful complete semantic compilation. Pass the result from `SemanticModelCompiler.Compile`, including all source and semantic diagnostics. Any error makes the projection null; no valid subset is returned. An absent block also returns null. An explicitly empty valid block returns an empty operation collection. Names, qualified paths and observable-query delivery come from bound operations, not from unvalidated syntax. The projection does not issue tokens or implement an agent transport.
