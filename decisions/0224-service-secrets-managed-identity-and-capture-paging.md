---
id: 0224
title: External services name stored secrets and a managed identity, retire environment values, and captures follow pages
status: proposed
stage: none
class: contract
reversibility: costly
applies-to:
  - Documentation/screenplay/sinks.md
  - Documentation/screenplay/captures.md
---

# 0224. External services name stored secrets and a managed identity, retire environment values, and captures follow pages

## Context

[0222](0222-external-services-as-sinks.md) and [0223](0223-external-service-operation-idempotency.md) let a sink store a read model in an external service. The follow-up to epic Cratis/Chronicle#7371 (Cratis/Chronicle#7429) treats Chronicle like a database server: secrets are owned by the client, sent to the server and stored encrypted there, and the server's own environment is not a place for application secrets. The kernel changes in parallel (not a major release, wire additive); this is the Screenplay side.

## Decision

1. **`{env:NAME}` is retired.** Chronicle 19.281 read a request value from the server process environment. The kernel now refuses it, so the language reports it as an error (`PLAY1293`) naming the replacements, instead of a parse failure: the model still parses, so every other diagnostic stays reliable. A header value or a route holding `{env:NAME}` is the only place the form could be written. It was available for two days, so there is no deprecation period. There is no automatic rewrite: the right replacement (a fixed value or a stored secret) is a decision about the value.
2. **Stored secrets.** An HTTP operation says `header <Name> secret "<name>"` or `body <property> secret "<name>"`. The model holds a name, never a value; the semantic compilation carries `SecretHeaders` and `BodySecrets`. `{key}` once in the name makes one secret per instance. Names and placeholders are checked (`PLAY1294`, `PLAY1295`). The compiler cannot know which secrets exist, so `EnvironmentRequirements` lists each name as `storedSecrets.<name>`, a secret key, the way authentication and onboarding list theirs.
3. **Managed identity.** A service says `managed identity scope "<scope>" [client "<id>"]`: calls are authorized with the identity of the platform Chronicle runs on, and no secret is stored. This is the only authorization the language declares for a service; credentials for basic, bearer and OAuth, and the service's base address, stay with the deployment that registers the service.
4. **Capture paging.** A `source api` capture over an HTTP service can say `response <path>`, `paging url <path> | token <path> as <parameter> | link` and `pages <n>`. They are source settings kept verbatim in the syntax tree, validated by the compiler (`PLAY1296` to `PLAY1300`), and not part of the executable model.
5. **Nothing leaves the model.** All of this is realization metadata like the rest of 0222: ESM bytes and revision do not change, and syntax JSON writes the new members only when they are used, so earlier syntax keeps its bytes.

## Consequences

- A model that wrote `{env:NAME}` must choose a fixed value or a stored secret; the diagnostic says so.
- Operators provision the stored secrets a model lists before it runs; the environment requirements list their names, and Chronicle can check declared references when a service or read model is registered.
- Stage and Studio render and import secrets, managed identity and capture paging; Chronicle clients map them.
