---
id: 0210
title: Derive rename occurrences from the C# rename plan
status: proposed
stage: none
class: contract
reversibility: costly
applies-to:
  - Source/DotNET/Screenplay/Workspaces/**
  - Source/DotNET/Screenplay.Mcp/**
  - Source/Screenplay/VSCodeExtension/**
  - Documentation/screenplay/mcp/**
---

## Context

A saved-file editor must be able to resolve a declaration or reference and show its exact rename sites. The dependency index answers a different question: how named model elements depend on one another. Decision [0164](0164-editor-repair-bridge-transport.md) keeps writes in the reviewed server proposal and Apply path.

## Proposed decision

Use C# `read-occurrences` for the positions of authored identifier edits. Select by a saved-revision handle or source position; a position on a qualifier selects that qualifier's declaration. The read shares the rename planner and trivia locator, uses an unused probe name, and never enters the write transaction. It reports UTF-16 coordinates, candidates when ambiguous, and the planner's reason when unavailable. It does not validate the user's new name and does not report incidental non-identifier changes like event pins. Keep `find-references` for dependency roles and discover the new read via `tools/list`, without changing `repair-capabilities` v1.

The editor can consume the read when it adds saved-file references and rename. A rename still goes through the existing proposal, byte review, and server Apply; a direct editor edit cannot migrate identity state or insert event pins. There is no new CLI command, TypeScript resolver, Monaco provider change, or support for dirty buffers in this decision.

Do not infer rename sites from dependency bindings or TypeScript definitions: either resolver can omit edits that the planner makes, including repeated dependency declarations and typed keys. If this proposal is not adopted, keep the existing declaration-only repair entry point; clients cannot provide trustworthy rename sites at the cursor. Define the C# and MCP contract before any editor client consumes it.

## Verification

**Done when:** For a supported rename on the same saved revision, replacing the reported spans reproduces the proposed identifier edits; refused targets report why without retaining a proposal.

**Verify by:** Compare reported positions and actual proposal bytes across representative rename forms, and exercise the MCP tool catalog, revision checks, paging, and refusal over the connection.
