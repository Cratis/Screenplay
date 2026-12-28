---
id: 0218
title: A policy state condition compares with the caller's user name in ESM v87
status: proposed
stage: none
class: contract
reversibility: costly
applies-to:
  - Source/DotNET/Screenplay/**
  - Documentation/screenplay/policies.md
  - Documentation/screenplay/identity.md
---

# 0218. A policy state condition compares with the caller's user name in ESM v87

## Context

A state condition can compare recorded text with `$identity.id` ([0157](0157-caller-identifier-in-policy-state-conditions-esm-v49.md)). A read model that records who holds an item by user name could not be compared with who is asking, although a query key already takes `$identity.userName` ([Cratis/Screenplay#1621](https://github.com/Cratis/Screenplay/issues/1621)).

## Decision

1. A state condition may compare a required text property with `$identity.userName` using `==` or `!=`. Everything else 0157 refuses stays refused, with `PLAY0268`.
2. The user name is a distinct operand, `callerUserName`, beside `callerId`. An operand carries one of them and nothing else. A literal that reads `$identity.userName` is still a literal.
3. A policy that uses the user name denies a caller whose user name is missing or empty before Boolean composition, so `!=`, `not` and `or` cannot allow. The identifier and the user name are required independently, only when the policy uses them, and neither replaces the other.
4. The comparison is ordinal, as for the identifier.
5. Only a model with the operand in a policy selects ESM v87. A `userName` on a caller fixture stays ESM v83. Earlier models keep their version, bytes and revision.

## Consequences

- Consumers must admit v87 and resolve the operand from the authorized caller's user name, or refuse the model.
- A user name can change or be reused, unlike an identifier. Authors choose which one their read model records.
