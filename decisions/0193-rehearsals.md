---
id: 0193
title: Rehearsals - stages inside production with an availability preset and their own settings (ESM v74)
status: accepted
stage: implemented
class: contract
reversibility: costly
decided: 2026-12-11
decider: Einar Ingebrigtsen (direct request in a design session, Cratis/Architecture#71)
applies-to:
  - Source/DotNET/Screenplay/**
  - Source/Screenplay/Compiler/**
  - Source/Screenplay/Monaco/**
  - Source/Screenplay/VSCodeExtension/**
  - Documentation/screenplay/**
  - Samples/**
amends: 0162, 0169
---

## Context

A Cratis solution needs one deployment: production. Parts of it are turned on and off with availability (decisions 0162 and 0169). Some work still needs a separate stage to try things out: an integration against a partner's test system with another address or secret, data that must not mix with real data, or a set of parts switched on together. Today that means a second deployment, which is what Cratis says you do not need.

The epic Cratis/Architecture#71 introduces the **rehearsal**: a stage inside the production deployment that the application declares, an authorized caller selects per request, and that defaults to none (production). The runtime parts (Arc, AuthProxy, Chronicle, Lens, Showrunner, Stage) follow a shared contract. This record settles what the language says.

## Decision

- **The word is rehearsal.** Never "environment": in Cratis and elsewhere an environment is a deployment target, which is exactly what a rehearsal is not. Screenplay's existing environment requirements keep their name; they list what any deployment must supply.
- **`rehearsal <Name>` is a top-level declaration** with an optional body of a `description`, `grants <Audience>` lines and `suspends <PartPath>` lines. A part path names a module, a feature or a slice from the module down, separated by `/`, with nested features between.
- **Names.** `^[A-Za-z][A-Za-z0-9-]{0,31}$`, unique ignoring case. The runtime lowercases the name in physical database names, so the shape is held at compile time. `Production` and `Main` are reserved in any casing: production is the absence of a rehearsal.
- **A fourth grant level.** A request in a rehearsal also holds the audiences the rehearsal grants, and the parts it suspends are suspended for it, next to the tenant, user and system levels. The preset applies on top of production: gates and real grants, then the preset, then per-request overrides. It never removes a grant and never resumes a part. The reference evaluator applies it with `SemanticRehearsals.Apply`; specifications still run with everything available, so there is no `given rehearsal`.
- **Settings.** `setting <name> in <Rehearsal> = <literal>` and `setting <name> in <Rehearsal> from secret <Name>` give a system setting its value in one rehearsal. Without one, the rehearsal uses the production value. Like every setting, these are realization metadata and never change executable bytes. Environment requirements list `rehearsals.<Rehearsal>.systems.<System>.<setting>` for each setting a rehearsal does not set, as optional, with the key it falls back to.
- **Executable model.** ESM v74 carries `application.rehearsals`, ordered by name, each with `name`, optional `description`, `grants` and `suspends` in declaration order. A model without rehearsals keeps its version and bytes.
- **Diagnostics.** `PLAY1213` malformed declaration, `PLAY1214` invalid name, `PLAY1215` reserved name, `PLAY1216` duplicate, `PLAY1217` undeclared audience in `grants`, `PLAY1218` a `suspends` path that names no part, `PLAY1219` a setting in an undeclared rehearsal. A setting mapped twice for the same rehearsal stays `PLAY0994`.

## Options considered

- **Call it an environment.** Not taken: the word already means a deployment target in the `cratis env` CLI, Studio, `NODE_ENV`, ASP.NET and GitHub, and the point of the feature is that no second deployment is needed.
- **A rehearsal as an audience.** Not taken: an audience cannot carry configuration or data, and an audience cannot suspend a part.
- **Settings in the rehearsal block (`rehearsal Staging` / `system PartnerApi` / `setting ...`).** Not taken: a system's settings stay together under the system, so one reads every value a system can have in one place, and a rehearsal stays an availability preset.
- **Dotted part paths (`Payments.Settlement`).** Not taken: the runtime contract and the override bitset use `/`-separated paths; one spelling everywhere.

## Default if unanswered

A team that needs a sandbox integration or isolated trial data runs a second deployment, and its configuration and availability drift from production.

## Timeline and scope

In scope: the grammar, both compilers, the diagnostics, ESM v74 with its golden vector and schema, the printer, rename, the reference evaluator, the editor surfaces, environment requirements and `screenplay environment`, the documentation and the samples (Cratis/Screenplay#1459, #1460). The runtime selection, trust rules, data isolation and the override bitset belong to Arc, AuthProxy, Chronicle, Lens, Showrunner and Stage under Cratis/Architecture#71.

## Verification

Done when both compilers accept and refuse the same forms with the same codes, the executable model round-trips rehearsals in v74 with a golden vector, applying a preset adds its audiences and suspended parts, and `screenplay environment` lists the optional rehearsal keys with their fallbacks.

## Consequences

A model says which rehearsals exist and what each switches on, off and points elsewhere. Renaming a module, feature or slice does not rewrite the paths a rehearsal suspends; the stale path is reported as `PLAY1218`. Hosts must refuse ESM v74 until they support rehearsals.

Related: Cratis/Architecture#71, decisions 0162 and 0169.
