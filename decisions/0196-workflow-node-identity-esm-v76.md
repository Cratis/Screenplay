---
id: 0196
title: Give workflows and their nodes identities in ESM v76
status: proposed
stage: none
class: contract
reversibility: costly
amends: 0053, 0124
applies-to:
  - Source/DotNET/Screenplay/Semantics/**
  - Source/DotNET/Screenplay/Comparison/**
  - Source/DotNET/Screenplay.Mcp/**
  - Documentation/screenplay/esm/**
---

## Context

Consumers can refer to a workflow approval by name, but cannot use the semantic
source map to navigate to its declaration ([#1441](https://github.com/Cratis/Screenplay/issues/1441)).
An approval is a workflow node and does not need a separate identity kind.

## Decision

A workflow is addressed by application and workflow name. A workflow node is
addressed by application, owning workflow name and node name. Binding resolves
these addresses and records the declaration locations in the source map. With no
catalog assignments for the addresses, the IDs are the address-derived bootstrap
IDs. No grammar, catalog materialisation, MCP kind choices or state machine
identities change.

Binding selects ESM v76 only when the model contains a workflow. The v76 writer
adds `id` to each workflow and each of its nodes. Earlier ESM versions continue to
write their original shape; when reading a workflow from an earlier version, the
reader derives IDs from the names, using the application name as the application
identity seed because the older ESM does not carry the catalog identity.

## Consequences

Consumers can navigate from a workflow or approval node ID to its source
location. These are not rename-stable identities. Comparison matches workflows
by name until catalog materialisation is available; a rename is removal plus
addition. Catalog materialisation, rename support and MCP addressing are deferred.
