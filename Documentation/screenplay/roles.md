---
title: "Roles"
description: "Declare the roles a Screenplay application owns: what each role means, the roles it carries and who may assign it, and how policies are checked against them."
---

# Roles

A [policy](policies.md) requires a role by name: `require role "Maintainer"`. Without anything else, the model does not say which roles exist. A misspelled role in a policy is not found until someone is denied, and the people who assign roles have no list to choose from.

A [group](groups.md) describes membership rather than a capability. A **role declaration** says which roles the application owns, what each one means and what holding it gives. The roles are the application's own: an access administrator assigns them to people, groups and machine callers, but cannot invent new ones. Hosts that realize the model read the declarations and publish them, so a tool such as Cratis Identity can offer exactly the declared roles.

## Declare a role

```screenplay
role Maintainer
  description "Runs the organization's workspace"
  carries Member
  carries cratis-identity:access-administrator

role Member
  description "Works in the organization's workspace"

role Operator
  description "Keeps the service running for every organization"
  carries Maintainer
  operator only

policy Maintainers
  require role "Maintainer"
```

- `role <Name>` is a top-level declaration, written beside `policy` and `persona`. In a folder of `.play` files it can sit in any file; the roles of every file make up the application's roles.
- **The name** starts with a letter or underscore, followed by letters, digits, `_`, `.`, `:` or `-`. It is the text a policy requires and a caller holds, compared case-sensitively, so `Maintainer` and `maintainer` are different roles. Each role is declared once (`PLAY1225`).
- **`description "<text>"`** says what holding the role means. It is shown to the people who assign it.
- **`carries <Role>`** gives whoever holds the role the carried role too. Write one line per carried role. A carried role is a declared role or a role another system owns (see below). A role cannot carry itself, directly or through the roles it carries (`PLAY1226`).
- **`operator only`** says that only the operator of the application may assign the role, never an access administrator inside a tenant. Use it for roles that reach across tenants or run the service itself. Only an `operator only` role may carry another `operator only` role, directly or through any chain of carried roles. This restriction also applies when loading an executable model.

A malformed declaration - a header without a name, another line in the body, a `carries` line without a role - reports `PLAY1224`.

## Roles another system owns

A role written `prefix:name` belongs to another system, which decides what it means. Cratis Identity owns two:

| Role | What it allows |
| --- | --- |
| `cratis-identity:access-administrator` | Assigning the application's roles to people, groups and machine callers in a tenant. |
| `cratis-identity:access-reader` | Seeing who holds which role in a tenant. |

An application does not declare these roles. It decides who gets them by carrying them: in the example above, every `Maintainer` is also an access administrator. A policy can require them too:

```screenplay
role Maintainer
  carries cratis-identity:access-reader

policy AccessReaders
  require role "cratis-identity:access-reader"
```

## How policies are checked against declared roles

An application that declares no role is not checked: its policies may require any role, as before.

Once it declares one role, it has said which roles exist. From then on, a `require role "<Name>"` in a policy, and a `carries <Name>` in a role, that names a role that is not declared reports the warning `PLAY1227`, unless the name is written `prefix:name`. A [persona](personas.md) holds policies, so the roles a persona's policies require are checked the same way.

The check is a warning, not an error: the model still compiles and binds. Fix it by declaring the role, or by correcting the name in the policy.

## What declarations change at runtime

Nothing in how a policy is decided. A policy still requires a role by name, and the caller either holds it or not; the [reference evaluator](policies.md#portable-evaluation) does not expand `carries`. Whoever assigns roles - Cratis Identity, or the host's own identity provider - is responsible for giving a person the roles a role carries.

The declarations are contract metadata for the hosts that realize the model. A model that declares a role selects [ESM v78](esm/esm-v78.schema.json), which carries `application.roles`; see [the executable model schema](executable-model-schema.md). A model without roles keeps its earlier version and bytes.

## Diagnostics

| Code | Severity | When |
| --- | --- | --- |
| `PLAY1224` | Error | A `role` declaration is malformed. |
| `PLAY1225` | Error | A role is declared more than once. |
| `PLAY1226` | Error | A role carries itself, directly or through other roles. |
| `PLAY1227` | Warning | A policy requires, or a role carries, a role that is not declared, while the application declares roles. |
| [`PLAY1258`](diagnostics.md#play1258) | Error | A role that is not `operator only` carries an `operator only` role, directly or through other roles. |

See [diagnostics](diagnostics.md#roles) for the full descriptions.
