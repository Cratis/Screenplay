---
title: "Screenplay authorization policies"
description: "Define who may run Screenplay commands and queries with named policies, combine scope gates, and distinguish portable conditions from custom logic."
---

# Policies

Screenplay policies define who may run a command or query by checking the caller's authentication, roles, claims or custom logic. Define a policy once and attach it with `authorize` where access must be checked. Signing in identifies the caller; it does not by itself satisfy a role or claim requirement.

Start with the operation's access rule, then put shared gates on its module or feature. Every enclosing gate must also pass, so a local policy cannot widen access granted by an ancestor. The reference evaluator runs portable conditions; an application host must enforce authorization in the running application and supply the caller's identity.

## Syntax

```screenplay
policy <Name>
  require <condition>
```

Write one `require` line. Its `<condition>` can be `authenticated`, `anonymous`, `role "<role>"` (a role the application can [declare](roles.md)), `group "<group>"` (a [group](groups.md) the caller belongs to), `claim "<claim>" matches <subject|"value"|expression>`, `not <condition>`, or a combination such as `role "<role>" or (role "<role>" and claim "<claim>" matches "<value>")`. Continue a condition at deeper indentation rather than starting another `require` line; a second line reports `PLAY0441`.

Alternatively, implement the policy in an inline block:

````screenplay
policy <Name>
  ```csharp
    <C# returning bool>
    ```
````

Instead of the inline `csharp` block, a policy can name its implementation with `file <path>`.

A policy may have a `require` condition or one implementation (`file` or inline code), never both. Mixing `require` with an implementation reports `PLAY0440`.

A policy also accepts one quoted or fenced-text `description` body line, printed before its implementation. This is report-only authoring metadata (`PLAY0270`): a description-only policy still needs `require`, a file or code. Markdown `documentation` is not supported here.

## Condition limits

Conditions support at most 128 nested parentheses or unary `not` operators and a
constructed expression depth of 128 (a leaf has depth 1). Grouping counts toward
nesting, not tree depth. Flat `and`/`or` chains are left-associative and count
toward tree depth too. Each condition or `authorize` requirement gets its own
budget, including policy `require` lines and ordinary conditions. The same tree
depth limit applies to the combined gate when several `authorize` lines appear
on one construct or gates are merged across a folder's files. Each added gate
joins the existing tree with `and` and counts toward its depth.

Exceeding either limit reports `PLAY0861` at the owning condition or requirement
and refuses that condition. Simplify it or split the requirement into named
policies. Parentheses inside quoted values do not count toward nesting.

## Policies that decide from recorded state

A policy can also decide from state the application has recorded, such as the plan of the asset a command acts on, or the author recorded on an entity. It declares the read models it consults with `reads`, the same line commands use, and compares what they hold in `require`:

```screenplay
policy DataQualityEnabled
  reads AssetPlan as plan by assetId
  require authenticated and plan.dataQuality == true

policy IsAuthor
  reads ArticleView as article by slug
  require article.author == $identity.id
```

