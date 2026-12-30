---
title: "Cratis Screenplay sinks: choose where read models and graphs are stored"
description: "Every Screenplay read model and graph uses a default sink. Declare named sinks to keep reporting read models or graphs apart and map each to storage."
---

# Sinks

A sink is where a read model or a graph is stored. A Cratis Screenplay model never names a database. It names **logical sinks**, and the deployment maps each name to real storage, such as a MongoDB, PostgreSQL or SQL Server database for read models, or a Neo4j database for graphs.

Use a named sink when part of the state belongs somewhere else: reporting read models in a separate database, or one graph kept apart from another. A model that names no sinks needs nothing from this page.

## Default sinks

Every application has two implicit sinks: one for read models and one for graphs. A read model or graph that names no sink uses the default for its kind. You never declare a default sink, so every existing model keeps its meaning.

## Declare a named sink

Declare each named sink once, at the application level, with the kind of thing it stores:

```screenplay
sink Reporting for readmodels
sink People for graphs
```

A sink declared `for readmodels` stores read models only, and one declared `for graphs` stores graphs only. Sink names are unique across the whole application, compared ignoring case: `Reporting` and `reporting` cannot both be declared.

## Choose a sink

A read model or a graph chooses a sink with a bare `sink <Name>` line in its body, the same way a read model says [`passive`](readmodels.md#passive-decision-state):

```screenplay
sink Reporting for readmodels

concept Month : String
concept Money : Decimal

module Finance
  feature Revenue
    slice StateView MonthlyRevenue
      readmodel MonthlyRevenue
        sink Reporting
        month Month
        total Money
```

```screenplay
sink People for graphs

concept PersonId : Uuid

module Organization
  feature Chart
    slice StateView People
      graph Organization
        sink People
        node Person
          personId PersonId key
```

The line names the sink exactly as it is declared, and may sit anywhere among the body's directives and properties.

Nothing else in the language names a sink. Whatever builds or reads a read model or graph follows it:

- A projection or reducer writes to its read model's sink, and a graph projection writes to its graph's sink.
- A query reads from its read model's sink, and a graph query reads from its graph's sink.

### A property named `sink`

A read model has always been able to declare a property called `sink`, and it still can. A `sink <Name>` line in a read model is the directive only when `<Name>` is a sink the application declares, spelled exactly as declared. Otherwise it is the property it always was: `sink Customer` declares a property `sink` of type `Customer` when no sink is called `Customer`. Where the sink is declared does not matter; a sink declared in another file of the folder counts once the files are merged.

A line is always a property when it cannot be the directive: an escaped name (`@sink Reporting`), a collection (`sink Reporting[]`), an optional type or a modifier. Use `@sink <Type>` when you want a property whose type has the same name as a sink; the printer writes it that way too. A property whose type differs from a declared sink only in case, such as `sink reporting` beside `sink Reporting for readmodels`, keeps its meaning and warns (`PLAY0939`).

In a graph every `sink` line is the directive, since a graph body has no properties of its own, and naming a sink that is not declared is an error.

### Passive read models have no sink

A [`passive`](readmodels.md#passive-decision-state) read model is never materialized: it is replayed for command decisions. It has nowhere to be stored, so naming a sink on it is an error.

## How a deployment maps names to storage

The model says which sink each read model or graph belongs to; the deployment says what each sink is. The application host binds every declared sink name to a store of the right kind, the same way it supplies the [environment](environments.md) values a model needs, and binds the two default sinks to its default stores. Moving the reporting read models to another database changes the deployment, not the model.

A sink is **realization metadata**, not part of the executable semantic model (ESM). Adding, removing or changing a `sink` line leaves the ESM bytes and its revision unchanged. The compiler reports each `sink` with the information code `PLAY0270`, and a compilation exposes the choices beside the ESM:

| `SemanticCompilation` member | Type | Holds |
| --- | --- | --- |
| `Sinks` | `ImmutableArray<SemanticSink>` | Each declared sink's `Name` and `Kind` (`ReadModels` or `Graphs`), in declaration order. The defaults are never listed. |
| `ReadModelSinks` | `ImmutableDictionary<SemanticId, string>` | The sink name of every read model that names one, keyed by the read model's canonical identity. |
| `GraphSinks` | `ImmutableDictionary<string, string>` | The sink name of every graph that names one, keyed by the graph's name. |

Because the ESM revision does not change when a sink changes, a renderer must include these members in its hashed render input, or a changed sink would not cause a new render.

In the syntax tree, `ApplicationSyntax.Sinks` holds the declarations (`SinkSyntax` with `name` and `stores`), and `ReadModelSyntax.Sink` and `GraphSyntax.Sink` hold the chosen name. Syntax JSON omits all three when they are empty, so models without sinks serialize exactly as before. Older tools reject syntax JSON that carries them, because their reader refuses unknown members.

## Store read models in an external service

A sink can name an **external HTTP or gRPC service** as its storage. The external service is the storage: nothing is materialized in Chronicle, and the read model is stored in the shape the service expects. Before this, external services were read-only, because a [capture](captures.md) only polls them. A sink with an `external` block writes to one. The feature covers read models built by projections and reducers; graphs are refused (`PLAY1284`).

Declare the service with its protocol, the permission to write and its named operations, then name the service and the operations a sink uses:

```screenplay
service CustomersApi http
  allow writes
  operation PutCustomer    upsert PUT    /customers/{key}
    header X-Tenant "acme"
  operation DeleteCustomer remove DELETE /customers/{key}
  operation GetCustomer    read   GET    /customers/{key}
    body none

sink Customers for readmodels
  external CustomersApi
    upsert PutCustomer
    remove DeleteCustomer
    read   GetCustomer
    replay allowed
```

```screenplay
service Ledger grpc
  allow writes
  operation PutAccount    upsert ledger.Accounts/Put
    key  accountId
    body account
    idempotent
  operation DeleteAccount remove ledger.Accounts/Delete
    key accountId
    idempotent
  operation GetAccount    read   ledger.Accounts/Get
    key accountId

sink Accounts for readmodels
  external Ledger
    upsert PutAccount
    remove DeleteAccount
    read   GetAccount
    replay none
```

A read model then chooses the sink with `sink Customers`, like any other sink.

### The service

`service <Name> http|grpc` is declared once at the application root. Names are unique across the application, compared ignoring case (`PLAY1278`). Under it:

| Line | Meaning |
| --- | --- |
| `allow writes` | The per-service write permission. Without it no sink may write to the service (`PLAY1283`). |
| `managed identity scope "<scope>" [client "<id>"]` | Authorizes calls with the identity of the platform that runs Chronicle. Optional, once. No secret is stored. See [Managed identity](#managed-identity). |
| `operation <Name> upsert\|remove\|read <target>` | A named operation that plays one role. |

An HTTP target is a verb and a route relative to the service, with a `{key}` placeholder that the read model's key replaces: `PUT /customers/{key}`. An `upsert` is `PUT`, `POST` or `PATCH`, a `remove` is `DELETE` or `POST` and a `read` is `GET`. Under an HTTP operation, `header <Name> "<value>"` adds a header, and `body none` sends no body; every other operation sends the read model as its body.

Under an HTTP operation, a header value or a body property can also come from a stored secret instead of the model: `header <Name> secret "<name>"` and `body <property> secret "<name>"`. See [Stored secrets](#stored-secrets).

A gRPC target is a unary method, `package.Service/Method`. Under it, `key <field>` names the request field that carries the key, which every gRPC operation needs, `upsert` included (Chronicle requires a key field on every operation), and `body <field>` names the request field that carries the read model; without it the read model is the request message.

A write operation (`upsert` or `remove`) can also say whether repeating it leaves the same result, with an `idempotent` or `not idempotent` line. See [Idempotent operations and replay](#idempotent-operations-and-replay); a gRPC write operation must say.

### Managed identity

`managed identity scope "<scope>" [client "<id>"]` authorizes calls to the service, including the writes of a sink and the polls of a [capture](captures.md), with the identity of the platform Chronicle runs on, such as an Azure managed or workload identity. The deployment needs no secret for the service:

```screenplay
service CustomersApi http
  allow writes
  managed identity scope "api://customers/.default" client "6f1b7a52-3c19-4c8e-9d3a-0b6f2d1e8a47"
  operation PutCustomer upsert PUT /customers/{key}
```

`scope` is what a token is requested for. Leave out `client` for the system-assigned (or workload) identity; name it for a user-assigned identity. A service declares at most one, and an empty scope or client is an error (`PLAY1277`). The model only says which identity authorizes the service; Chronicle's operator approves scopes, identities and hosts in the kernel's options, and registration is refused for one that is not approved.

The language declares managed identity and nothing else about authorization. Basic, bearer and OAuth credentials, and the base address of the service, are not in the model: the deployment supplies them when it registers the service, as it does for any sink.

### Stored secrets

A credential an operation sends, such as an API key header, must not be in the model, in an event or in a read model. Name a **stored secret** instead. A stored secret is a value the application registers with Chronicle, which keeps it encrypted and never returns it; the model only holds its name:

```screenplay
service CustomersApi http
  allow writes
  operation PutCustomer upsert PUT /customers/{key}
    header X-Tenant "acme"
    header X-Api-Key secret "customers-api-key"
    body signature secret "customer-{key}-signature"
```

| Line | Meaning |
| --- | --- |
| `header <Name> secret "<name>"` | The header's value is the stored secret. |
| `body <property> secret "<name>"` | The request body gets an extra property whose value is the stored secret. Not with `body none`. |

A secret name holds letters, digits and `.`, `_`, `-`, `/` (an empty or malformed name is `PLAY1294`). `{key}` in the name stands for the key of the instance being written, so one declaration names one secret per instance (`customer-{key}-signature`); it may appear once, and no other placeholder is allowed (`PLAY1295`). gRPC operations carry no headers or body secrets in the language.

The compiler cannot know which secrets are registered. It lists every name an operation uses among the [environment keys](environments.md#stored-secrets) the model needs (`storedSecrets.<name>`, marked as a secret), so an operator can provision them before the model runs. The semantic compilation carries them as `SecretHeaders` and `BodySecrets` on the operation, never a value.

### Environment values are retired

Chronicle used to read a request value from its own server's environment, written `{env:NAME}`. That form is retired: a database-like server should not be started with application secrets in its environment, and one value for every instance cannot carry a secret that differs per resource. A model that still writes `{env:NAME}` in a header value or a route is an error, not a parse failure (`PLAY1293`), and the message says what to do:

| Was | Use |
| --- | --- |
| `header X-Api-Key "{env:LEDGER_KEY}"` for a credential | `header X-Api-Key secret "ledger-api-key"` and register the secret with Chronicle |
| `header X-Region "{env:REGION}"` for a plain setting | A fixed value in the model: `header X-Region "eu"` |
| A per-resource secret | `secret "ledger-{key}-key"`, one secret per instance |

The form was only usable for two days after the release that introduced it, so the language removes it without a deprecation period. Syntax JSON is unaffected: a header is a name and a literal value, and the retired form was only ever text inside that value. See [decision 0224](../../decisions/0224-service-secrets-managed-identity-and-capture-paging.md).

### The sink

`external <Service>` names the service and holds the operations the sink uses, each declared on that service with the matching role:

| Line | Meaning |
| --- | --- |
| `upsert <Operation>` | Writes the current state of one read model instance. Required. |
| `remove <Operation>` | Removes one instance. Without it, a projection that removes instances of the read model is refused (`PLAY1286`). |
| `read <Operation>` | Reads one instance back. Required: the service is the only copy of the state, so a stateful read model or reducer reads its previous state through it, and the computed state is compared with what was read before anything is written. |
| `replay allowed\|none` | What replaying the observer does. Optional: when it is left out, it derives from the operations (see below). |

`replay allowed` sends the writes again with the same idempotency keys. `replay none` makes the observer non-replayable, for projections and reducers alike, because the external service is the only copy of the state.

### Idempotent operations and replay

Replaying a read model into an external service is only safe when repeating a write leaves the same result. That is a property of the **operation**, not of the sink, so it is declared on each write operation. Three terms are easy to confuse:

| Term | Meaning |
| --- | --- |
| **Idempotent operation** | An operation whose repetition leaves the same result. It is your statement about the operation: `idempotent` or `not idempotent`. |
| **Idempotency key** | The mechanism. Every write carries a stable key (an `Idempotency-Key` header for HTTP, metadata for gRPC) a service can use to ignore a repeat. Writing `idempotent` says the service honors the key, or that the write is naturally repeatable. |
| **Replay policy** | `replay allowed\|none` on the sink. It only narrows what the operations allow; it can never widen it. |

```screenplay
service CustomersApi http
  allow writes
  operation CreateCustomer upsert POST /customers/{key}
    idempotent
  operation DeleteCustomer remove DELETE /customers/{key}
  operation GetCustomer    read   GET    /customers/{key}
```

The `idempotent` and `not idempotent` lines go under the `operation` line, after the headers and fields. A `read` operation is inherently safe and says nothing; the line on a read is `PLAY1277`.

**Effective idempotency.** The operation is idempotent as stated. When an HTTP operation says nothing, its verb decides, as in RFC 9110: `GET`, `PUT` and `DELETE` are idempotent, `POST` and `PATCH` are not. A gRPC operation has no verb, so **a gRPC `upsert` or `remove` must say** (`PLAY1290`); an unstated gRPC operation is treated as not idempotent.

**What replay does with it.**

| Sink says | Write operations the sink uses | Result |
| --- | --- | --- |
| `replay none` | any | Accepted. The observer is not replayable. |
| `replay allowed` | all effectively idempotent | Accepted. |
| `replay allowed` | one is not | Error `PLAY1291`, naming the operation. Mark it `idempotent` if the service honors the key, or say `replay none`. |
| nothing | all effectively idempotent | Replay is derived as allowed. |
| nothing | one is not | Replay is derived as none, and the compiler reports `PLAY1292` (information). |

The compilation shows both sides: each operation carries what it states and whether it is effectively idempotent, and each external sink carries the effective replay beside the replay it stated.

**Migrating an existing model.** The statement is optional for HTTP, so an HTTP model keeps compiling unchanged, with two exceptions that were always wrong in substance: a sink that says `replay allowed` over a `POST` or `PATCH` write is now an error (`PLAY1291`), and a sink that left out `replay`, which used to be an error, is now accepted. A gRPC model gains one error per write operation: add `idempotent` or `not idempotent` under each `upsert` and `remove` of every `service ... grpc` declaration (`PLAY1290`). Syntax JSON written before this change still reads, and an operation that does not say writes no `idempotency` member, so its bytes do not change.

### What the platform does for you

- **Idempotency.** Every call carries a stable idempotency key and the correlation id.
- **No echoes.** The computed state is compared with the state read back, on the read model's properties only, and written only when they differ. A change that returns through a capture ends there. When a capture polls a service a sink also writes, the compiler reports `PLAY1287`, and a causation chain that repeats the same service and key parks the partition.
- **No compliance data.** A read model with a property typed with a `pii` or `secret` concept is refused (`PLAY1285`), and the deployment's destination policy applies to writes.

### In the model

The service and the `external` block are realization metadata like the rest of a sink: the ESM bytes and revision do not change, the compiler reports each service with `PLAY0270` and a compilation carries them beside the ESM:

| `SemanticCompilation` member | Type | Holds |
| --- | --- | --- |
| `ExternalServices` | `ImmutableArray<SemanticExternalService>` | Each service's `Name`, `Protocol`, `AllowsWrites` and `ManagedIdentity` (`Scope`, `ClientId`, or `null`) and `Operations` (`Name`, `Role`, `Method`, `Route`, `Headers`, `SecretHeaders`, `BodySecrets`, `SendsBody`, `KeyField`, `BodyField`, `Idempotency`, `IsIdempotent`), in declaration order. `Headers` holds literal values only; `SecretHeaders` and `BodySecrets` map a header or property name to the name of its stored secret. |
| `Sinks` | `ImmutableArray<SemanticSink>` | A sink that names a service carries `External` with `Service`, `Upsert`, `Remove`, `Read`, the effective `Replay` (`Allowed` or `None`) and the `StatedReplay` the sink wrote, or `null` when it left replay to be derived. |

A renderer includes them in its hashed render input. In the syntax tree, `ApplicationSyntax.Services` holds the `ServiceSyntax` declarations and `SinkSyntax.External` the `ExternalSinkSyntax` block; syntax JSON omits both when empty, and omits `managedIdentity`, `bodySecrets` and a header's `secret` while they hold nothing, so syntax that predates them keeps its bytes. The design is [decision 0222](../../decisions/0222-external-services-as-sinks.md); idempotency is [decision 0223](../../decisions/0223-external-service-operation-idempotency.md).

## Stores and event models

A sink places read models and graphs; it never holds events. A Screenplay application is one event store and one event model. A separate document store is a named sink. A separate event store or event model is a separate application, reached through [public events](events.md) declared `from "<store>"`. There is no store declaration, and appending to two event stores from one command cannot be expressed. See [decision 0212](../../decisions/0212-backend-store-scope-is-the-application-boundary.md).

## Rename a sink

Renaming a sink with `propose-rename` renames its declaration and every `sink` line that names it, in every file of the model, including read models in other files than the declaration. A `sink <Type>` line that names no declared sink is a property and is left alone. `find-references` finds the same lines. A new name that matches another sink ignoring case is refused.

## Diagnostics

| Code | Severity | Meaning |
| --- | --- | --- |
| `PLAY0931` | Error | A sink declaration or a graph's `sink` line is malformed, or a declaration has lines under it. |
| `PLAY0932` | Error | Two sinks share a name, compared ignoring case. |
| `PLAY0933` | Error | A graph names a sink that is not declared. A read model's line naming no declared sink is a property. |
| `PLAY0934` | Error | A read model names a `for graphs` sink, or a graph names a `for readmodels` sink. |
| `PLAY0935` | Error | A `passive` read model names a sink. |
| `PLAY0936` | Error | A read model or graph names two different sinks. |
| `PLAY0937` | Warning | A read model or graph repeats the same `sink` line. |
| `PLAY0938` | Warning | No read model or graph names a declared sink. |
| `PLAY0939` | Warning | A read model's property `sink` has a type that differs only in case from a declared sink. |

External services add `PLAY1277` to `PLAY1288` and `PLAY1290` to `PLAY1292`, listed in the [diagnostics catalogue](diagnostics.md#external-services). Both the C# and the TypeScript compiler report all of them. See the [diagnostics catalogue](diagnostics.md#sinks).
