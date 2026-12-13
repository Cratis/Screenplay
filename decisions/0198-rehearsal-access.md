---
id: 0198
title: Rehearsal access - who may select a rehearsal and override availability in it (ESM v77)
status: accepted
stage: implemented
class: contract
reversibility: costly
decided: 2026-12-13
decider: Einar Ingebrigtsen (design session after round 2 of Cratis/Architecture#71)
applies-to:
  - Source/DotNET/Screenplay/**
  - Source/Screenplay/Compiler/**
  - Source/Screenplay/Monaco/**
  - Source/Screenplay/VSCodeExtension/**
  - Documentation/screenplay/**
amends: 0193
---

## Context

Decision 0193 lets an application declare rehearsals, and an "authorized caller" select one per request. Who is authorized was left to runtime configuration: roles in Arc's `Switching:RehearsalRoles`, and `Switching:OverrideRoles` and `Switching:OverridePermission` for who may override availability. That put access next to the deployment instead of next to the rehearsal, gave every rehearsal the same audience, and let availability be overridden in production. The epic Cratis/Architecture#71 settled that selecting a rehearsal is gated like a command or a query, and that the model says so.

## Decision

- **Two gates, availability first.** `available for|when|with ...` on a rehearsal is the availability gate grammar unchanged: it answers "is it there for you". `authorize <Policy>` names one declared policy: it answers "are you allowed". Both are optional, at most one `authorize` per rehearsal.
- **Production grants decide.** The gates are decided against the caller's tenant, user and system grants, including named systems - never against the rehearsal's own preset or audiences granted for the rehearsal only - so a rehearsal cannot grant access to itself.
- **Neither means nobody outside Development.** A rehearsal with neither gate is reported as information (`PLAY1223`), because Development still selects it. With only one gate that one decides, and `available` alone still requires an authenticated caller.
- **A policy over the caller.** Selecting a rehearsal has no command or query, so a policy with inputs or `reads` is refused (`PLAY1222`), and an undeclared policy is an error (`PLAY1221`). An `authorize` combining policies is malformed (`PLAY1213`).
- **Overrides live in a rehearsal.** `overrides narrow|widen for <Audiences>`, with an optional nested `authorize <Policy>`, says who may override availability per request in the rehearsal. `narrow` switches parts and audiences off only; `widen` switches them on and off. Suspensions are never overridable. Without it nobody may override availability in the rehearsal outside Development, and production always runs as declared.
- **Refusals are distinct.** `SemanticRehearsals.Access` answers `Selectable`, `NotAvailable` (an operator can grant the audiences) or `Forbidden` (the application decides who satisfies its policy); `SemanticRehearsals.OverridePermission` answers the permission a caller has.
- **Executable model.** ESM v77 carries `SemanticRehearsal.Availability` (the gates, in the module gate shape), `Policy` and `Overrides` with `Permission`, `Availability` and `Policy`. In canonical JSON a rehearsal writes `available`, `policy` and `overrides` (`permission`, `available`, optional `policy`) between `description` and `grants`, each only when declared. A model whose rehearsals declare no access keeps ESM v74 and its bytes.

## Options considered

- **Keep access in runtime configuration.** Not taken: every rehearsal would share one audience, the model could not say who a rehearsal is for, and overrides would remain possible in production.
- **Only `authorize`.** Not taken: whether a rehearsal is there for a tenant is an availability question an operator answers by granting an audience, not something the application owner should be asked for.
- **Decide availability with the rehearsal's preset applied.** Not taken: a rehearsal that grants the audience it is available for would make itself available to everyone.
- **Allow policy expressions.** Not taken: one named policy is what Arc registers as an ASP.NET Core authorization policy, and a combination can be written as a policy.

## Default if unanswered

Arc keeps role lists for rehearsal switching and overrides in configuration, the same for every rehearsal, and overrides stay possible in production.

## Timeline and scope

In scope: the grammar, both compilers, the diagnostics, ESM v77 with its golden vector and schema, the printer, the reference evaluator, the editor surfaces and the documentation (Cratis/Screenplay#1498). The selection endpoints, refusals, audit and the override bitset belong to Arc, AuthProxy, Lens, GuestList and Stage under Cratis/Architecture#71.

## Verification

Done when both compilers accept and refuse the same forms with the same codes, the executable model round-trips rehearsal access in v77 with a golden vector, and the reference evaluator refuses a caller a rehearsal is not available to before authorizing, never lets the preset open the gate, and refuses everyone for a rehearsal with neither gate.

## Consequences

A model says who each rehearsal is for and who may override availability in it. Hosts must refuse ESM v77 until they support rehearsal access. A model that declared rehearsals before this decision keeps compiling and reports `PLAY1223` until it says who may use them.

Related: Cratis/Architecture#71, decision 0193.