- `reads <Model> [as <alias>] [by <property>]`: `by` names a property of the command or query being authorized, resolved the same way `claim "x" matches invoice.department` resolves its path.
- A state condition is the shared condition operand (`<path> <operator> <value>`) used by `produces when` and `validate require`. The path starts at a read alias, a property of the artifact being authorized or `$identity`. It combines with `authenticated`, `role`, `claim`, `not`, `and` and `or`.
- A read that finds nothing denies. A policy never allows because state is missing.
- A model that declares one selects ESM v44. The reference evaluator reads the given read-model state through `reads`: an absent instance denies, so a specification says "given this asset's plan and this caller, the command is refused" with a `given` read model and a `then` rejection of kind `Unauthorized`. The runtime meaning stays with Arc and Chronicle ([decision 0151](https://github.com/Cratis/Screenplay/blob/main/decisions/0151-policies-that-decide-from-recorded-state.md)).
- The executable model admits a read property compared with a constant of its scalar type (text, enumeration, number, boolean). It also admits a required text property compared with [`$identity.id` or `$identity.userName`](#comparing-with-who-is-asking). Comparing with any other `$identity` value or a property of the authorized artifact parses and prints, and reports `PLAY0268` when bound; a policy input is filled from an artifact property, not from the caller.
- A policy can declare typed inputs and a command or query can map them, so the policy does not depend on how an artifact spells its key ([decision 0153](https://github.com/Cratis/Screenplay/blob/main/decisions/0153-policy-inputs-esm-v46.md), ESM v46):

```screenplay
policy PlanGrants
  asset AssetId
  reads AssetPlan as plan by asset
  require plan.dataQuality == true

module Fleet
  feature Tokens
    slice StateChange RequestToken
      command RequestToken
        vesselId AssetId identifier
        authorize PlanGrants
          asset = vesselId
```

  An input that is not mapped is filled from the artifact property of the same name. A mapping block belongs to a single `authorize <Policy>` line. `asset AssetId from $context.asset` parses and prints but is refused when bound until a trusted context supplies it.
- `contains` tests a required text collection for an element, or a required text property for a substring; `starts with` tests a text prefix. Both compare against a text constant, are ordinal and case-sensitive, and select ESM v45 ([decision 0152](https://github.com/Cratis/Screenplay/blob/main/decisions/0152-text-and-membership-conditions-esm-v45.md)). An absent value never matches.

```screenplay
policy DataQualityEnabled
  reads AssetPlan as plan by assetId
  require plan.features contains "DataQuality"
```

- Existing models are unchanged: a policy without `reads` serializes exactly as before.

## Narrowing the rows of a list

`authorize` admits or refuses the whole call. A list that shows each caller only the rows recorded state allows declares `narrow` instead:

```screenplay
policy VesselOnThePlan
  reads VesselPlan as plan by vesselId
  require plan.enabled == true

module Fleet
  feature Vessels
    slice StateView VesselList
      readmodel Vessel
        vesselId String key
        name String
      readmodel VesselPlan
        vesselId String key
        enabled Bool
      event VesselNamed
        name String
      event VesselPlanSet
        enabled Bool
      projection BuildVessel => Vessel
        from VesselNamed
          vesselId = $eventSourceId
          name = name
      projection BuildVesselPlan => VesselPlan
        from VesselPlanSet
          vesselId = $eventSourceId
          enabled = enabled
      query VesselsOnThePlan => Vessel[]
        narrow VesselOnThePlan
```

The policy is evaluated once per row, with the row's own properties as the artifact, so `by vesselId` takes its key from the row's `vesselId`. A row the policy denies is dropped, never refused, and a row with no recorded plan is dropped too. A specification states the surviving rows with `result`; a query with no `result` states that none survive. `authorize` still refuses the whole call and composes with `narrow`.

Only a collection result can be narrowed. A policy with an opaque predicate cannot narrow, and a read keyed by a policy input rather than a property of the row is refused at binding. A query declares one `narrow`; combine conditions in the policy. A model that declares `narrow` uses ESM v47 ([decision 0154](https://github.com/Cratis/Screenplay/blob/main/decisions/0154-narrow-the-rows-of-a-list-query-by-a-policy-esm-v47.md)).

## Comparing with who is asking

A state condition can compare a recorded property with the caller's identifier, so a policy can say "only the author may edit":

```screenplay
policy IsAuthor
  reads Article as article by slug
  require authenticated and article.author == $identity.id

module Publishing
  feature Articles
    slice StateChange EditArticle
      event ArticleEdited
        title String
      command EditArticle
        slug String identifier
        title String
        authorize IsAuthor
        produces ArticleEdited
          for slug
          title = title
      specification TheAuthorMayEdit
        given readmodel Article
          slug = "intro"
          author = "alice"
        given caller
          authenticated
          id "alice"
        when EditArticle
          slug = "intro"
          title = "Hello"
        then ArticleEdited
          title = "Hello"
    slice StateView Articles
      readmodel Article
        slug String key
        author String
      event ArticleWritten
        author String
      projection BuildArticle => Article
        from ArticleWritten
          slug = $eventSourceId
          author = author
```

The property must be a required text value and the operator `==` or `!=`. A caller fixture names its identifier with `id "alice"`. If the caller has no identifier, a policy that reads it stays closed. This applies to both operators, even under `not` or when another branch of the policy uses `or`. Other caller details and artifact operands are still refused. A model that uses `$identity.id` this way is ESM v49 ([decision 0157](https://github.com/Cratis/Screenplay/blob/main/decisions/0157-caller-identifier-in-policy-state-conditions-esm-v49.md)).

When the recorded value is a user name, compare it with `$identity.userName` instead:

```screenplay
policy HeldByCaller
  reads Item as row by itemId
  require authenticated and row.holder == $identity.userName

module Lending
  feature Items
    slice StateView Lent
      readmodel Item
        itemId String key
        holder String
      event ItemLent
        holder String
      projection BuildItem => Item
        from ItemLent
          itemId = $eventSourceId
          holder = holder
      query MyItems => Item[]
        narrow HeldByCaller
      specification OnlyHeldItemsAreListed
        given readmodel Item
          itemId = "drill"
          holder = "alice"
        given readmodel Item
          itemId = "saw"
          holder = "bob"
        given caller
          authenticated
          userName "alice"
        then query MyItems
          result
            itemId = "drill"
            holder = "alice"
```

The same limits apply, and the comparison is case-sensitive. A caller fixture names its user name with `userName "alice"`. If the caller has no user name, or an empty one, a policy that reads it stays closed. The identifier never stands in for a missing user name, or the other way around: a policy needs only the values it reads, and one that reads both needs both. A model that uses `$identity.userName` this way is ESM v87 ([decision 0218](https://github.com/Cratis/Screenplay/blob/main/decisions/0218-caller-user-name-in-policy-state-conditions-esm-v87.md)).

## Authorization scopes

Declare `authorize <policy expression>` directly in a module or feature body, or on a command or query. Each gate can use policy names joined by `and` and `or`, with parentheses for grouping. Names written next to one another mean `and`. Every gate along the path to a command or query must pass: its own gate **and** every enclosing feature's gate (including nested features) **and** the module's gate. This is the same AND rule used for several policies on one construct. An `or` inside a gate does not bypass any enclosing gate.

```screenplay
policy HasPortalAccess
  require authenticated

policy CanManageOrders
  require role "OrderManager"

policy IsRegionalManager
  require role "RegionalManager"

module Portal
  authorize HasPortalAccess
  feature Orders
    authorize CanManageOrders or IsRegionalManager
    feature Returns
      slice StateChange ReturnOrder
        command RequestReturn
          authorize CanManageOrders
```

`RequestReturn` requires `HasPortalAccess` **and** (`CanManageOrders` **or** `IsRegionalManager`) **and** `CanManageOrders`. A feature without its own gate still inherits its ancestors' gates. When a folder declares the same module or feature gate in different files, distinct gates accumulate with AND; identical repeated gates are reported and kept once. Repeated `authorize` lines on a command or query combine with AND in authored order; printing writes them as one `authorize A and B` line. The printer keeps a gate where it was declared rather than copying inherited gates onto each command or query.

The source compiler resolves policy names at all four positions and warns about unknown names. Portable conditions bind to the executable semantic model (ESM) and run in the reference evaluator. A custom implementation binds as an opaque ESM v3 policy predicate: the model references the body, but the reference evaluator does not interpret its code. A target provider must execute it.

## Conditions

| Condition | Meaning |
| --- | --- |
| `authenticated` | The caller must be authenticated. |
| `anonymous` | Every caller passes, with or without an identity. Stands alone; see [Public commands and queries](#public-commands-and-queries). |
| `not <condition>` | The operand must be false; parentheses can group its operand. |
| `role "<role>"` | The caller must have the role. Once the application [declares roles](roles.md), a role that is not declared and is not written `prefix:name` reports `PLAY1227`. |
| `group "<group>"` | The caller must have a `groups` claim with the exact name. A [group](groups.md) that is not declared and is not written `prefix:name` reports `PLAY1236`. |
| `claim "<claim>" matches subject` | The claim must match the command's identifier or a keyed query's argument. |
| `claim "<claim>" matches "<value>"` | The claim must equal that literal value. |
| `claim "<claim>" matches <expression>` | The claim must equal the value the expression resolves to. |
| `<path> <operator> <value>` | Recorded state, a property of the artifact or `$identity` compared with a value. Needs `reads` for state paths; see [Policies that decide from recorded state](#policies-that-decide-from-recorded-state). |

Quote a literal target such as `"Finance"`. Leave a path such as `invoice.department`, or a `$`-rooted expression such as `$context.tenant`, unquoted so it names where to read the comparison value. These forms remain distinct in the syntax tree. `$`-rooted expressions are authoring syntax but do not bind to the portable ESM v1 profile described below.

Conditions combine with `or` and `and`, and parentheses group them. A condition may continue on the next line at deeper indentation.

`not` binds tighter than `and`, which binds tighter than `or`; `and` and `or` are left associative - the rule a general purpose language follows, so `a or b and c` means `a or (b and c)` and `a or b or c` means `(a or b) or c`. Parentheses override that. This is the one condition grammar the language has: a `produces when` condition combines by exactly the same rules, over comparisons instead of roles and claims.

Printing writes the parentheses back wherever the grouping is not the one those rules produce, so a printed policy always compiles to the condition it came from. It also writes them where mixing `or` and `and` would otherwise leave a reader to work the precedence out - the text says which grouping it means rather than assuming you know.

To allow signed-in people but exclude service identities, negate their role and claim match:

```screenplay
policy PersonOnly
  require authenticated and not role "Service" and not claim "actorKind" matches "service"
```

A caller with either the `Service` role or an `actorKind` value of `service` is denied. A missing claim has no match, so its negation is true. `not role "Service"` alone does **not** require authentication; keep `authenticated` when you need a signed-in caller. `not (role "Service" or claim "actorKind" matches "service")` negates the whole group, while `not not authenticated` restores the original condition. `not` belongs to policy conditions, not named-policy expressions in `authorize`, and cannot negate an inline or file implementation.

## What a screen offers a caller

The screen elements a caller is offered follow from the policies, so nothing is authored twice. An action is available when the caller satisfies the policy of its command, and data when the caller satisfies the policy of its query. A policy that decides from recorded state is evaluated against the data the screen is showing, so one asset's plan can show an action that another asset's plan withholds.

`SemanticScreenAvailability.Evaluate` reports each element as available, unavailable or undecided, with the policies that gate it and why. A missing instance denies, and an opaque predicate is undecided rather than available. The report presents the fact; the command or query still decides when it runs, so hiding an element is never a substitute for enforcement.

An element is also unavailable when the part it binds is not: given the audiences of the caller and the parts an operator suspended, the report adds the availability path of the command or query (suspension, then the gates down module, feature, slice and construct) and any `available` gate on the element, before it asks about the policies. `Cause` says whether the caller is not authorized, the part is not available or the part is suspended. See [Gate a screen element](availability.md#gate-a-screen-element).

## Availability comes first

`authorize` says who may do something. An `available` gate says whether it is there at all for the caller's tenant, user or system, and is decided first; a part that is not available is refused as not available, never as not allowed. See [audiences and availability](availability.md).

## Public commands and queries

Some things must work for someone who has not signed in: browsing a catalog, signing up, confirming an email address. Say so with a policy that requires `anonymous`, and authorize them with it:

```screenplay
policy Anyone
  description "Open to everyone, signed in or not"
  require anonymous

module Catalog
  feature Browsing
    slice StateChange RegisterInterest
      command RegisterInterest
        authorize Anyone
        productId String identifier
        email String
        produces InterestRegistered
          for productId
          productId = productId
          email = email
      event InterestRegistered
        productId String
        email String
      specification AVisitorRegistersInterest
        when RegisterInterest
          productId = "p1"
          email = "ada@example.com"
        then InterestRegistered
          productId = "p1"
          email = "ada@example.com"
```

`anonymous` always holds. A caller without an identity passes, as do signed-in callers, system identities and reactions that run as an identity. It does not mean *only* callers without an identity. Leaving `authorize` off makes no access requirement in the model; `authorize Anyone` explicitly declares public access.

Stage renders this declaration as `[AllowAnonymous]`, but a host-wide sign-in requirement can still restrict access before the operation is reached. In Stage's generated host, configuring Microsoft Entra ID sign-in enables such a perimeter. Check the host's authentication settings as well as the policy when an intended public operation requires sign-in.

Because it lets everyone in, an anonymous policy is restricted in what it can be combined with:

- `anonymous` is the only condition on its `require` line. Combining it with another condition reports `PLAY0804`, and `not anonymous` reports `PLAY0805` - write `require authenticated` instead.
- The source compiler accepts an `authorize` expression that joins an anonymous policy with other policies through `and`, such as `authorize Anyone and Staff`. The anonymous policy always holds, so the others decide. At least one operand has to be a policy that is not anonymous. An anonymous policy under an `or`, or a combination naming only anonymous policies, reports `PLAY0806`. Repeated `authorize` lines on one declaration combine with `and`, so the same rule applies to them.
- A command or query gated by an anonymous policy has no other gate on its module, its feature or itself (`PLAY0807`). `PLAY0806` and `PLAY0807` also apply to graph query declarations. Gates combine with `and`, while `[AllowAnonymous]` in a generated application overrides `[Authorize]`; refusing the mix keeps the model and the application in agreement. Put the anonymous gate on the public commands and queries, and keep the other gates on the rest.

Put an input mapping under its own single-policy `authorize` line. The mapping belongs only to the policy named on that line. No executable semantic model (ESM) version currently admits a combination that names an anonymous policy. The proposed ESM rule allows at most one policy reference in such a combination to carry mappings, with each input mapped at most once.

A specification for a command or query gated only by one anonymous policy may leave out `given caller`, as `AVisitorRegistersInterest` does; one that gives a caller is checked the same way. A model with an anonymous policy uses ESM v31 ([decision 0103](https://github.com/Cratis/Screenplay/blob/main/decisions/0103-admit-the-anonymous-policy-condition-in-esm-v31.md)).

## Examples

```screenplay
policy IsAuthenticated
  require authenticated

policy IsAccountant
  require role "Accountant"

policy CanViewSensitiveFinancials
  require role "FinanceDirector"
    or role "Auditor"

policy IsCustomerSelf
  require claim "customerId" matches subject

policy IsFinanceDepartment
  require claim "department" matches "Finance"

policy CanManageInvoice
  require role "InvoiceManager"
    or (role "Accountant" and claim "department" matches invoice.department)
```

`IsFinanceDepartment` compares against the literal text `Finance`. `CanManageInvoice` allows an `InvoiceManager`, or an `Accountant` whose department matches `invoice.department`. Its parentheses make the grouping explicit but do not change it: `and` already binds tighter than `or`.

## Portable evaluation

Positive declarative policies execute in the portable ESM v1 reference evaluator. Policy-condition negation selects ESM v7 as a byte-preserving extension ([decision 0027](https://github.com/Cratis/Screenplay/blob/main/decisions/0027-policy-negation-joins-esm-v7.md)); models without it keep their existing versions, bytes and revisions. Pre-extension v7 strict readers reject the new `not` variant. A consumer must explicitly support negation before reading, executing or rendering a model that uses it.

Inline `csharp` and `file` policy predicates bind to ESM v3 with a stable requirement id, context/result contract version 1, and the required capability `pure`. The compilation result's implementation requirement carries the inline body's exact source span and dedented line map, or a resolved file's whole-file span; canonical ESM JSON still carries only the requirement id. Without a host-supplied provider, an authorization that depends on one returns `SemanticUnsupported` with the Authorization capability and the policy name; it never guesses allow or deny.

An opt-in `ISemanticBodyExecutionProvider.AuthorizeAsync` receives verified source and a `SemanticPolicyContext`: an artifact with semantic property ids, the explicit command identifier or single query key as invariant scalar subject text, caller authentication, ordered roles and repeated claims through `SemanticBodyIdentity`, and supplied tenant and occurrence time. Unavailable subjects, tenants and times remain null; generated identities and audit names are not invented. Role claims are normalized into roles, preserving order and duplicates. Claim names compare ordinal-ignore-case, role names and claim values ordinal. The provider returns an explicit allow, deny or unsupported answer.

Invalid answers, source/hash failures, exceptions and cancellation remain unsupported, never denial. A specification asserting `then denied` does not pass on this unsupported outcome. The host owns language admission, compilation, isolation and time limits. The reference evaluator does not compile or interpret bodies.

For a mixed gate, evaluation follows authored order: a portable denial on the left of `and` denies without evaluating the right, and a portable allowance on the left of `or` allows without evaluating the right. If an opaque operand is reached first without an executing provider, the reference evaluator returns unsupported; a later portable operand cannot decide the result. A policy on a graph query whose recorded state is not available is also not evaluated, but the other operand is: an allowance settles `or`, a denial settles `and`, and any other answer leaves the query refused as not evaluated.

With a provider, its allow or deny participates at that same position; an unsupported answer still cannot be bypassed. Enclosing gates combine in module → feature → construct order. This matches Stage's generated C# `&&`/`||` expression (`SemanticPolicyArtifactRenderer.Authorization`) and Arc's ordered, short-circuiting policy loops (`ArcAuthorizationPolicyRuntime.IsAuthorized` and `AspNetAuthorizationPolicyRuntime.IsAuthorized`), following the runtime-authority boundary in [decision 0001](https://github.com/Cratis/Screenplay/blob/main/decisions/0001-chronicle-runtime-semantic-authority.md).

For a command or query with an authorization gate, the execution request must supply a caller explicitly unless the gate is an [anonymous policy](#public-commands-and-queries). An absent caller otherwise denies.

An authenticated condition checks the caller's authentication flag; a role compares the caller's roles by ordinal, case-sensitive text. Claim **types** compare ordinal-ignore-case, while claim **values** compare ordinal, case-sensitively. If a caller carries several values for the same claim type, **any** matching value satisfies that condition. A missing caller claim makes a comparison against a known text target false, so its negation is true.

A comparison target that is missing, null, an absent subject, or not text instead makes the condition **unknown**. `not unknown` remains unknown, including under double negation; a policy whose final condition is unknown denies. Conditions use three-valued Kleene logic: `true or unknown` is true, `false or unknown` is unknown, `false and unknown` is false, and `true and unknown` is unknown (in either operand order). Thus a satisfied role alternative can still allow access when another target is undecidable. Positive policies keep their existing allow/deny outcomes. Opaque predicates cannot be nested under negation: unsupported execution is never converted to false or permission. `and` and `or` retain authored-order short-circuiting when the left operand decides the result.

In the portable ESM v1 profile, an artifact path must resolve from a command property (including declared composite members) or the keyed query argument. An absent or null nested value makes its claim comparison unknown. `$`-rooted expressions remain valid authoring syntax but do not bind to this portable profile. A `subject` comes from a command's identifier property or a keyed query's argument; if no identifier is available, it cannot match.

When binding an authorized command or query, the compiler warns with `PLAY0546` if a claim under `not` (including inside a group) targets an optional path, a command's `subject` without an identifier, or a non-string type. The warning does not prevent binding; check that the target is available and text when the policy runs. The TypeScript syntax compiler does not perform this semantic binding check.

A failed effective authorization yields `Unauthorized` before command validation or query lookup and never changes the world. For the caller fixture and denial assertion, see [Specifications](specifications.md#rejections).

## Custom logic

Use a custom predicate when declarative conditions cannot express the access rule. The C# body below returns a `bool`, so its allow or deny answer composes with other policies just like a `require` condition. Running the body needs a host or target provider that admits and executes it:

````screenplay
policy IsDuringServiceHours
  ```csharp
    DateTimeOffset occurred = context.Occurred;
    return occurred.Hour >= 9 && occurred.Hour < 17;
    ```
````

Stage checks policy bodies against its pure-body allowlist. This example uses the supplied receipt time, `context.Occurred`, rather than reading the wall clock. Use `DateTimeOffset`; `System.DateTime`, parsing with `TryParse`, `UtcDateTime`, and ambient `UtcNow` reads are outside that subset.

The same custom logic can live in a repository-relative file instead of an inline block:

```screenplay
policy IsDuringServiceHours
  file Policies/IsDuringServiceHours.cs
```

`file` is the *implemented by* alternative: the file provides the same `PolicyContext` and `bool` answer as the inline block, not a location for generating a declaration. The compiler does not resolve the path; an absolute path warns with `PLAY0264`.

A policy returns whether the caller may act, not a denial message. This is the same contract for declarative conditions and custom code. The host chooses the message a user sees; use `validate` for input-validation rejections that carry messages.

## What the code can see

`context` is the `PolicyContext` — the caller, and what the decision is about:

| Member | Value |
| --- | --- |
| `context.Identity` | The caller: `Id`, `Name`, `UserName`, `IsAuthenticated`, `Roles`, `Claims`. |
| `context.Artifact` | The command being authorized, or the arguments of the query. What a `matches <path>` condition resolves against. |
| `context.Subject` | The identifier of the thing being acted on. What `matches subject` compares the claim to. |
| `context.Tenant` | The tenant the authorized command or query is executing for. |
| `context.Occurred` | When the authorized command or query was received. |

`Identity` answers the same questions the conditions ask, so the two forms read alike:

```csharp
context.Identity.IsAuthenticated              // require authenticated
context.Identity.HasRole("Accountant")        // require role "Accountant"
context.Identity.ClaimValue("department")     // require claim "department" matches …
```

A policy is given an `Identity` and not a `CausedBy`: it decides what a caller may do and needs what they can prove, and it records nothing. See [Contexts](context.md) for the full set and for how a rule's context deliberately differs.

See [Commands](commands.md#authorization) and [Queries](queries.md) for how policies are applied.
