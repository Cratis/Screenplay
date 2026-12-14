---
id: 0203
title: Group declarations and membership policies (ESM v80)
status: accepted
stage: implemented
class: contract
reversibility: costly
decided: 2026-12-14
decider: Einar Ingebrigtsen (owner decisions for Cratis Identity access control)
applies-to:
  - Source/DotNET/Screenplay/**
  - Source/Screenplay/Compiler/**
  - Source/Screenplay/Monaco/**
  - Source/Screenplay/VSCodeExtension/**
  - Documentation/screenplay/**
---

## Context

An application needs names for the groups its policies recognize without putting actual people, tenant names or per-tenant role assignments into the model. Roles are capabilities; group membership is a fact supplied by the host.

## Decision

- **`group <Name>` is a top-level declaration**, with at most one `description "<text>"` line. Names use the role-name grammar and compare ordinally. Groups neither carry roles nor nest in the model.
- **A policy's `group "<Name>"` atom** checks a caller claim whose type equals `groups` ordinally ignoring case and whose value equals the group name ordinally. The caller shape does not change; a `runs as system` identity has no groups. A specification may supply the claim explicitly or synthesize it from a persona policy.
- **Diagnostics.** `PLAY1233` rejects a missing quoted policy atom; `PLAY1234` rejects a malformed declaration; `PLAY1235` rejects duplicate declarations; `PLAY1236` rejects an undeclared local group even when no group is declared. An external `prefix:name` reference does not need a declaration.
- **ESM v80 is selected only when a model declares or requires a group.** `application.groups` is omitted when empty; otherwise it contains objects with `name` and optional `description`, ordered by name. `{"kind":"group","group":"<Name>"}` is a distinct policy condition. v79 and earlier do not admit either form. Syntax JSON omits empty `groups` and missing descriptions.
- **No direct availability or screen references.** Availability uses audiences; screens reach groups through named authorization policies. Rename remains unsupported, and the diagnostic hints at the fix without proposing an automatic edit.

## Consequences

Stage reads the declarations and realizes the policy condition using the caller's `groups` claims with the specified comparison. Cratis Identity supplies tenant-scoped membership and assigns roles to groups per tenant; Arc carries those claims to policy evaluation. Cratis Direct builds audiences from tenants, roles, groups and people without putting membership in a `.play` file. Consumers that do not support v80 must refuse it.
