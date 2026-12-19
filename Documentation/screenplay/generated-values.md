---
title: Screenplay generated values and fixtures
description: Model server-generated Screenplay identities and references, pin deterministic fixtures, and reject reused event-source destinations with freshness guards.
---

Screenplay models server-generated identities and references without making them caller inputs. A concept declares how to generate the value; a command property marks where the server supplies it. In the shop, that lets registration create a customer identity and invitation code while callers supply only the business inputs. This page explains that contract; the [shop tutorial work](https://github.com/Cratis/Documentation/issues/187) tracks the wider cross-product journey.

## The concept owns the strategy

```screenplay
concept CustomerId : String
  generate ulid prefix "cus_" case lower
  validate
    matches "^cus_[0-7][0-9a-hjkmnp-tv-z]{25}$"
concept InviteCode : String
  generate nanoid
  validate
    matches "^[A-Za-z0-9_-]{21}$"
module Shop
  feature Customers
    slice StateChange Register
      command Register
        customerId CustomerId generated identifier
        inviteCode InviteCode generated
        produces event CustomerRegistered
          inviteCode InviteCode = inviteCode
        returns customerId
```

In `Register`, the caller supplies neither `customerId` nor `inviteCode`. The server generates them after authorization and validation, maps the invitation code into the event, and returns the customer identity. Generated values cannot authorize the caller or appear in rules evaluated before generation. A strategy does not automatically add validation to input or stored values, so changing it does not retroactively invalidate old identities.

A Uuid concept has implicit `uuid` generation. `generate uuid` without modifiers on that concept has the same executable bytes and revision as omitting the line. String concepts need an explicit strategy. Only required scalar properties can be generated; optional values and collections cannot. Use [Choose a generation strategy](generated-values/choosing.md) to compare ordinary identities, readable references, and short codes.

## Freshness is about the whole source

Freshness prevents a newly generated identity from appending facts to an event source that already exists. A model with at least one serialized concept `generation` member selects Executable Semantic Model (ESM) v15 or a later version when another feature needs it. Its generated event-source destinations are Guarded: an append to a value generated in the invocation requires that the whole source has no existing facts, regardless of stream or event type.

Several initial facts in one command are fine. A skipped production makes no freshness claim. If the guard finds prior facts, the whole command is rejected with `Concurrency` and appends nothing; generation is not silently retried.

Models without a serialized generation strategy remain **Unguarded**, including a model whose only declaration is unmodified Uuid `generate uuid`, even if rules select V20. They retain legacy fixture reuse. A model declaring a serialized strategy guards its implicit UUID generated values too. Providers must carry this policy explicitly when realizing commands; freshness is not idempotency and does not authorize access.

## Pin a value, not a random seed

The reference evaluator uses the exact generated value supplied by the specification; it never draws randomness. Pin a generated identifier with `for`, and other generated properties with `generated <name> = <value>`. In this scenario, the command, event, and response all use the same pinned order identity:

```screenplay
concept OrderId : String
  generate typeid "order"
module Shop
  feature Orders
    slice StateChange StartOrder
      command StartOrder
        id OrderId generated identifier
        produces event OrderStarted
        returns id
      specification StartsWithThePinnedIdentity
        when StartOrder
          for "order_0000000000e008000000000000"
        then OrderStarted
          for "order_0000000000e008000000000000"
        then returns "order_0000000000e008000000000000"
```

The pin must be valid for the concept. A model declaring a serialized strategy checks the fixture's encoding, size, letter case, UUID version and variant. Rules on a generated concept select ESM v20 and add rule checks to shape checks, including implicit UUIDv4 generation. Older rule-free, implicit-UUID models keep canonical UUID type validation.

A failing rule returns `Rejected(Contract)` with `Generated fixture '<property>' fails concept '<Concept>' rules`. This is a server contract defect, not a client validation error; nothing is redrawn. Opaque validation rules return Unsupported because the evaluator never runs attached code. A generation implementation alone does not block execution: the runner accepts its String fixture without invoking the body. Pin the value, not a seed, because providers and algorithm versions can produce different output from the same seed.

For a readable invoice reference or numeric queue ticket, ESM v21 admits finite `pattern`, exact inclusive Int64 `random`, `generate rule` attachments and String-concept checksum validation. The shop's `InvoiceRef` is a date/checksum value; `TicketNumber` is a numeric value, not an Int identifier. Use `given clock` to pin date-segment fixtures to one UTC instant. Without it, the runner checks digit widths only and never consults the wall clock. A checksum suffix needs only digit shape unless you author `validate checksum`; that separate rule enforces arithmetic on supplied and stored values too. Continue with [patterns and checksums](generated-values/patterns.md) for these formats.

TypeID carries time, not a tenant slot. Keep tenant isolation in the namespace; a tenant-bearing value needs a separate concept such as `TenantOrderId`, not a modifier on `OrderId`.

## Make the strategy and rules agree

The customer and invitation rules above are Proven: every value those exact shapes produce satisfies them. A Refuted rule stops binding with `PLAY0688`, naming the strategy and a quoted violating value. An Unproven rule produces `PLAY0689` with the reason: a regex outside fragment R, a pattern `outside the portable match dialect: <construct>` in older ESM, a construction budget, or opaque validation. That warning is not a proof. Providers still validate every generated value and treat a failure as a server defect; they never silently draw another one.

Rules select V20 even when an implicit-UUID concept serializes no strategy. No proof status is serialized: consumers derive it with `RuleConsistency.Check(concept)` on concepts used by generated properties, including implicit UUID. This avoids stale status after a package or UTC-year change. Renderers that support unpinned generation can use it when every rule is Proven; Unproven rules require pinned fixtures. Changing generation never adds or changes validation automatically, so stored values keep their authored rules. The [strategy reference](generated-values/strategies.md#rule-consistency) describes fragment R and proof limits.

## Check a concept through the .NET library

An editor can discover strategies and their options through `GenerationStrategyCatalog`, then inspect one declaration with `SemanticConceptCheck.Check`. The result identifies generation, option and rule findings without source-location scraping, and includes proofs, exact support and the minimum required ESM version. See [Check a concept declaration](concept-checks.md). This does not replace whole-model binding or property-scoped entropy checks.

## Work with strategies through MCP

You can inspect and change the concept's strategy without editing generated values on each command. `declaration-details` with `kind: "Concept"` and `view: "summary"` shows the authored strategy, modifiers and `arguments`, random bits, the count at 1% collision probability, and compiler refusal codes. Pattern and random strategies include an exact JSON integer `supportCount` and its base-two logarithm as `entropyBits`; checksums add no entropy, and date tokens use the minimum conditioned support across the compiler's 100-year UTC assessment horizon. Preserve large counts without floating-point rounding. A `rule` argument names the generation rule; find its ValueGeneration requirement with `read-workspace` and `view: "implementation-requirements"`. Its entropy is unknown because the implementation is opaque. An implicit UUID default has no authored `generation` block.

The `generation.executable` object reports `status: "admitted"` only after the whole model produces an executable model, `"refused"` for compiler errors at this concept, its generation or its rules, or `"notAssessed"` with a `reason` when unrelated failures prevent an executable model. Its `diagnosticCodes` lists errors at this declaration, so an empty list is not proof of admission. Invalid alphabets, non-positive sizes/counts, malformed patterns/ranges, support-budget exhaustion (`PLAY0691`) or empty conditioned support (`PLAY0692`) report null entropy and collision estimates with `entropyUnknownReason`; inspection preserves the compiler diagnostics rather than failing. Pattern and range assessment failures carry the compiler's message.

The existing `propose-ast` tool replaces a `ConceptSyntax` with its typed `GenerationSyntax`; `propose-source` accepts the equivalent whole source document. Set, change or remove `generation`, review the proposal, then explicitly apply it. Canonical printing retains `generate`. Authoring acceptance does not imply executable readiness: generation budgets, empty conditioned support and other compiler refusals still matter; generated-concept rules report their proof diagnostics.

For `PLAY0683` or `PLAY0684`, the repair inventory can offer a larger NanoID or byte count reaching 64 random bits. A non-identifier mapped into one event property can instead gain an explicit unique constraint (`PLAY0683`). These are alternative model changes, not silent fixes: use the selected subject with `propose-repair`, review the changed documents, then apply. A length change affects every property using the concept; a unique constraint changes append-time behavior.

For `PLAY0688`, `propose-repair` can replace the refuted rule with `matches "<derived pattern>"`. Review it carefully: the rule also validates input and stored values of that concept, not just new fixtures. For patterns, the derived expression must be deterministic and bounded; otherwise no repair is available, with a reason. If generation declares a checksum, the same proposal explicitly adds checksum validation unless already present. Date/checksum shape approximation is not a containment proof. See the [MCP generation reference](mcp/reference.md#generated-values-and-responses) for the fields and repair contract.

Built-ins remain executable: `uuid`, `uuidv7`, `ulid`, `typeid`, `nanoid`, and `bytes`. `pattern`, `random`, `rule` and checksum validation select ESM v21; built-in-only models retain their prior versions and bytes. `sequence` is reserved. Compliance markers on explicitly generated concepts remain refused. In the shop, `ApiKey` is a secret value (32 random bytes), never an event-source identity: use a separate `ApiKeyId`. Its `secret`/encryption contract protects storage; `[NotAudited]` only withholds command values from the causation chain, not event payloads or logs. Generated secrets await separate admission. See [strategy reference](generated-values/strategies.md) and [choosing a strategy](generated-values/choosing.md).

## Support by phase and consumer

Check the consumer as well as the language form before relying on a generated value. This matrix distinguishes compiler support, editor syntax, inspection, and execution. "Supported" means the consumer's source or documentation covers the form; it does not establish support in other products. "Not verified" means per-form coverage is not established here.

| Form | ESM | C# compiler and binder | TypeScript compiler and editors | MCP inspection and repairs | Arc `[GeneratedValue]` | Stage | Studio |
|---|---|---|---|---|---|---|---|
| Implicit Uuid `generated` (phase 1) | v7 | Supported | Syntax only; no TypeScript binder | Supported | Supported | Supported | Not verified |
| `uuid`, `uuidv7`, `ulid`, `typeid`, `nanoid`, `bytes` with `prefix`, `case`, `alphabet` (phase 2b) | v15 with freshness guard | Supported | Syntax, completions and shared diagnostics; no semantic admission | Supported (describe, propose, repair) | Not verified | Supported (Stage reference documents ESM v15 strategies) | Not verified |
| Rules on a generated concept, with `PLAY0688`/`PLAY0689` | v20 | Supported | Forwards host diagnostics; no local proof engine | Supported (`propose-repair` for `PLAY0688`) | Not verified | Supported (rules checked through `SemanticValidationRules.Check`) | Not verified |
| `pattern`, `checksum`, `generate rule` (phase 3) | v21 | Supported | Mirrored finite-pattern support and checksum math; clock-pinned fixture execution stays native | Supported | Not verified | Supported (`GenerateValue.Pattern`) | Not verified |
| `random a..b` (phase 3) | v21 | Supported | Completion offered for Int concepts; no semantic admission | Supported | Not verified | Supported (`GenerateValue.Integer`) | Not verified |
| `sequence` | none; reserved | Refused with `PLAY0682`; design pending in [#619](https://github.com/Cratis/Screenplay/issues/619) | Diagnostic code catalogued in the compiler, Monaco and VS Code; emission by the TypeScript compiler not verified | Refused with `PLAY0682` (describe, propose-ast and propose-source) | Not applicable until #619 | Not applicable until #619 | Not applicable until #619 |
| Generated `secret` concepts | none; refused | Compliance markers on generated concepts are refused | Not verified | Refused | Not applicable | Not applicable | Not applicable |
| `derive` after generation (phase 4) | none | Pending in [#308](https://github.com/Cratis/Screenplay/issues/308) | Pending (#308) | Pending (#308) | Pending (#308) | Pending (#308) | Pending (#308) |
| Command responses rendered to the frontend (`returns`) | v7 | Supported | Syntax only | Not verified | Not applicable | Supported: the response reaches the frontend command result and a form's `on submit` continuation can use it ([Stage reference](https://github.com/Cratis/Stage/blob/main/Documentation/reference/generated-values-rendering.md)) | Not verified |

The language, compilers, ESM and runner work for `generate` was tracked in [#616](https://github.com/Cratis/Screenplay/issues/616) (closed), and MCP generation strategies in #618 (closed). The TypeScript compiler has no ESM binder or runner, so it never gives an executable-readiness verdict for any row; see [editor diagnostic support](editor-diagnostics.md) and the [TypeScript compiler](typescript-compiler.md). The C# binder picks the lowest ESM version that covers what the model uses; rows above show the version a form needs, not the version a mixed model ends up with. Check the [strategy reference](generated-values/strategies.md) before relying on a form.
