---
title: Install the Screenplay MCP server
description: Connect an AI client to one local Screenplay application using a desktop bundle, the Cratis CLI, Docker or the .NET tool, then verify the connection.
---

Connect your AI client to the Screenplay MCP server so the assistant can read
one local application and propose changes to it. MCP is the Model Context
Protocol; the client starts Screenplay as a local process and exchanges tool
calls over standard input and output.

Choose the setup for the client you use:

| Client | Setup |
| --- | --- |
| Claude Desktop | [Install the native bundle](#claude-desktop-bundle) |
| ChatGPT Desktop with local Plugins support | [Register the local plugin with the Cratis CLI](#chatgpt-desktop-plugin) |
| Claude Code, Codex or VS Code | [Get the server](#get-the-server-for-advanced-clients), then [configure your client](#connect-your-client) |
| Another stdio MCP client | [Use the .NET tool](#use-the-net-tool-instead) or follow the Docker configuration below |

After installation, [verify the connection](#verify-the-connection) against the
folder you intend to edit. Keep client approval enabled for `apply` and
`recover-workspace`: installing the server does not authorize model changes.
The server runs locally; your assistant's model-provider connection is separate.

## Desktop installation

Desktop packages include the executable and its runtime. You do not need Docker,
a .NET SDK or a separately installed `cratis` executable to run a downloaded
bundle. The CLI route below uses `cratis` to acquire and register the package.

Get native packages from the
[Screenplay releases](https://github.com/Cratis/Screenplay/releases).
These instructions use direct downloads and local registration, not an approved
public directory listing. Claude directory submissions require publisher review;
OpenAI public local-MCP distribution requires OpenAI's explicit support.

### Claude Desktop bundle

Download `screenplay-VERSION-RID.mcpb` and its matching `.sha256` file. Select
`osx-arm64` for Apple Silicon, `osx-x64` for Intel macOS, or `win-x64` for Windows
x64. Verify the checksum before opening it. Bundles currently are unsigned;
checksums from the Cratis-owned HTTPS release verify integrity, not publisher
signing. Review the package's permissions and origin.

Open the MCPB in an up-to-date Claude Desktop. If your OS does not associate the
file, use **Settings → Extensions → Advanced settings → Extension Developer →
Install Extension**. Review the trust dialog, complete installation and enable the
extension. Then name the model folder in the conversation, for example, "open
the Screenplay model in ~/Projects/shop and confirm the root before proposing
changes." The bundle has no folder setting; the server can use a single project
root supplied by the host or the path the assistant passes to `open-workspace`.
Check the extension and version in **Settings → Extensions**. Enterprise device
policies can restrict installation; do not bypass them.

Install an updated bundle to update a privately downloaded extension; remove it
in Claude's Extensions UI. The CLI cannot verify this host-owned state.

### ChatGPT Desktop plugin

Use a ChatGPT Desktop version and account that expose local **Plugins** and
stdio MCP. The Cratis CLI can register the local source and select an existing
model folder without you writing JSON. First,
[install the Cratis CLI][cli-installation] (3.25.0 or later). You do not need a
running Chronicle store for these desktop commands:

```bash
cratis screenplay mcp install --clients chatgpt --model-root /absolute/path/to/specifications
```

This registers a source in your personal marketplace, preserving unrelated
plugins. Restart ChatGPT, open **Plugins**, and install/enable Screenplay from the
local marketplace. The command registers the source; you still enable it in the
host. If Plugins is unavailable, update the host or choose another compatible
client. Registration alone does not prove that the server is running.

The CLI uses the native `screenplay-VERSION-RID-plugin.zip` and its `.sha256` from
the Screenplay release. For a manual setup, download those files using the same
macOS/Windows RID choices as the Claude bundle. A ZIP download alone does not
register a plugin. The unmodified release plugin starts the server without a
fixed root; name the folder with `open-workspace` and confirm the selected root.
The CLI's `--model-root` option pins its registered source to that existing folder.

For manual local/repository marketplace development, follow the
[maintainer packaging guide](https://github.com/Cratis/Screenplay/blob/main/Source/DotNET/Screenplay.Mcp/README.md#personal-or-repository-marketplace-testing).
Never copy files into an undocumented host-internal cache.

### Install and manage with the Cratis CLI

[Install the Cratis CLI][cli-installation] using the procedure for your operating
system, then check `cratis --version`. Desktop management requires CLI 3.25.0 or
later and does not require a Chronicle connection. The commands below use the
supported `cratis screenplay mcp` management aliases; current CLI help uses
`cratis screenplay desktop` for these operations. A bare `cratis screenplay mcp ROOT`
still hosts the server. For all options and recovery steps, see
[Screenplay desktop MCP lifecycle][cli-desktop-mcp].

```bash
cratis screenplay mcp install --clients claude,chatgpt --model-root /absolute/path/to/specifications
cratis screenplay mcp status
cratis screenplay mcp update --clients claude,chatgpt
cratis screenplay mcp uninstall --clients chatgpt
```

Omit `--clients` in an interactive terminal to choose detected supported hosts.
Noninteractive install, update and uninstall require explicit clients; status
can inspect all supported clients. Add `--dry-run` to preview
without downloading, writing or launching; release metadata may still be checked.
`--version VERSION` pins a Screenplay release independently of the CLI version.
`--model-root` configures the ChatGPT source. For Claude, name the folder in the
conversation after enabling the extension. Status distinguishes source
registration or a bundle handed to the host from a verified host install, and
reports available updates when the release check works. Complete host-owned
removal in each host's UI.

Linux self-contained packages are available for compatible local MCP clients,
but Claude/ChatGPT Desktop support on Linux is not claimed. Windows arm64 is not
packaged. Docker and the .NET tool below are the portable/headless alternatives.

## Get the server for advanced clients

The server ships in the `cratis/screenplay` Docker image, and in the .NET tool
`Cratis.Screenplay.Tool`. Both contain the same `screenplay` program, including
the MCP server and the event model board. Pick one:

- Docker runs the server in a container and needs no .NET SDK on the host.
- The .NET tool runs as a local process and needs the .NET 11 SDK. See
  [Use the .NET tool instead](#use-the-net-tool-instead).

Pull the image once before you connect a client, so the first launch is not spent
downloading it:

```bash
docker pull cratis/screenplay
```

`latest` follows the newest stable release. To stay on a version, use its tag, for
example `cratis/screenplay:1.2.3`, in every configuration below.

Cratis CLI hosting shipped in **CLI 3.11.0**. If you have the CLI installed,
use its bundled `Cratis.Screenplay.Mcp` library without installing a second tool:

```bash
cratis screenplay mcp ./specifications
```

For the MCP App board (`visualize-model`), use **CLI versions that bundle
Screenplay 4.47.0 or later**, or the standalone **Cratis.Screenplay.Tool 4.47.0
or later**. CLI hosting and board support are separate requirements. The host
must also support MCP Apps. See [View a model](view.md).

In a client configuration, use `"command": "cratis"` and
`"args": ["screenplay", "mcp", "<absolute-path-to-your-model>"]`. JSON does not expand
environment variables, so supply the real absolute path for your operating system.
Project-local AI registration and user-level desktop installation are separate
operations. Installing AI guidance alone does not install a desktop extension or
the server. `cratis screenplay generate` generates source models;
`cratis screenplay mcp` hosts the MCP server.

Host developers can consult the [embedding API](reference.md#embedding-api).

## Repair-capable server setup

The server exposes a [repair contract v1](reference.md#repair-contract-v1-and-pinned-evidence)
for saved-file `PLAY0166` and `PLAY0478` proposals. The
[VS Code repair bridge](../vscode.md#preview-saved-file-c-repairs) is a separate,
explicitly configured process client; browser Monaco does not spawn a process.
Registering Copilot MCP or installing a desktop plugin does not enable editor repairs.

An editor host must explicitly approve an executable and one physical
application root. The server accepts an existing directory, or a missing directory
whose parent exists; it creates the root on the first write, not on startup or reads.
Supported process forms are `cratis screenplay mcp ROOT`,
`screenplay mcp ROOT`, or the `server/Cratis.Screenplay.Tool` binary from a complete,
checksum-verified unpacked native bundle (`.exe` on Windows). Launch without a shell
and pass the approved root as one argument. Do not use a project's executable,
download on startup, inspect desktop-private caches or fall back to Docker silently.
Native bundles include their runtime; the .NET global tool needs the installation
below. Linux packages require compatible native dependencies; Windows arm64 is not
packaged. Checksums do not provide publisher signatures.

A compatible host checks `repair-capabilities` after the MCP handshake and refuses
older or incompatible contracts rather than downgrading evidence protection. Both
initial actions require pinned mode in that host, complete preview and explicit
Apply. CLI 3.25.0 is the desktop-management prerequisite only; it does not prove
repair-contract support in an embedded compiler. Check the actual server's tool
and contract, and only claim compatibility for distributions containing it. The
capability-supporting server must be released before a CLI or bundle embedding it
can be called compatible; no specific CLI release is established here.

For VS Code, configure these exact launch forms as an absolute executable plus
separate argument-prefix strings in **User settings**:

| User-installed executable | `screenplay.repairs.arguments` | Effective invocation |
| --- | --- | --- |
| Absolute `cratis` path | `["screenplay", "mcp"]` | `cratis screenplay mcp /absolute/model/root` |
| Absolute `screenplay` path | `["mcp"]` | `screenplay mcp /absolute/model/root` |
| Absolute unpacked `server/Cratis.Screenplay.Tool` path (`.exe` on Windows) | `["mcp"]` | `Cratis.Screenplay.Tool mcp /absolute/model/root` |

Set `screenplay.repairs.modelRoot` to that existing physical directory and
`screenplay.repairs.enabled` to `true`. The extension appends the root, launches
without a shell and verifies the runtime contract. Keep the complete verified
bundle together; do not copy just its binary or read a desktop host's private
installation cache. Keep the executable outside every open workspace folder; the
extension refuses one inside. This setup does not change the Copilot registration below.

## Choose where the model lives

Choose one model folder before asking for edits. The workspace root is the
application boundary, so ask the assistant to confirm it when opening the model.
For Docker, this is `/model` inside the container, mapped to the host folder by
`-v`. A native server uses the path on your own filesystem.

When the server starts without a root argument, it chooses a folder the first
time it needs one, in this order:

1. A `path` the assistant passes to `open-workspace`, which also switches to another
   folder in the same session.
2. The folder your MCP client offers through its workspace roots, when the client
   offers exactly one. That folder is the project, not necessarily the model: the
   server serves the folder already holding the project's `.play` files, else its
   `Source` or `src` folder when that folder already holds `.play` files or a
   `.screenplay` folder (the Cratis application layout), else a `Screenplay` folder
   in the project. A `src` folder of ordinary code, such as a Java project's, is
   never chosen for a new model. Discovery
   does not create that folder; the first write does. Existing workspaces keep their
   root: if `.screenplay/identities.json` or
   `.screenplay/pending.json` exists at the offered folder or along the directory
   path down to the discovered model folder (including both ends), the server binds
   the directory holding that state. With state at several directories on that
   path, it prefers the one nearest the offered folder and reports
   `rootBindingConflict` in `open-workspace` and `workspace-state`, listing the
   competing roots even if opening fails. If any state root on that path holds a
   pending journal, opening and writes are refused and the journal's root is named.
   To inspect or recover a competing journal, first pass its root explicitly as
   `open-workspace.path`, then use `workspace-state` and `recover-workspace`.
   Existing state never causes a fallback `Screenplay` folder to be created.
   The server never migrates state automatically. Empty `.screenplay`
   folders and backup artifacts alone do not select a root; symbolic links in
   metadata paths are refused. This preserves identities and interrupted-write
   recovery when upgrading from 4.66. When the client offers several, the assistant
   is told to choose with `path`. When the client changes its roots, a folder bound
   from them is let go.
3. The folder the server was launched from, when it already holds `.play` files or a
   `.screenplay` folder. This is what a terminal client such as Claude Code or Pi
   gives you: start it in the project and the model is the project.

```bash
screenplay mcp
```

If none of these applies, the server uses `Documents/Screenplay` in your home
folder. The first managed write can create both `Documents` and `Screenplay` if
needed; opening, reading and proposing changes create neither. This is a
fallback, not a requirement to keep desktop models there. Pass `path` to
`open-workspace` to choose another folder and confirm the selected root before
applying.

Pass a root, as below, to restrict the connection to one model and its Git
worktrees. The root may be missing if its parent exists: reads see an empty model,
and the first managed write creates the root and its `.screenplay` state.
`open-workspace.path` accepts the same physical directory or the
corresponding model folder in a registered worktree of the same repository.
When the root is a code folder named `Source` or `src` that holds no model yet - no
`.play` files at its top or one level down and no `.screenplay` state -
`open-workspace.path` may also name a folder beside it that is missing, empty, or
already holds `.play` files or `.screenplay` state. This lets a server started on a project's code folder, such as
a Java project's `src`, open `Screenplay` beside it.
Unrelated repositories and other model folders return `RootChangeRefused`.
Case aliases require physical directory identity; symbolic links and reparse
points remain rejected. Without Git worktree metadata, only the original root
is admitted. Changing applications requires a new authorized connection.

### Work on another branch in a worktree

If the startup root is `/work/shop/.cratis/screenplay` and Git has a registered
worktree at `/work/shop-feature`, pass either `/work/shop-feature` or
`/work/shop-feature/.cratis/screenplay` as `open-workspace.path`. The server
opens the same relative model folder, `.cratis/screenplay`, in that checkout;
the folder may be missing if its parent exists and is created on the first write.
It verifies Git's shared directory and the
worktree registration's back-pointer, not a common path prefix. The main
checkout is also available when the server starts in a linked worktree.
Submodules and checkouts created with `--separate-git-dir` cannot switch roots:
their `.git` pointers lack the linked-worktree `commondir` proof. Start a separate
connection directly at their model root instead. Root switching also refuses
repositories with enabled or unverifiable `extensions.worktreeConfig`, or any
`config.worktree` entry in the checkout's `.git` directory: per-worktree
configuration can override whether Git treats that checkout as bare.

One workspace is active at a time. Switching or reopening clears outstanding
proposals, even when both roots have identical source and revisions. Read the
new workspace's revisions and create a fresh proposal before applying. Source
writes, identity state and recovery journals stay inside the opened model root;
state from another checkout is not reused unless you explicitly pass
`workspaceJson` to import a workspace. That import adds identities only to a
root that has no `.screenplay` state yet; otherwise `open-workspace` returns
`IdentityImportConflict`. A pending recovery journal in one root does not block
opening another root, but still blocks reopening its own root. Commit
`.screenplay/identities.json` with each model, as usual.

The embedded MCP library does not read `.cratis/ai.json` itself: a model root
selected through `mcpServers.screenplay.root` by the hosting CLI is a supplied
startup root and follows the same worktree rules. With Docker, both the
worktree and its shared Git metadata must be visible at the paths Git records.
Otherwise use a native server or a separate connection rooted directly at that
worktree's model.

## Choose one application root

For a native server, you can name a missing model directory whose parent exists;
it stays absent until the first write. For Docker, create the host directory before
mounting it, or use an existing directory containing the model's `.play` files:

```bash
mkdir specifications
```

The container sees only the directory you mount. Every configuration below mounts
it at `/model` and starts the server on that path:

```bash
docker run -i --rm -v "<path-to-your-model>:/model" cratis/screenplay mcp /model
```

Replace `<path-to-your-model>` with the absolute path of your model directory, for
example `"$HOME/<your-model-directory>:/model"` in a POSIX shell.

The server waits for MCP messages on standard input, so the container runs with
`-i` and without `-t`. Starting it by hand does not open a UI. Your MCP client
normally launches and owns the process; when the client stops, the container is
removed.

Use an absolute, physical path on the left of the `-v` mapping. A relative path
fails, because the directory a client starts the command from differs between
clients and between configuration scopes. The server also rejects a root that is a
symbolic link, or that has one in an ancestor. Inside the container `/model` is a
real directory, so the mapping is safe; keep the host path itself free of links. On
macOS and Linux, resolve it with:

```bash
cd specifications
pwd -P
```

On Linux, the container runs as an unprivileged user that may not own the mounted
directory, so `apply` can fail with a permission error. Add
`--user "$(id -u):$(id -g)"` before the image name to write files as yourself.

One root is one application, even when its model spans hundreds of files and
nested features. Keep unrelated applications in separate roots, each with its own
mount and its own server entry.

## Connect your client

Every client launches the same command: `docker run -i --rm -v <root>:/model
cratis/screenplay mcp /model`. Replace the path with your own. If a client cannot
find `docker`, give the absolute path of the executable, which on macOS Docker
Desktop is usually `/usr/local/bin/docker`.

### Claude Code

From a terminal, register the server. Everything after `--` is the command Claude
Code runs:

```bash
claude mcp add --transport stdio screenplay -- \
  docker run -i --rm -v "<path-to-your-model>:/model" cratis/screenplay mcp /model
```

The default scope is private to you and the current project, which suits a
machine-specific path. Add `--scope project` only when the path is the same for
everyone, because it writes `.mcp.json` at the project root for you to commit.

Check the registration, then start `claude` and run `/mcp` to see the server's
status and tools:

```bash
claude mcp list
```

Claude Code asks before it calls an MCP tool. To keep the two tools that change
files behind a prompt while you allow the read-only ones, put rules in
`.claude/settings.json`:

```json
{
  "permissions": {
    "allow": [
      "mcp__screenplay__describe-application",
      "mcp__screenplay__search-declarations",
      "mcp__screenplay__find-declaration",
      "mcp__screenplay__declaration-details",
      "mcp__screenplay__find-references",
      "mcp__screenplay__read-occurrences",
      "mcp__screenplay__dependencies",
      "mcp__screenplay__diagnostics",
      "mcp__screenplay__read-document",
      "mcp__screenplay__syntax-schema"
    ],
    "ask": [
      "mcp__screenplay__apply",
      "mcp__screenplay__recover-workspace"
    ]
  }
}
```

Claude Code runs in a terminal and does not draw [MCP Apps](https://modelcontextprotocol.io/extensions/apps/overview)
views, so the server does not offer it `visualize-model`. See [View a model](view.md)
for clients that do.

### Codex

Codex reads MCP servers from `~/.codex/config.toml`, shared by the Codex CLI, the
IDE extension and the desktop app. Register the server from a terminal:

```bash
codex mcp add screenplay -- \
  docker run -i --rm -v "<path-to-your-model>:/model" cratis/screenplay mcp /model
```

Or add the table yourself. A `.codex/config.toml` inside a trusted project
scopes the server to that project:

```toml
[mcp_servers.screenplay]
command = "docker"
args = [
  "run", "-i", "--rm",
  "-v", "<absolute-path-to-your-model>:/model",
  "cratis/screenplay", "mcp", "/model",
]
startup_timeout_sec = 30
default_tools_approval_mode = "writes"
```

The server marks every tool read-only except `apply` and `recover-workspace`, so
the `writes` approval mode prompts for exactly those two. In the Codex terminal UI,
run `/mcp` to list the connected servers. `codex mcp list` shows what is
configured.

Codex is not among the hosts the MCP Apps documentation lists as drawing views. The server offers `visualize-model` only to a host that advertises support, so use a client from [View a model](view.md) when you want the board.

### VS Code

Put this in your workspace's `.vscode/mcp.json`, using a workspace whose physical
root contains `specifications`:

```json
{
  "servers": {
    "screenplay": {
      "type": "stdio",
      "command": "docker",
      "args": [
        "run", "-i", "--rm",
        "-v", "${workspaceFolder}/specifications:/model",
        "cratis/screenplay", "mcp", "/model"
      ]
    }
  }
}
```

GitHub Copilot in VS Code draws MCP Apps views, so the event model board appears
inline in the chat. The [VS Code extension](../vscode.md) is a separate way to see
the same board on a `.play` file and does not need the MCP server.

### Claude Desktop

Add the server to `claude_desktop_config.json` (Settings, Developer, Edit Config)
and restart the app:

```json
{
  "mcpServers": {
    "screenplay": {
      "command": "docker",
      "args": [
        "run", "-i", "--rm",
        "-v", "<absolute-path-to-your-model>:/model",
        "cratis/screenplay", "mcp", "/model"
      ]
    }
  }
}
```

Claude Desktop draws MCP Apps views, so it shows the event model board.

### Other clients

Configure `docker` with the same arguments in the client's stdio server
configuration. Do not add flags that write to standard output; the server's
output must carry only protocol messages.

Reading, inspection and proposals do not write model source. `apply` and
`recover-workspace` can replace or restore source and state, and both advertise
`readOnlyHint: false` and `destructiveHint: true`. Journaling supports recovery;
it does not make a write non-destructive. Configure the client to ask before
both tools run. The server does not add its own human-confirmation step.

## Use the .NET tool instead

If you would rather run the server as a local process, install the tool. It needs
the .NET 11 SDK:

```bash
dotnet tool install --global Cratis.Screenplay.Tool
screenplay --version
```

To update it later, run `dotnet tool update --global Cratis.Screenplay.Tool`.
Ensure the .NET global-tool directory is on `PATH`.

Then in any configuration above, replace the Docker command with `screenplay` and
the arguments with `mcp` followed by the absolute path of the root, with no
mount. For example, in Claude Code:

```bash
claude mcp add --transport stdio screenplay -- screenplay mcp "<path-to-your-model>"
```

In a JSON or TOML configuration that becomes `"command": "screenplay"` and
`"args": ["mcp", "<absolute-path-to-your-model>"]`. Supply the real absolute path for your
operating system; JSON and TOML do not expand environment variables.

## Verify the connection

Ask the client:

```text
List the tools the screenplay MCP server offers.
```

The tool list gives brief calling guidance. See the [tool reference](reference.md)
for detailed contracts, including how to [look up AST kinds](reference.md#discover-typed-syntax).

Then ask it to look at an existing model:

```text
Use the screenplay server to describe the application: how many modules,
features and slices does it have, and are there any diagnostics?
```

For an existing model, you should receive compact model counts and a
`sourceRevision`, which identifies the source snapshot, rather than the entire
model text. Ask the assistant to confirm the workspace root as well. Check that
it names the folder you intended, or `/model` for the Docker mount.

If the folder has no `.play` files, continue with [Create a model](create.md) to
open the empty workspace, review its first proposal and apply it. If you already
have a model, [Explore a model](explore.md) shows how to ask about its behavior
without editing it. Neither reading nor proposing writes model source.

## Keep the model's identity state

After the first apply, keep `.screenplay/identities.json` with the model in source
control. It contains stable identity assignments and document mappings, not a
second copy of your `.play` source. Reopening the same root loads those identities
automatically.

Do not delete a pending-operation marker or backup to make an error disappear.
Inspect `workspace-state`; use explicit recovery only after reviewing its status.
See [identity state and recovery](recovery.md).

## Check common startup failures

- **`docker` not found:** verify `PATH` or configure the absolute path of the executable. Check that Docker is running with `docker info`.
- **Server times out on first start:** the image was still downloading. Run `docker pull cratis/screenplay`, or raise the client's startup timeout; Codex uses `startup_timeout_sec`.
- **Permission denied on apply (Linux):** add `--user "$(id -u):$(id -g)"` before the image name.
- **Root rejected:** the path passed to `mcp` must be an existing physical directory, or a missing directory whose parent exists, not a symlink or one `.play` file. Links in ancestors are also rejected. With Docker that is the container path `/model`, so check the host path on the left of `-v` instead.
- **Empty model although files exist:** the host path on the left of `-v` does not exist, or is misspelled. Docker creates a missing host directory for a `-v` mount instead of failing, so the server opens an empty folder. Check the path exists before you start the client.
- **Missing runtime (.NET tool):** install the .NET 11 SDK and retry `screenplay --version`.
- **Identity conflict:** retain the state file; do not bootstrap over it. Restore externally changed declaration names or paths before making an explicit refactoring proposal.
- **Pending operation:** inspect recovery status before opening or editing the model.

The [MCP reference](reference.md) lists tools, validation policies and limits, including `propose-records` for standard record scaffolds and `propose-number-enum-members` for positional enum pins. Both preview changes and write nothing until explicit `apply`.

[cli-installation]: /cli/getting-started/#install-it
[cli-desktop-mcp]: /cli/reference/screenplay-desktop-mcp/
