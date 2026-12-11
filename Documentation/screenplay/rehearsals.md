---
title: "Rehearsals"
description: "Declare rehearsals in a Screenplay model: stages inside the production deployment with their own configuration, data and availability preset."
---

# Rehearsals

A solution needs one deployment: production. Parts of it are turned on and off with [availability](availability.md). Some work still needs a separate stage to try things out: an integration against a partner's test system with a different address or secret, data that must not mix with real data, or a set of parts switched on together to try them.

A **rehearsal** is that stage inside the production deployment. The application declares it, an authorized caller selects it per request, and a request that selects none runs in production. A rehearsal has three facets:

| Facet | What it means |
| --- | --- |
| Configuration | System settings can have a value in the rehearsal; a setting without one uses the production value. |
| Availability | A preset applied on top of the production defaults: the audiences the rehearsal grants and the parts it suspends. |
| Data | An isolated event store, with read models overlaying production's. The runtime provides it; the model does not describe it. |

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

- `rehearsal <Name>` is a top-level declaration. Its body is optional and holds a `description`, any number of `grants <Audience>` lines and any number of `suspends <PartPath>` lines.
- **The name** starts with a letter, followed by up to 31 letters, digits or hyphens. The runtime selects a rehearsal by this name and uses it, lowercased, in the names of the rehearsal's databases, so it is held to that shape (`PLAY1214`). Names compare ignoring case, so `Staging` and `staging` are the same rehearsal (`PLAY1216`).
- **Production is not a rehearsal.** It is what runs when no rehearsal is selected, so `Production` and `Main` cannot be declared in any casing (`PLAY1215`).
- **`grants <Audience>`** names a declared [audience](availability.md) (`PLAY1217`). Every caller in the rehearsal holds it.
- **`suspends <PartPath>`** names a module, a feature or a slice from the module down, separated by `/`: `Payments`, `Payments/Settlement` or `Payments/Settlement/SettleInvoice`, with nested features in between (`PLAY1218`). The part, and everything beneath it, is not there in the rehearsal.
- The description is shown to the people who switch to the rehearsal.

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

The reference evaluator applies a preset with `SemanticRehearsals.Apply`, which adds the rehearsal's audiences and suspended parts to a `SemanticAvailabilityState`. Specifications run with everything available, as they do for audiences, so there is no `given rehearsal` form.

## Who does what at runtime

| Piece | Owns |
| --- | --- |
| Arc | Registers the declared rehearsals with their presets, resolves the rehearsal of each request and binds rehearsal-scoped configuration |
| AuthProxy | Lets an authorized person select a rehearsal and forwards it to Arc |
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

## See also

- [Audiences and availability](availability.md)
- [Environments](environments.md) for the configuration keys
- [Systems and abilities](systems.md) for system settings
- [Grammar](grammar.md) for the productions
