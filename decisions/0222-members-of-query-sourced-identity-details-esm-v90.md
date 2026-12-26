---
id: 0222
title: A command event mapping reads one member of a query-sourced identity detail in ESM v90
status: proposed
stage: none
class: contract
reversibility: costly
amends: 0204, 0210
applies-to:
  - Source/DotNET/Screenplay/**
  - Source/Screenplay/**
  - Documentation/screenplay/**
---

# 0222. A command event mapping reads one member of a query-sourced identity detail in ESM v90

## Context

A detail sourced from a query is a read-model row. A command often has to record one value of that row, such as the caller's department, and could not: [0204](0204-identity-block-admission.md) admits only whole scalar details in event mappings and keeps read-model details and their member paths out, and [0210](0210-host-resolved-identity-details.md) keeps them unmappable even when a host supplies a value ([Cratis/Screenplay#1610](https://github.com/Cratis/Screenplay/issues/1610)).

## Decision

1. A command's produced-event mapping may read `$identity.<detail>.<member>` when the detail is sourced from a query and the member is a property of its read model with a primitive or concept type that is not a collection.
2. The path goes one member deep. The whole row is not mappable, and members of claim, code or file details are not readable.
3. Commands are the only position. Reactions, conditions, tags, query parameters and authorization keep refusing detail reads.
4. The member's type must match the event property: a required member may fill a required or an optional property, an optional member only an optional one. The detail being optional does not stop a required member from filling a required property.
5. The model carries an `identityDetail` expression with the detail name, the member's semantic property id as `property`, and the member's type.
6. An absent detail is settled when the command runs. An anonymous caller, no row or no member leaves an optional event property out and rejects a required one.
7. The host supplies the whole row. On `SemanticExecutionRequest.IdentityDetails` it is a composite value keyed by read-model property id, or `SemanticValue.Null` for no row. The host resolves the row as 0204 requires: as the caller, under the query's authorization and against pre-command state. The reference evaluator does not run identity queries, and reports unsupported when a command maps a member of a detail the host did not supply.
8. The reference evaluator refuses the command when the supplied row is not a composite value, holds the mapped member more than once, or holds a property that the detail's read model does not declare. A row without the mapped member counts as if the member were absent, also when the read model requires it: an optional event property is left out and a required one is refused.
9. Only a model with such a mapping selects ESM v90. Other models keep their version, bytes and revision.

Items 1 to 3 narrow the "Mapping only" rule of 0204. Item 4 replaces its rule that an optional detail cannot be mapped to a required target, only for a required member of a query-sourced detail; whole scalar details keep the rule. Item 7 replaces the statement in 0210 that a query-sourced detail cannot be mapped even when a host supplies it. The rest of both records stays.

## Options considered

- **Map the whole row.** An event property would take a read-model shape, so a change to the read model would change the event.
- **Deeper paths and collection members.** No case needs them, and each needs further rules for absence and type.
- **Refuse a required target because the detail is optional.** It would rule out recording a value that the command requires; rejecting at run time states the same requirement.
- **Let the evaluator run the query.** Running it as the caller, under the query's authorization and against pre-command state, is the host's resolution duty under 0204.
- **Accept a row with unknown property ids.** The mapped member would count as absent, so a host that keys the row wrongly would record events without the value and nobody would be told.
- **Require every declared member in the supplied row.** It would refuse a command over a member it does not read. The host remains responsible for supplying the whole row.

## Default if unanswered

The member path stays refused. An author records a value from a claim-sourced or code-sourced scalar detail.

## Consequences

- Consumers must admit v90, resolve the row once per request as the caller and read the property by id, or refuse the model.
- The evaluator checks property ids, not where the row came from. A row with an id that the detail's read model does not declare gets a refused command. A host that leaves the mapped member out gets the same outcome as for an absent member, which passes silently for an optional property.
- The recorded value is a copy that stays in the event. Permission to read the query does not decide who may read the event later. The property's own concept decides whether the value is treated as personal data, and later changes to the row do not change the event.

## Verification

Done when: a command records a member of a query-sourced detail from a host-supplied row, an absent member is left out of an optional property and rejects a required one, the model selects ESM v90, and earlier goldens and schemas are byte-identical.

Verify by: the binding, execution and versioning specifications of the semantic model.
