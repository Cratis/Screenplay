---
id: 0196
title: Browser Monaco runs C# repairs through a host-owned provider backed by a trusted server
status: proposed
stage: none
class: contract
reversibility: costly
applies-to:
  - Source/Screenplay/Monaco/**
  - Source/Screenplay/VSCodeExtension/**
  - Source/DotNET/Screenplay.Mcp/**
  - Documentation/screenplay/editor-diagnostics.md
  - Documentation/screenplay/mcp/**
---

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

> DRAFT for L0 review. Unnumbered in practice: the id is the next free one on `origin/main` (0195) plus one and must be re-checked when the record is folded into a train.

## Context

[#341](https://github.com/Cratis/Screenplay/issues/341) connects editors to the C# repair pipeline (identity catalog, executable semantic model) that is otherwise reachable only through MCP. Its first acceptance criterion is to record the transport and packaging choice, including missing-executable and unsupported-host behaviour.

**What exists today.**
- The server contract (PR #368) is the MCP tool set `repair-capabilities`, `open-workspace`, `read-workspace`, `propose-repair`, `read-proposal`, `workspace-state`, `discard-proposal` and `apply`. `repair-capabilities` is versioned (`schema`, `schemaVersion`, `repairContractVersion`). Proposals carry evidence, apply goes through the journaled transaction with revision and catalog checks, and failures use named kinds.
- The VS Code extension (PR #376 and later) is the only client. `RepairClient.ts` spawns a user-configured executable with `shell:false`, speaks MCP over stdio (`protocolVersion` `2025-06-18`), refuses any server that does not advertise every required tool and a supported capability version, and keeps one persistent process per model root. The executable and model root must be absolute paths the user configured; the extension never installs .NET, downloads a worker or starts Docker. A missing, non-executable or incompatible executable yields `ProcessUnavailable` or `ConfigurationRefused` and the repair actions are simply not offered; local TypeScript fixes and diagnostics keep working.
- Browser Monaco (`Source/Screenplay/Monaco`, `screenplay-language` and the `screenplay-editor` host) is a library plus a standalone Vite host. It runs only the TypeScript compiler, so it offers local fixes and diagnostics. A browser cannot spawn a process or read the user's disk.
- Editors currently require saved workspace files; dirty buffers are refused, never autosaved.

If nobody decides, browser hosts either gain no C# repairs or each invents its own transport, and the extension's safety checks (capability gate, evidence, stale refusal) are re-implemented inconsistently.

## Decision

1. **One contract, two transports.** The repair tool set above stays the only contract. VS Code keeps stdio to a user-installed executable. Browser Monaco gets an *optional provider interface* that the **host application** implements; `screenplay-language` ships the interface and the client logic (capability gate, preview model, stale/uncertain-outcome handling) but **no transport and no default server**.
2. **Provider interface.** The host supplies `{ call(tool, arguments, signal) }` over its own authenticated channel to a trusted server that runs the Screenplay MCP server against a workspace it owns. The library validates `repair-capabilities` exactly as the extension does (same schema, same required tools); a provider that is absent, unreachable, unauthenticated or version-mismatched means repair actions are not offered and the editor behaves as standalone Monaco does today. No error dialog on mere absence.
3. **Streamable HTTP is the reference wire transport, not a library dependency.** The Screenplay MCP server may expose its existing tools over MCP streamable HTTP bound to loopback by default; anything beyond loopback requires the host's own authentication and TLS. The library does not embed credentials, discover servers or open sockets itself.
4. **Workspace truth lives on the server.** The browser buffer is never the source of a repair. Repairs apply to the server workspace's files; the editor reloads from the host afterwards. Because the server cannot see unsaved browser text, the host must tell the provider whether the buffer is dirty relative to the server copy, and the library refuses propose/apply while it is (same rule as VS Code: explain, never autosave, never overwrite).
5. **Packaging.** No self-contained worker is bundled into the VS Code extension or the npm packages in this decision. VS Code continues with a user-configured compatible CLI. The server for browser hosts ships as the existing Screenplay tool/MCP distribution that the host operator deploys. Silent .NET or Docker installation stays out of scope everywhere. A self-contained worker is a separate decision, to be taken only with signing, per-platform size and update-channel answers.
6. **Safety is unchanged.** Discovery writes nothing. A selected proposal uses one fresh transaction with workspace and catalog revision checks, explicit formatting consent where needed, and the same one-click exclusions for persistence-sensitive repairs (event rename pins, extraction, PLAY0469). The provider adds no new apply path and no fix-all.
7. **Multi-user hosts.** A server shared by several browser sessions must scope each session to its own workspace root or reject concurrent apply through the existing revision check. The library treats `StaleWorkspace` and uncertain-outcome as terminal for the preview and requires re-inspection before retry.

## Options considered

- **Language server (LSP) for both editors.** Cleaner long term and removes duplicate clients, but it needs a protocol surface for proposals, evidence and apply that LSP code actions do not express, and a browser still needs a transport. Deferred; the MCP contract is already versioned and tested. Revisit if more editors appear.
- **Bundle a self-contained .NET worker with the extension.** Removes the install step, but adds per-platform binaries, signing, size and an update channel to a JavaScript extension. Rejected for now (decision 5).
- **Compile the C# pipeline to WebAssembly and run it in the browser.** Avoids a server, but the pipeline owns files, journals transactions and holds the identity catalog; a browser has none of that and a second runtime would drift. Rejected.
- **Library opens its own WebSocket/HTTP connection to a configured URL.** Simplest for demos, but it puts endpoint discovery and credentials inside a UI library and makes a cross-origin trusted-server assumption. Rejected; the host owns the channel.
- **Local helper daemon the browser calls on localhost.** Works for developers but turns the browser into a client of any local process and needs origin/CSRF hardening. Permitted only as a host's own implementation of the provider, not as a library default.

## Default if unanswered

Implement decisions 1, 2 and 4 only: the provider interface and the in-library client in `screenplay-language`, tested against a fake provider, with the standalone host (`screenplay-editor`) wiring no provider. No server transport change and no packaging change ship until decisions 3 and 5 are accepted.

## Verification

- Provider-absent and version-mismatched cases leave the editor identical to standalone Monaco.
- Dirty buffer, stale workspace, capability mismatch, cancellation (abort signal), provider failure, preview then apply, and reload after apply, against a fake provider.
- The same required-tool and capability checks run for the stdio client and the provider client (one shared test table).

## Consequences

- Browser hosts opt in with their own trusted server and authentication; nothing changes for existing Monaco consumers.
- The MCP repair contract gets a second consumer, so changes to it need the capability version bumped, as already required.
- Operators of browser hosts own deployment, authentication and workspace isolation.

## Open questions for the decider

1. Is streamable HTTP on loopback by default acceptable as the reference transport, or should the transport stay entirely unspecified?
2. Should a self-contained worker be tracked as its own issue now, or only when a user asks?
3. Should the standalone `screenplay-editor` host ship a demo provider against a local server, or stay provider-free?

## Related issues

[#341](https://github.com/Cratis/Screenplay/issues/341), [#309](https://github.com/Cratis/Screenplay/issues/309), [#299](https://github.com/Cratis/Screenplay/issues/299), PRs #368, #376 and #1318.
