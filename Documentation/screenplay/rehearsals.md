---
title: "Rehearsals"
description: "Declare rehearsals in a Screenplay model: stages inside the production deployment with their own configuration, data and availability preset, and who may select them."
---

# Rehearsals

A solution needs one deployment: production. Parts of it are turned on and off with [availability](availability.md). Some work still needs a separate stage to try things out: an integration against a partner's test system with a different address or secret, data that must not mix with real data, or a set of parts switched on together to try them.

A **rehearsal** is that stage inside the production deployment. The application declares it, an authorized caller selects it per request, and a request that selects none runs in production. A rehearsal has three facets:

| Facet | What it means |
| --- | --- |
| Configuration | System settings can have a value in the rehearsal; a setting without one uses the production value. |
| Availability | A preset applied on top of the production defaults: the audiences the rehearsal grants and the parts it suspends. |
| Data | An isolated event store, with read models overlaying production's. The runtime provides it; the model does not describe it. |
| Access | Who may select the rehearsal, and who may override availability while in it. |

## Declare a rehearsal

```screenplay
audience Preview
  description "Tenants taking part in the preview"

rehearsal Staging
  description "Against partners' test systems"
  grants Preview
  suspends Payments/Settlement

rehearsal Load-Test
```

- `rehearsal <Name>` is a top-level declaration. Its body is optional and holds a `description`, the [access](#who-may-use-a-rehearsal) lines `available`, `authorize` and `overrides`, any number of `grants <Audience>` lines and any number of `suspends <PartPath>` lines.
- **The name** starts with a letter, followed by up to 31 letters, digits or hyphens. The runtime selects a rehearsal by this name and uses it, lowercased, in the names of the rehearsal's databases, so it is held to that shape (`PLAY1214`). Names compare ignoring case, so `Staging` and `staging` are the same rehearsal (`PLAY1216`).
- **Production is not a rehearsal.** It is what runs when no rehearsal is selected, so `Production` and `Main` cannot be declared in any casing (`PLAY1215`).
- **`grants <Audience>`** names a declared [audience](availability.md) (`PLAY1217`). Every caller in the rehearsal holds it.
- **`suspends <PartPath>`** names a module, a feature or a slice from the module down, separated by `/`: `Payments`, `Payments/Settlement` or `Payments/Settlement/SettleInvoice`, with nested features in between (`PLAY1218`). The part, and everything beneath it, is not there in the rehearsal.
- The description is shown to the people who switch to the rehearsal.
- Renaming a rehearsal, with F2 in the editor or `propose-rename`, renames its declaration and every `setting … in <Rehearsal>` line together, even when a reference uses different casing, such as `load-test` for `Load-Test`.

## Who may use a rehearsal

Selecting a rehearsal is gated two ways, like a command or a query: availability first - is it there for you - then authorization - are you allowed.

```screenplay
audience Preview
  description "Tenants taking part in the preview"

audience Rehearsers
  description "May work in rehearsals"

audience Testers
  description "May try parts on and off in a rehearsal"

policy RehearsalUsers
  require role "Tester" or role "Developer"

rehearsal Staging
  description "Trying changes against live data"
  available for Rehearsers
  authorize RehearsalUsers
  overrides narrow for Testers
    authorize RehearsalUsers
  grants Preview
  suspends Payments/Settlement
```

- **`available for|when|with ...`** is written exactly like an [availability gate](availability.md) on a module or slice: audiences combined with `and`, `or`, `not` and parentheses, a condition over `$context`, or named availabilities. Several lines all have to hold. The gates are decided against the caller's production grants - tenant, user and system, including named systems - never against the rehearsal's own preset or audiences granted for the rehearsal only, so a rehearsal cannot make itself available.
- **`authorize <Policy>`** names one declared [policy](policies.md) (`PLAY1221`). Selecting a rehearsal or overriding its availability has no command or query, so the policy decides from the caller alone. A policy with inputs or `reads` is refused (`PLAY1222`), as is a condition that uses `matches subject`, matches a command or query property, or compares recorded state (`PLAY1259`). Wrapping such a condition in `not`, `and` or `or` does not make it valid. A claim matched against literal text is allowed.
- **Both are optional.** With only one of them, that one decides; `available` alone still requires an authenticated caller. With neither, nobody may select the rehearsal outside Development, which the compiler reports as information (`PLAY1223`).
- **`overrides narrow|widen for <Audiences>`** says who may override availability per request while in the rehearsal: callers holding the audiences, written with the `available for` grammar, and satisfying the `authorize <Policy>` nested under it when there is one. `narrow` lets them switch parts and audiences off only; `widen` lets them switch them on and off. Suspensions are never overridable. Without `overrides` nobody may override availability in the rehearsal outside Development, and production always runs as declared.

A caller who is refused is told which gate refused: *not available* - an operator can grant the audiences the rehearsal is available for - or *forbidden* - the application decides who satisfies its policy. The application also has to allow switching at all, and an operator can lock switching; those refusals come from the runtime, not the model.

## A fourth grant level

Availability is decided from the audiences the caller holds and the parts an operator suspended. Audiences are granted to a tenant, a user and the system caller, and `$context.audiences` is their union. A rehearsal is a fourth level next to them: a request in a rehearsal holds the rehearsal's audiences as well, and the parts the rehearsal suspends are suspended for it.

The preset is applied on top of production. It never removes a grant and never resumes a part: the order is the gates and real grants, then the rehearsal's preset, then any per-request overrides a developer is allowed to make. An operator can also grant an audience or suspend a part for one rehearsal only, on top of the preset the model declares.

## Settings in a rehearsal

```screenplay
rehearsal Staging

secret PartnerKey

secret PartnerSandboxKey

system PartnerApi
  setting baseUrl = "https://api.partner.com"
  setting baseUrl in Staging = "https://sandbox.partner.com"
  setting apiKey from secret PartnerKey
  setting apiKey in Staging from secret PartnerSandboxKey
```

`setting <name> in <Rehearsal> = <literal>` and `setting <name> in <Rehearsal> from secret <Name>` give a setting the value it has in one rehearsal. A rehearsal without its own value uses the production value. Configuration can supply one under `rehearsals.<Rehearsal>.systems.<System>.<setting>`; see [environments](environments.md#settings-in-a-rehearsal) for the keys `screenplay environment` lists.

## In the executable model

Rehearsals are carried by [ESM v74](esm/esm-v74.schema.json) as `application.rehearsals`: one object per rehearsal, ordered by name, with `name`, an optional `description`, `grants` (audience names) and `suspends` (part paths), both in declaration order. A model without rehearsals keeps its earlier version and bytes. The values a rehearsal gives system settings are realization metadata, like every other setting, and never change the executable model.

Access is carried by [ESM v77](esm/esm-v77.schema.json) on the rehearsal (`SemanticRehearsal.Availability`, `Policy` and `Overrides` with its `Permission`, `Availability` and `Policy`): `available` holds the gates in the same shape as a module's, `policy` the policy name and `overrides` an object with `permission` (`narrow` or `widen`), `available` and an optional `policy`. A model whose rehearsals declare no access keeps ESM v74. See [decision 0198](https://github.com/Cratis/Screenplay/blob/main/decisions/0198-rehearsal-access.md).

The reference evaluator applies a preset with `SemanticRehearsals.Apply`, which adds the rehearsal's audiences and suspended parts to a `SemanticAvailabilityState`. `SemanticRehearsals.Access` decides whether a caller may select a rehearsal from the caller's production state, whether the caller is authenticated and whether it satisfies a named policy, and answers `Selectable`, `NotAvailable` or `Forbidden`. `SemanticRehearsals.OverridePermission` answers the permission a caller has in a rehearsal, if any. A gate that cannot be decided, such as a condition over the request context the evaluator does not hold, never opens. Specifications run with everything available, as they do for audiences, so there is no `given rehearsal` form.

## Who does what at runtime

| Piece | Owns |
| --- | --- |
| Arc | Registers the declared rehearsals with their presets and access, resolves the rehearsal of each request, refuses a selection as `not-available` or `forbidden`, and binds rehearsal-scoped configuration |
| AuthProxy | Lets an authorized person select a rehearsal, passes Arc's refusal through and forwards the selection to Arc |
| Chronicle | Keeps the rehearsal's events and read models apart from production's |
| Stage | Renders the declared rehearsals into the generated application |

## Diagnostics

| Code | Meaning |
| --- | --- |
| `PLAY1213` | A malformed `rehearsal` declaration |
| `PLAY1214` | A rehearsal name that is not a letter followed by up to 31 letters, digits or hyphens |
| `PLAY1215` | A rehearsal named `Production` or `Main` |
| `PLAY1216` | A rehearsal declared more than once |
| `PLAY1217` | A `grants` line that names an audience that is not declared |
| `PLAY1218` | A `suspends` line that names no module, feature or slice |
| `PLAY1219` | A `setting ... in <Rehearsal>` that names a rehearsal that is not declared |
| `PLAY1221` | An `authorize` on a rehearsal or its overrides that names a policy that is not declared |
| `PLAY1222` | An `authorize` on a rehearsal that names a policy with inputs or reads |
| `PLAY1223` | A rehearsal with neither `available` nor `authorize`, which nobody may select outside Development (information) |
| `PLAY1259` | A rehearsal or override policy with a condition that needs a subject, command or query data, or recorded state |

## See also

- [Audiences and availability](availability.md)
- [Policies](policies.md)
- [Environments](environments.md) for the configuration keys
- [Systems and abilities](systems.md) for system settings
- [Grammar](grammar.md) for the productions
