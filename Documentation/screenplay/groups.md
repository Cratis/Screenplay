---
title: "Groups"
description: "Declare the groups a Screenplay application recognizes and use them in policies without putting tenant membership in the model."
---

# Groups

Declare a group when a [policy](policies.md) should check membership by name. A group describes who belongs together; a [role](roles.md) describes what someone can do.

```screenplay
group FinanceTeam
  description "The people in the finance department who handle invoices and payments"

policy IsFinanceDepartment
  require group "FinanceTeam" or claim "department" matches "Finance"
```

`group <Name>` is a top-level declaration. Its only body line is an optional `description "<text>"`. Names start with a letter or underscore, followed by letters, digits, `_`, `.`, `:` or `-`. Names compare case-sensitively and must be unique across the application, including across files. Groups do not carry roles or nest in the model. Cratis Identity assigns roles to groups at runtime, per tenant.

A policy can test `group "<Name>"` anywhere it can test a role, including under `not`, `and` or `or`. Declare the group locally or use `prefix:name` if another system owns the group. An undeclared local name is an error (`PLAY1236`), even if the application declares no groups.

The evaluator checks the caller's `groups` claims: the claim type is compared case-insensitively and the claim value case-sensitively. A missing claim does not match. A reaction that `runs as system` has no group claims. For a specification, write `claim "groups" = "FinanceTeam"` under `given caller`, or use `given caller as <Persona>` to derive the claim from a persona's policy.

Availability and screens do not reference groups directly. Screens reach groups through authorization policies. Cratis Direct forms [audiences](availability.md) from tenants, roles, groups and people at runtime; the model names the audience, not its members or tenants.
