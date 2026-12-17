---
id: 0208
title: Operation approval by role
status: proposed
stage: none
class: contract
reversibility: costly
decider: L0 (implementation of slices 1–2 only)
applies-to:
  - Source/DotNET/Screenplay/**
  - Source/Screenplay/Compiler/**
  - Documentation/screenplay/commands.md
  - Documentation/screenplay/agents.md
---

Issue: Cratis/Screenplay#1166.

## Context

Some commands should wait for a separate approval after the caller is authorized. The `agents` block allows exposure, not authorization or approval. Approval must never be inferred from a machine caller, even an authenticated one.

## Decision

Delegated-agent implementation approval (L0, 2026-12-16): slices 1–2 only (syntax, validation and refusing binder). This is not acceptance of executable admission.

1. Add one optional `approve by <Policy or Persona>` line to the command body as a sibling of `authorize`. It names a declared policy whose requirement is a role, or a persona with such a policy. Reject malformed clauses, duplicate clauses, undeclared names and non-role approvers. `agents` continues to refuse approval directives and points at the command clause.
2. Preserve the clause in source and syntax JSON. Omit the member if absent, leaving existing model bytes unchanged. The binder refuses commands with the clause (`PLAY1256`); there is no ESM schema or version change.
3. ESM admission, executor outcomes `approved`/`denied`, and Stage rendering explicitly wait for Cratis/Arc#3717. Do not infer those contracts from the syntax preview.

A workflow `approval <Node> by <Persona or Policy>` is a step inside a durable workflow. [#1507](https://github.com/Cratis/Screenplay/issues/1507) covers approval answers through an ability (`via`); [#1441](https://github.com/Cratis/Screenplay/issues/1441) covers source navigation for workflow approval nodes (see [0196](0196-workflow-node-identity-esm-v76.md)). This operation-level clause neither adds a workflow node nor reuses its identity, outlets, or execution contract.

## Scope

In scope: C# and TypeScript authoring, validation and syntax transport, canonical printing, binder refusal, editor and MCP syntax discovery, documentation and specs.

Out of scope: ESM admission and versioning, execution, Stage rendering, changes to workflow approval, and executable samples.

## Alternatives considered

Putting approval in `agents` would make the command's policy depend on which surface exposes it. Making the syntax executable now would publish a contract before the runtime can honor it. Keeping the clause on the command and refusing executable binding avoids both problems.

## Consequences

Model authors can express a role-based approval requirement without presenting it as runnable. Existing authorization and agent exposure remain unchanged. A consumer must not treat the absence of an executable approval contract as permission to execute a command that declares one.
