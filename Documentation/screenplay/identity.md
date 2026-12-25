---
title: Identity details
description: Declare typed caller details in Screenplay identity blocks using claims, queries or opaque sources, and record scalar details in command-produced events.
---

A caller's token may identify the person without carrying their department or organization. Use the
top-level `identity` block to describe these additional identity details, giving each a type and exactly
one source. [Authentication providers](authentication.md) configure how callers authenticate; this block
describes the extra information your application associates with them.

An `identity` block selects [ESM v81](esm/esm-v81.schema.json), even when no command reads it.
A model without the block keeps its earlier version and canonical bytes. The ESM declares the shape
and sources; the host resolves details used by a command once per request, as the caller. A host that
cannot do so must refuse the model rather than reuse identity details from a prior request or from
`/.cratis/me`. See [decision 0204](../../decisions/0204-identity-block-admission.md).

For a query that returns data for the signed-in user, see [caller-sourced query keys](queries.md#take-the-key-from-the-authenticated-caller). They use the authenticated subject or user name directly, not a declared identity detail.

## Declare the details

````screenplay
identity
  description "What the application knows about whoever is calling"
  department String optional from claim "department"
  organization Organization optional from query MyOrganization by $identity.id
  isPartner Bool
    ```csharp
    return context.Identity.HasRole("Partner");
    ```
  externalReference String
    file Identity/ExternalReference.cs

module Organizations
  feature Membership
    slice StateView Mine
      readmodel Organization
        userId String
        name String
      query MyOrganization => Organization optional
        by userId String
````

There is at most one block per document and per assembled folder. An optional `description` accepts the
same quoted or fenced-text forms as other declarations. Detail lines use ordinary type references:
collections (`[]`) and optional values (`optional`, or the accepted `?` spelling).

| Source | Form | Contract |
| --- | --- | --- |
| Claim | `department String from claim "department"` | The claim name is opaque. |
| Query | `organization Organization optional from query MyOrganization by $identity.id` | The query must be declarative, take a key and return a row or no row. Binding refuses performer-backed queries (`PLAY0268`). |
| Inline code | A typed detail followed by an indented tagged code fence | The source is opaque; Screenplay does not compile or execute it. The legacy language-line/fence form is accepted with its existing warning. |
| File | A typed detail followed by an indented `file` directive | The same repository-relative [file reference](file-references.md) convention as handlers and rules. |

Choose exactly one source for each detail. Omitting the source or combining sources is an error. Claim
and query sources have no body. Refresh and cache directives are also errors: the runtime, not this
declaration, decides when to refresh or cache a value.

## Query resolution rules

A query source requires `by <expression>` to identify the result. In the example, `MyOrganization`
receives the caller's token identity through `$identity.id`. The key can be a scalar literal or read a
scalar token built-in through `$identity` or `$context.identity`. A named claim (whose name may contain
dots) can supply a text-encoded `String`, `Uuid`, `Date` or `DateTime` key; the host validates the actual
value. The key must match the query argument's scalar type. Numeric literals must be exactly
representable as `Decimal` without rounding; an `Int` key must also be a whole number. An enum key
must name a declared member, so an empty enum accepts no literal. Keys cannot read another detail, a
collection such as `roles`, an arbitrary token member, command input, a read-model path or an environment value.
The query's authorization policies, including inherited module and feature gates, cannot depend on
additional identity details either.

The detail declares the query's read-model type and is optional. The host runs the query under its own
authorization against pre-command state. Denial or no row leaves the detail absent. In v81, a query
detail's row and its member paths are not admitted in an event mapping (`PLAY0268`).

## Record a scalar detail

A command can record a declared scalar detail in an event mapping:

```screenplay
produces ProjectRegistered
  for projectId
  department = $identity.department
```

The detail type must be compatible with the event property. An optional detail needs an optional
property. An absent detail leaves an optional event property absent and rejects a required mapping.
An anonymous caller has no details.

A .NET host can pass trusted values it resolved for the authenticated caller on
`SemanticExecutionRequest.IdentityDetails`, keyed by detail name. Do not populate the dictionary from
command input. A supplied entry takes precedence over the declared source; `SemanticValue.Null` means
the detail is absent and does not fall back to the source. If the host omits the entry, the reference
evaluator still reads claim sources from the caller and reports unsupported when a mapping reads a code
or file source. The evaluator never runs the attached code itself. Supplying a query detail does not make
its whole row mappable; ESM v90 maps [one of its members](#record-a-member-of-a-query-sourced-detail). See
[decision 0210](../../decisions/0210-host-resolved-identity-details.md).

Authorization still uses token values. `PLAY1237` rejects a declared detail in a policy condition,
a fixed row filter, an availability gate or a provide source, whether the path starts with `$identity`
or `$context.identity`. Named policies and inherited gates follow the same rule. The `authorize` grammar
only takes policy names and logical combinations; its input mappings take property names, not expressions. Reads in other executable positions, such
as conditions, tags, query parameters or reactions, report `PLAY0268`.

## Record a member of a query-sourced detail

A command's event mapping can read one member of a detail sourced from a query, as
`$identity.<detail>.<member>`:

```screenplay
identity
  profile UserProfile optional from query ProfileByUserName by $identity.userName
```

```screenplay
produces ProjectRegistered
  for projectId
  department = $identity.profile.department
```

The member is a property of the query's read model with a primitive or concept type that is not a collection.
The path goes one member deep. The member's type must match the event property: a required member can fill a
required or optional property, and an optional member needs an optional property. The whole row cannot be
mapped, and members of claim, code or file details cannot be read. Commands are the only position: reactions
and every other expression position refuse the path. A model that maps a member selects ESM v90.

A query detail can always be absent, which does not stop a member from filling a required property. When the
command runs, an anonymous caller, an absent row or an absent member leaves an optional event property out
and refuses the command for a required one.

The host supplies the row. The reference evaluator does not run the identity query: pass the whole row in
`SemanticExecutionRequest.IdentityDetails` under the detail name, as a `SemanticCompositeValue` keyed by
read-model property id, or `SemanticValue.Null` when there is no row. A command that maps a member of a
detail the host did not supply is reported as unsupported. A supplied value that is neither `Null` nor a
composite value refuses the command, and so does a row that holds the mapped member more than once.

The evaluator checks only that the row is a composite value holding the mapped member at most once. It does not check the row against the read
model. A row that lacks a required member, or uses the wrong property ids, counts as if the member were
absent: an optional event property is left out and a required one is refused. The host is responsible for
supplying the row of the declared read model. See
[decision 0222](../../decisions/0222-members-of-query-sourced-identity-details-esm-v90.md).

## Caller paths and names

`$identity.<detail>` recognizes names from the assembled block, including declarations later in the
source or in another file. `$context.identity` exposes only the built-ins: `id`, `name`, `userName`,
`isAuthenticated`, `roles` and `claims`. A detail cannot redeclare a built-in, and detail names must be
unique. Undeclared `$identity` properties produce the `PLAY0155` warning.

A `scoped to` scope is an opaque name, not a reference to an identity detail.

### Where each caller value is admitted

The executable model admits different caller values in different positions. Everything not listed for a
position is refused there.

| Position | Admitted caller values |
| --- | --- |
| Event mapping in a command or reaction, and an input of a command or ability a reaction `invokes` | `id`, `name`, `userName`. An event mapping in a command also takes a declared [scalar detail](#record-a-scalar-detail) or one [member of a query-sourced detail](#record-a-member-of-a-query-sourced-detail). |
| [Policy state condition](policies.md#comparing-with-who-is-asking) | `id` (ESM v49) and `userName` (ESM v87), as the right operand of `==` or `!=`, in the `$identity` spelling only. |
| [Query key `from`](queries.md#take-the-key-from-the-authenticated-caller) | `id`, `userName`. |
| `by` of a detail sourced from a query | `id`, `name`, `userName`, `isAuthenticated`, `claims.<name>`. |
| `available when` condition, `provide` source | Any `$context.identity` value except a declared detail. The model carries the path and the host resolves it. |

Policies read claims with `claim`, roles with `role` and the authentication state with `authenticated`, not
through `$identity`. Conditions in commands and tags take no caller values.

## Tooling and compatibility

`ApplicationSyntax.Identity` is an additive init-only property. The walker visits the block, each detail,
its type and its source. Syntax JSON and `syntax-schema` expose the same nodes. Folder expansion writes
the block to `application.play`. MCP declaration views list `Identity` and `IdentityDetail`; query-source
references participate in reference navigation. Detail renames have no dedicated logical rename operation:
use a reviewed AST edit and update the caller paths explicitly. There are no automatic repairs for these
identity diagnostics.

See [contexts](context.md) for existing caller built-ins and [diagnostics](diagnostics.md)
for identity errors. ESM consumers, including Stage, StudioIssues and Screenplay.CritterStack,
must either admit v81 or explicitly refuse it. The same applies to v90 for a model that maps a member of a
query-sourced detail.
