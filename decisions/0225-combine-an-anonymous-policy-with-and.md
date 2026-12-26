---
id: 0225
title: Combine an anonymous policy with other policies using `and`
status: proposed
stage: none
class: contract
reversibility: costly
amends: 0103
applies-to:
  - Source/DotNET/Screenplay/**
  - Documentation/screenplay/**
---

# 0225. Combine an anonymous policy with other policies using `and`

## Context

Item 2 of [0103](0103-admit-the-anonymous-policy-condition-in-esm-v31.md) requires an anonymous policy to be the whole effective authorization of a command or query, so `authorize Anyone and Staff` reports `PLAY0806`. A model that states a public policy alongside a restricting one cannot be written, although the combination has one plain meaning: `anonymous` always holds, so the other policy decides ([Cratis/Arc#3974](https://github.com/Cratis/Arc/issues/3974)).

## Decision

1. An `authorize` expression that names an anonymous policy is accepted when it is that single policy, or when every anonymous operand reaches the root through `and` only and at least one operand is not anonymous. Otherwise it reports `PLAY0806`. The executable model also refuses such a combination when more than one policy reference has input mappings, or one input is mapped twice.
2. An anonymous policy anywhere below an `or` is refused, including where the result would be sound. The other operand of an `or` with an anonymous policy could never decide, so what the author wrote would be silently lost.
3. An expression that names only anonymous policies is refused.
4. The effective authorization of a command or query is held to the same rule. `PLAY0804`, `PLAY0805` and `PLAY0807` are unchanged, so an anonymous gate still cannot sit under or above another gate.
5. The executable semantic model keeps the authored combination. A command or query that uses one selects a new ESM version, whose number is assigned when the version is added. Every other model keeps the version and bytes it selects today.

Items 1, 3, 4 and 5 of 0103 are unchanged.

A new version is needed because an older consumer may map any gate that names an anonymous policy to `[AllowAnonymous]`, and so admit callers the other policy refuses.

## Options considered

- **Accept anonymous operands joined by `and` only (chosen under the delegation).** The rule is short, and widening it later is compatible.
- **Also accept sound forms under `or`, such as `(Anyone and X) or Y`.** Rejected: the rule grows harder to state for no gain an author needs.
- **Drop the anonymous operand from the executable model.** No new version would be needed, but the model would lose what the author wrote.
- **Keep refusing every combination.** Leaves the reported model impossible to write.

## Default if unanswered

The combination stays refused.

## Verification

**Done when** `authorize Anyone and Staff` binds to the new version, a caller without the role and a caller without an identity are both refused, and every expression with an anonymous policy under `or` reports `PLAY0806`.

**Verify by** the compiler, binder and policy evaluation specifications, and by the earlier golden vectors staying byte-identical.

## Consequences

- Consumers admit the new version before they can use a combination, and must never emit `[AllowAnonymous]` for one.
- Repeated `authorize` lines on one declaration combine with `and`, so `authorize Anyone` followed by `authorize Staff` is accepted and only staff get in.
- `PLAY0806` and `PLAY0807` also apply to graph query declarations. The executable model applies the same version gate to graph queries as to commands, ordinary queries and performed queries.
