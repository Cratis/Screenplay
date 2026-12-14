---
id: 0201
title: Navigation logos use /assets/ URLs for model-root assets
status: proposed
stage: none
class: contract
reversibility: costly
applies-to:
  - Source/DotNET/Screenplay/Files/**
  - Source/DotNET/Screenplay/Parsing/**
  - Source/DotNET/Screenplay/Workspaces/**
  - Source/DotNET/Screenplay.Mcp/**
  - Source/DotNET/Tool/**
  - Source/Screenplay/Compiler/**
  - Source/Screenplay/Monaco/**
  - Documentation/screenplay/**
  - Samples/**
---

## Context

Stage serves the model root's `assets` folder at `/assets/`. A navigation logo is already a URL, but the language tools did not check it. A bare relative URL depends on the browser route, not the location of the declaring document. Studio previews currently show only inline `data:` logos ([Cratis/StudioIssues#1646](https://github.com/Cratis/StudioIssues/issues/1646)).

## Decision

For [Cratis/Screenplay#1218](https://github.com/Cratis/Screenplay/issues/1218), keep `logo image "…" title "…"`. `/assets/<path>` names `<model root>/assets/<path>`, regardless of which document declares the logo. Ignore queries and fragments for checks, but preserve the authored URL.

Both compilers warn (`PLAY1230`) about unserved forms, unsafe paths and non-image extensions. Empty images and `data:`, `http://` and `https://` URLs do not warn. A host with a model root also warns (`PLAY1231`) if the local asset is missing, differs in case, crosses a link, is not regular, cannot be inspected or exceeds 5 MiB. Inspect metadata only, with no aggregate size check. Warnings preserve compatibility for existing models.

## Options considered

- Keep `logo image` and validate the model asset URL. This keeps Stage's existing serving contract and the authored syntax.
- Add `logo asset`. Another syntax would change the AST, printer and downstream consumers without changing serving behavior.
- Declare the asset folder in Screenplay. This would conflict with Stage's fixed folder and require a new cross-host contract.

## Default if unanswered

The unchecked URL behavior remains, and authors discover broken images only at render time.

## Timeline and scope

Ship the checks with #1218; do not wait for Studio asset serving.

The navigation logo in C# and TypeScript, file-aware diagnostics in the CLI, MCP and persisted workspaces, Monaco authoring, VS Code's existing diagnostic paths, the diagnostic contract, documentation and examples. The UI profile identity logo, grammar, printer, Scene, executable model and asset serving are unchanged.

## Verification

**Done when:** a valid local logo compiles without warnings, an unsupported URL warns in both compilers, and a model-root host warns about locally unavailable assets. All samples with local logos ship their files.

**Verify by:** run the shared compiler diagnostic vectors, C# logo-asset and sample specs, and CLI and MCP regression specs.

## Consequences

Authors can ship a separate image without changing the logo declaration. A model that needs its logo in Studio still embeds it. The compiler neither fetches remote images nor verifies an aggregate asset budget.
