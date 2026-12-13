---
id: 0199
title: Role declarations - the roles an application owns, what they carry and who may assign them (ESM v78)
status: accepted
stage: implemented
class: contract
reversibility: costly
decided: 2026-12-13
decider: Einar Ingebrigtsen (owner decisions for Cratis Identity access control, 2026-12-13)
applies-to:
  - Source/DotNET/Screenplay/**
  - Source/Screenplay/Compiler/**
  - Source/Screenplay/Monaco/**
  - Source/Screenplay/VSCodeExtension/**
  - Documentation/screenplay/**
---

## Context

A policy requires a role by name (`require role "Maintainer"`), but nothing in a model says which roles exist. Cratis Identity now assigns an application's roles to people, groups and machine callers per tenant, and the owner decided that the application owns *which* roles exist: only declared roles can be assigned, with no custom roles. Arc carries those declarations at runtime (`[assembly: DeclareRole(...)]`), and Stage generates them from the model. The model therefore has to say which roles there are, what each means, which roles it carries - including Cratis Identity's own `cratis-identity:access-administrator` and `cratis-identity:access-reader` - and whether only the operator may assign it.

## Decision

- **`role <Name>` is a top-level declaration** beside `policy` and `persona`, with an optional body: `description "<text>"`, any number of `carries <Role>` lines and `operator only`. A name starts with a letter or underscore followed by letters, digits, `_`, `.`, `:` or `-`, and compares case-sensitively, the way a policy compares the caller's roles.
- **A role written `prefix:name` belongs to another system.** It is never declared by the application and never reported as undeclared.
- **Diagnostics.** `PLAY1224` (error) a malformed declaration; `PLAY1225` (error) a role declared twice; `PLAY1226` (error) a role that carries itself, directly or through declared roles; `PLAY1227` (warning) a policy's `role` condition or a role's `carries` naming a role that is neither declared nor `prefix:name`, reported only once the application declares at least one role. An application that declares no role is not checked, so existing models keep compiling without warnings.
- **ESM v78 carries the declarations.** Binding selects v78 only when the model declares a role. `application.roles` holds one object per role, ordered by name: `name`, optional `description`, `carries` in declaration order and `operatorOnly`. A model without roles keeps its earlier version and bytes; the syntax JSON omits `roles`, a missing `description` and a false `operatorOnly`, so every existing document keeps its bytes.
- **Declarations do not change how a policy is decided.** The reference evaluator does not expand `carries`; whoever assigns roles gives a person the roles a role carries. Declarations are contract metadata for the hosts that realize the model.
- **Not renamable yet.** Like policies, roles have no safe rename: a rename would have to rewrite quoted `role "<Name>"` conditions. Rename refuses a role as it refuses a policy.

## Consequences

Stage reads `SemanticApplication.Roles` (`SemanticRole`: `Name`, `Description`, `Carries`, `OperatorOnly`) and generates the application's role declarations. Consumers that read ESM JSON read `application.roles` from v78. Models that start declaring roles see `PLAY1227` warnings for the roles their policies require but do not declare; declaring those roles is the fix.
