---
id: 0215
title: Synthesize persona callers for policies that exclude roles
status: proposed
stage: none
class: contract
reversibility: costly
applies-to:
  - Source/DotNET/Screenplay/Syntax/Specifications/**
  - Source/DotNET/Screenplay/Completeness/**
  - Source/Screenplay/Compiler/Syntax/PersonaCallers.ts
  - Source/Screenplay/Compiler/Completeness/**
  - Documentation/screenplay/personas.md
---

## Context

[0042](0042-persona-callers-in-specifications.md) refuses to synthesize a caller for a persona when any of its policies contains `not`. `role "Clerk" and not role "Guest"` is refused, although a caller with only the role `Clerk` satisfies it. In a specification the author can write an explicit `given caller`. Tools that act as a persona have no such option and lose the access the policy grants ([#1608](https://github.com/Cratis/Screenplay/issues/1608)).

## Proposed decision

This replaces the `not` part of rule 2 under "Synthesis" in 0042. Everything else there stays.

1. A `not` is supported when it covers only roles: one role, or roles combined with `and`, `or`, `not` and grouping. If any policy of the persona reads state, none of its policies can use `not`, because the caller may need an id that a synthesized caller does not have. Any other `not` is refused with `negation` wherever it occurs, also in an `or` alternative that is not chosen.
2. The caller is built from the positive conditions as before. A `not` adds no role or claim. It is a buildable alternative of an `or`, but it never makes an `or` count as already satisfied.
3. Every policy is then evaluated against the finished caller. If one does not hold, synthesis is refused with `negation`, naming that policy.
4. There is no search for another caller. If the leftmost choice conflicts with a `not`, synthesis is refused.

No syntax, refusal reason or executable semantic model version is added. A persona that could be synthesized before gets the same caller, so its canonical bytes and revision are unchanged.

## Options considered

- **Build, then verify (proposed):** the result is predictable and every returned caller satisfies every policy.
- **Search for any satisfying caller:** accepts more personas, but the chosen caller becomes hard to predict and can change when an unrelated policy is edited.
- **Drop the policy that contains `not`:** rejected. The caller would no longer satisfy the persona's policies.
- **Support `not` over claims, groups and authentication:** deferred. A persona caller is always authenticated, so `not authenticated` can never hold, and an absent claim makes some comparisons unknown instead of false.

## Default if unanswered

0042 stays in force as written, and personas with `not` need an explicit `given caller`.

## Verification

**Done when** both compilers give the same caller or refusal for excluded roles, conflicting policies, nested exclusions and unsupported `not` forms.

**Verify by** the persona caller specifications in both languages, the shared persona completeness vectors and a bound specification that runs with such a caller.

## Consequences

- Specifications that failed with `PLAY0573` for an excluded role now bind.
- The opt-in `personas` check knows these callers, so it can report a denied command, query or screen that it treated as unknown before, and an unpinned `not` alternative.
