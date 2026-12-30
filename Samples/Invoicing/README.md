# Invoicing

An invoicing system for a finance department and its customers, written as one Screenplay document that uses
every construct except the [preview constructs](../../.cratis/ai/rules/project/samples.md#preview-constructs).
When you want to know how something is written, find it in the table below and
jump to the slice that uses it.

```text
Invoicing/
  invoicing.play         the whole application - 36 slices in two modules
  invoicing.en.strings   English text for every $strings key the document references
  invoicing.nb.strings   the same keys in Norwegian
```

Processing purposes are declared at the top level: Billing covers the module, Bookkeeping is added on Auditing, and PaymentDisputes on CollectionsBoard. Their union is report-only; it does not enforce retention or make a legal-compliance claim. Concept reasons describe the value rather than its lawful basis.

Descriptions on InvoiceId, IsAuthenticated, RegisterInvoiceForm, UniqueInvoiceNumber, InvoiceList and RegisterInvoiceScreen explain values, rules, builders and input/view surfaces. They are report-only metadata, not UI titles, validation or generated code comments.

## Search invoices

The invoice list sends search text to `ListInvoices.search`. The query matches invoice numbers without regard to case, before paging. The query specifications cover a mixed-case match, an empty search that leaves the list unfiltered, and a non-match. `FindInvoicesByQuantity` instead filters by exact membership: an invoice matches if one of its projected line items has the requested `quantity`.

`CancelInvoice` maps `refundDueBy = today + 14 days` next to `requestedAt = $context.occurred`. The deadline is an event value, not a command input. `CancellingAnInvoiceWithARefund` pins both values with `given clock`.

## Read the signed-in customer’s billing contact

`GetMyBillingProfile` takes its key from `$identity.userName`, not from the screen or request. `SeeingMyBillingProfile` supplies the user name in `given caller` and does not pass a query argument.

`GetBillingProfile` takes the user name as an argument, so its policy decides. `OwnsBillingProfile` reads the profile and requires `profile.email == $identity.userName`. The specifications show the owner reading it, another customer refused, and a caller who has an identifier but no user name refused. The comparison selects ESM v87 ([decision 0218](https://github.com/Cratis/Screenplay/blob/main/decisions/0218-caller-user-name-in-policy-state-conditions-esm-v87.md)).

## Record a note only when one is given

`ChangeInvoiceStatus` takes an optional `note`. Marking an invoice overdue records `InvoiceMarkedOverdue`, and `produces when status == "overdue" and note != null` also records `InvoiceOverdueNoteRecorded`. The condition proves that `note` was supplied, so it can fill the event's required `note`. `MarkingAnInvoiceOverdueWithANote` and `MarkingAnInvoiceOverdueWithoutANote` show both cases. The test selects ESM v88 ([decision 0219](https://github.com/Cratis/Screenplay/blob/main/decisions/0219-presence-tests-in-production-conditions-esm-v88.md)).

## An external service as a sink

`service LedgerApi http` declares an external service with `allow writes` and three named operations, one for each role: `upsert`, `remove` and `read`. `sink Ledger for readmodels` names the service and the operations it uses, and says what a replay does (`replay allowed` or `replay none`, which can only narrow what the operations allow). The `PutOverdueInvoice` `POST` states `idempotent`, because the service honors the idempotency key; without it the verb would make it not idempotent and `replay allowed` would be an error (`PLAY1291`). `OverdueInvoicesReadModel` chooses it with `sink Ledger`. The external service is the storage, so nothing is materialized in Chronicle, and the read operation reads previous state back. The `PutOverdueInvoice` operation takes its `X-Api-Key` header and a `signature` body value from stored secrets, so no credential is in the model; the compiler lists `ledger-api-key` and `ledger-{key}-signature` among the environment keys. `LegacyInvoicingApi` is authorized with a managed identity, and `LegacyInvoiceCapture` reads the wrapped list at `data.items` and follows its pages by token. Like every sink, the declarations are realization metadata outside portable ESM.

## A named sink

`sink Reporting for readmodels` declares a logical place to store read models, and `InvoiceLineReportReadModel` chooses it with `sink Reporting`. Its projection writes there and its query reads from there. Every other read model names no sink, so it uses the default sink. The deployment maps `Reporting` to real storage; the model never names a database. Like `passive`, the choice is realization metadata outside portable ESM.

## A storyline

`storyline GetPaid` names the path an invoice takes from draft to payment: the module and feature it starts in, then a screen, commands, a slice, events, a query, a read model and a reaction, in the order a reader should walk them. Each step names one element by kind, so renaming or moving that element rewrites the step. A storyline is authoring metadata for review in tools such as Cratis Studio, which lists and walks it; it never changes what the model executes. See [Storylines](../../Documentation/screenplay/storylines.md).

## Agents

The [`platform standard` marker](../../Documentation/screenplay/platform.md) records the realization profile without adding any agent access. The root `agents` block lets personal-token callers discover `ListInvoices` with `scope read` and `RegisterInvoice` with `scope write`. These are the only exposed operations, and the caller must still satisfy the module, feature and operation authorization gates. A write token also satisfies the read scope. The block selects ESM v48; the showcase's other executable-admission refusals remain unchanged. See [Agents](../../Documentation/screenplay/agents.md).

## Sketches, mockups and linked copies

The `InvoiceList` screen carries the material it was designed from: `sketch Screens/invoice-list.sketch.svg`, the HTML page `mockup Screens/invoice-list.html` and the screenshot `image Screens/invoice-list.png`, all kept in [`Screens`](Screens) beside the model. `CancelInvoice` shows `InvoiceRegistered` and `InvoiceListReadModel` with `shows event` and `shows readmodel`, so the timeline draws them again where cancellation reads them, as linked copies of their one declaration.

## Passive decision state

In `invoicing.play`, the `InvoiceReservations` feature lets staff reserve an invoice number through a navigation entry opening `ReserveInvoiceNumberScreen` and its command-bound `ReserveInvoiceNumberForm`. Only the `ReserveInvoiceNumber` command reads the private `InvoiceReservationState`, rebuilt from the invoice's real history (`InvoiceRegistered` starts it unreserved, `InvoiceNumberReserved` reserves it and `InvoiceNumberReservationReleased` resets it), with an explicit bare `passive` directive. It is replayed on demand for the command, not materialized for a query or screen. Ordinary read models remain active: passivity is never inferred. This realization choice is metadata carried outside portable ESM. Repeating `passive` warns (`PLAY0858`), observing the model from a query or screen errors (`PLAY0859`), and a passive model no command reads warns (`PLAY0860`).

## Reusable read-model member shapes

Child records such as `InvoiceLineItem` are top-level `type` declarations referenced by read-model members. They are value shapes, not other read-model identities; a slice-local `type` is skipped with Warning `PLAY0029`, and referencing an unsupported member type produces Error `PLAY0273`. Use the [top-level composite pattern](../../Documentation/screenplay/types.md#read-model-child-shapes), including for collections populated by a children projection. This guidance does not change the showcase's executable admission.

## State machines and workflows

`InvoiceLifecycle` is a `statemachine` that follows `InvoiceDetailsReadModel`: Draft, Sent, Overdue, Paid and Cancelled. A state allows the targets of the transitions written under it, the first matching transition wins, and `InvoiceMarkedOverdue` moves a sent invoice on only when its guard `status == "overdue"` holds over the read model; a draft that is reported overdue is ignored, not refused. Entering Overdue sends `ApplyLateFee` and starts `CollectOverdue`.

`CollectOverdue` is the `workflow` that entering Overdue sets off, one run at a time per invoice. It uses every node kind: three triggers (a state, a daily schedule and a manual start), an action with `attempts`, `timeout` and `retry after`, a wait for time, a decision, a `foreach` over the invoice lines with a `join`, a wait for `InvoicePaid` that expires, and an approval by the finance controller whose rejection offers a payment plan. The `specification` blocks written inside both constructs pin the transitions and the runs. They are ESM v36 (decision 0124); like the rest of the showcase, whole-model executable binding stops at the unrelated refusals, so the lifecycle specifications of the compiler pin the same constructs executably. The single-branch `join` reports information `PLAY0850` on purpose: it shows the shape of a fan-out join.

## Atomic reaction batches

The root declares `reaction batches atomic` for all imported and local reactions. Direct productions from one trigger occurrence and each selected refusal branch form independent all-or-none batches (ESM v22); commands remain separate transactions. Omission preserves legacy per-fact behavior, not the default recommended for new models. The showcase still contains other constructs outside executable admission.

## Concept compliance

PersonName and EmailAddress declare personal data; BankAccount declares both personal data and an operational secret, with personal protection taking precedence. These markers, qualifiers and scopes are admitted as ESM v13, with the event source as the data subject. Reasons remain report-only, and reference specifications have unchanged outcomes. Identity and enum compliance are refused, as are events combining personal or explicitly subject-scoped secret values with an explicit `subject` mark until lineage is admitted. The sample still demonstrates other constructs outside executable admission.

## Generated identities and receipts

InvoiceId declares UUIDv7 generation; InvoiceReceiptId declares a 21-character NanoID with a Proven `matches` rule. StartInvoiceDraft also generates InvoiceRef (UTC year/month plus random digits and Luhn checksum), TicketNumber (inclusive Int range), and TenantOrderId (a direct tagged ValueGeneration body with Now/Tenant context). References and tickets are values, not stream identifiers; each maps to a single-property unique constraint. Specifications pin all fixtures, including numeric tickets, and `given clock` fixes every date segment. `validate checksum luhn` explicitly checks arithmetic on generated, supplied and stored references. The runner never executes the generation body. These forms select ESM v21 and creation guards the whole event source. Explicit generation with compliance markers remains unadmitted; other preview constructs in this showcase still prevent whole-model executable binding.

## Literal text rules

InvoiceNumber starts with `INV-`; ProductName must not contain a newline. EmailAddress contains `@` and ends with `.test`, the contact-domain convention for this sample portal. These are first-class ordinal UTF-16 comparisons, not regular-expression patterns. Presence still needs `not empty`.

## Described command handlers

`ApplyLateFee` uses the same CommandDialog input-screen and action shape as `TagInvoice`. It keeps the fee calculation as an ordered implementation hint beside an unconditional `produces LateFeeApplied`. Under ESM v23, `produces` doubles as result contract v1: exactly one declared event, with its required `amount` deliberately unmapped because the eventual body owns payload values. Binding reports information `PLAY0695`, not an error. Authorization and validation remain declarative: the invoice-manager denial can pass before the body; the accountant acceptance reaches the body and is Unsupported (`ImplementationBody`) in reference execution, never a passing implementation check. The full showcase still has unrelated binding refusals; the source-backed `DescribedCommandHandlersCorpus.V23` pins executable outcomes independently. Realization and reuse of filled bodies are deferred.

## Stored enum numbers

Invoice status, payment terms and payment method pin their current zero-based positions, preserving executable bytes. AgingBucket demonstrates the external aging contract's sparse `0, 30, 90` numbers. Its non-positional enum member numbers select ESM v12; consumers must explicitly admit the contract before rendering them. Member names, not numbers, remain the values in specifications and conditions. Never renumber or reuse a published member number.

## Keys and event routing

`command reads protected` opts into protected command-read admission (ESM v25). This sample remains a warning-free authoring showcase, not an executable application. `InvoiceListReadModel` declares an explicit single key. `InvoicePaymentMethodTotals` uses invoice and payment method as a composite key; `RecordPayment` retains its named `methodTotals` read to show that authoring form. Its projection maps both key parts from `PaymentRecorded`, and `KeepingPaymentMethodsSeparate` specifies that recording one method leaves the other method's total unchanged. The composite key shape is executable, but the protected command read remains refused with `PLAY0781` / `by-parts`. Its `balance` read refuses with `payload-key` because payments update an existing invoice by their payload `invoiceId` (`update only`), without creating a balance or backfilling a missed payment; the refused read is reported once, as `PLAY0781`, and `balance.outstanding` adds no `PLAY0784`. Named payment routes and the missing removal handler also fall outside protected-read admission. `when_binding_the_invoicing_sample` pins the reported dispositions without changing the modeled behavior. The reaction read remains under decision 0006. `ReversePayment` selects one `Payment.Transactions` stream by invoice id, then requires that its passive `RecordedPayment` view contains the payment id before emitting `PaymentReversed`. That stream-scoped read and per-stream model are ESM v75 forms; the other `RecordPayment` refusals remain pinned. Executable demonstrations are `ProtectedCommandReadsCorpus.V25` (including missing required state and invoked reads) and `ProtectedStreamReadsCorpus.Source` (stream-scoped and reducer reads).

`Payment` owns scalar-keyed `Transactions` and composite-keyed `Audit` streams. `Transactions` declares `prefix "invoice:"`, so its stored stream id is `invoice:` followed by the invoice id, while routes and specifications state the invoice id alone; the prefix is an ESM v89 form. `RecordPayment` routes ordinary facts to Transactions and overrides the cash audit production to Audit. `PaymentReconciler` observes Transactions; `PaymentAudit` observes the Payment source. Specifications state scalar and composite routes, and `TaggingAnInvoice` asserts `no stream`. On the board each routed specification shows its routes in an information badge beside its title, rather than in the title. Production overrides and observer filters select ESM v10.

`PaymentReconciler` declares `runs as system role "Accountant"` for its role-gated `ChangeInvoiceStatus` invocation. The line selects released ESM v10; the reference authenticates the system identity with that role, while claim conditions remain unknown and a final unknown denies. It does not supply audit identity. Source compilation remains warning-free.

## Date comparisons

`RegisterInvoice` keeps due dates on or after the invoicing ledger's opening date with `dueDate >= "2020-01-01"`. This command rule is admitted by ESM v26: Date orders by calendar date, and DateTime command comparisons use UTC ticks, including equality across offsets. The existing `dueDate > today` and `olderThan < today` remain authoring-only and pinned as `PLAY0268`; `today` is not admitted here. DateTime literals and compared inputs require an explicit offset or Z. Other sample refusals still prevent whole-model executable binding.

Registering an invoice demonstrates a value offset: `dueDate >= today + minimumPaymentDays days`. This requires ESM v69; hosts that do not admit v69 must refuse the model rather than ignore the payment window.

## Times of day

`UpdateBillingContact` takes `remindAt Time`, a time of day with no date or offset, and refuses anything earlier with `remindAt >= "08:00"`. `UpdatingTheBillingContact` and `RejectingAReminderBeforeTheWorkingDay` write times in the short `"09:30"` spelling, which compares equal to `"09:30:00"`. `Time` selects provisional ESM v86, so hosts that do not admit it must refuse the model. Other sample refusals still prevent whole-model executable binding.

## Uuid comparisons

`RegisterInvoice` refuses the nil customer with `require customerId != "00000000-0000-0000-0000-000000000000"`. ESM v28 admits `==` and `!=` between Uuid values (primitives, concepts or identities) in command `require` and `produces when`, and a literal must be in canonical lowercase hyphenated spelling (anything else reports `PLAY0273`). When both sides are concepts they must be the same concept, so a customer cannot be compared with an invoice identity. Ordering, optional operands and Uuid validation rules stay refused. Other sample refusals still prevent whole-model executable binding.

## Query validation rejections

`RejectingAnIncompleteCurrencyCode` asks for the rate for `"EU"` and asserts `then error`: CurrencyCode requires three characters. Query arguments obey concept rules after authorization in every ESM version; this new rejection specification selects ESM v18. `NotFindingAnUnpublishedCurrency` still uses `then no result` for the valid but absent `"XAU"`. Performer-backed queries remain outside reference executable admission in this showcase.

## Recovery and no-event assertions

`IgnoringAZeroValuePayment` appends a routed zero-value payment and asserts `then no events`: the payment itself is the action, and reconciliation must append nothing after it. `RecoveringAnUndeliveredOverdueReminder` delivers an existing overdue fact only to `OverdueChaser` with `when redelivered`, without appending that fact again, and asserts the reminder at the scenario's `given clock` instant. Both forms select ESM v17. `PaymentReconciler` records a validation refusal as `PaymentReconciliationRefused`, mapping `$refusal.reason` and `$refusal.message` with the invoice identity. These branches select ESM v19; handling stops the trigger's remaining invocations, not other reactions. Redelivery does not promise once-only external effects.

## A public module

`PublicVerification` lets anyone confirm an invoice number, signed in or not. Its module is gated by `Anyone`, a policy that `require`s `anonymous`: every caller passes, with or without an identity. An anonymous policy is the whole condition of its policy and the whole gate of what it authorizes, so nothing in the module adds another `authorize` - that is why it is a module of its own rather than a feature under `Invoicing`, whose `IsPerson` gate would otherwise apply too (`PLAY0807`). `VerifyingWithoutSigningIn` has no `given caller`, which only an anonymous gate allows. The anonymous policy selects ESM v31 ([decision 0103](https://github.com/Cratis/Screenplay/blob/main/decisions/0103-admit-the-anonymous-policy-condition-in-esm-v31.md)).

## Who uses it

| Persona | Holds | Sees the screens of |
| --- | --- | --- |
| `InvoiceDraftCreator` | `IsAuthenticated`, `CanManageInvoice` | a focused authenticated draft-creation specification witness; broader screen roles remain below |
| `InvoiceManager` | `IsAuthenticated`, `IsPerson`, `IsInvoicingStaff`, `CanManageInvoice` | StartInvoiceDraft, RegisterInvoice, CancelInvoice, TagInvoice, UpdateBillingContact, InvoiceList, InvoiceDetails |
| `Accountant` | the above, plus `IsAccountant`, `IsFinanceDepartment` | everything the invoice manager sees, plus ApplyLateFee, ChangeInvoiceStatus, ProcessInvoiceBatch, ArchiveOldInvoices, InvoiceLineReport, InvoiceDashboard, ApplyDiscount, RecordPayment, InvoiceBalances, InvoiceAging, CollectionsBoard, ExchangeRates |
| `FinanceController` | `IsAuthenticated`, `IsPerson`, `IsInvoicingStaff`, `IsFinanceDepartment`, `CanWriteOff` | WriteOffInvoice |
| `Customer` | `IsAuthenticated`, `IsPerson`, `IsCustomer`, `OwnsInvoice`, `IsAdultCustomer`, `IsWithinCreditLimit` | MyInvoices, RequestPaymentPlan, CreditStatus |
| `Auditor` | `IsAuthenticated`, `IsPerson`, `IsAuditor` | CancelledInvoices, SystemActivity |
| `Visitor` | `Anyone` | VerifyingAnInvoice |

The event model board draws a slice's screens in the row of every persona whose policies satisfy what gates the
slice: the module's `authorize`, each enclosing feature's, and the slice's command or query.

## The slices

| Feature | State change | State view | Automation | Translate |
| --- | --- | --- | --- | --- |
| InvoiceManagement | StartInvoiceDraft, RegisterInvoice, CancelInvoice, ApplyLateFee, TagInvoice, ChangeInvoiceStatus, ProcessInvoiceBatch, ArchiveOldInvoices, UpdateBillingContact | InvoiceList, InvoiceDetails, InvoiceLineReport, InvoiceDashboard | | |
| InvoiceManagement › Adjustments | ApplyDiscount, WriteOffInvoice | | | |
| Payments | RecordPayment | InvoiceBalances, InvoiceAging, CollectionsBoard, ExchangeRates | ReconcilePayments, ChaseOverdueInvoices | PaymentProviderSync |
| CustomerPortal | RequestPaymentPlan | MyInvoices, CreditStatus | | |
| Auditing | | CancelledInvoices, SystemActivity | | |
| Integrations (› Notifications) | | | NotifyCustomerOnInvoiceRegistered, DetectOverdueInvoices, SyncBillingDirectory, MarkInvoicePaidFromLegacyPayment | LegacyInvoiceSync, InvoiceSentPublication |
| InvoiceReservations | ReserveInvoiceNumber | | | |
| PublicVerification › InvoiceVerification | | VerifyingAnInvoice | | |

Every slice has Given/When/Then specifications, and every state change and state view slice has a screen.
Click sections and row-click links on the lists, details, dashboards and customer portal open the registration, draft, status,
batch, archive, cancellation, late-fee, tagging, billing-contact, payment and payment-plan command screens before input
is supplied. Each command screen issues its own action; action navigation such as returning to `MyInvoices`
happens only after success, never to the command's own input screen. Row clicks carry `invoiceId` to status,
tagging, billing-contact, cancellation, payment and payment-plan screens. Payments are opened from the
balance or due/overdue invoice rows; the payment form loads the balance by that identity.
`ExchangeRates`, `CreditStatus`, `VerifyingAnInvoice` and the overdue list on `InvoiceDashboard` are views no event builds: their
queries' performers read the central bank feed, a credit bureau, an invoice registry and stored invoices.

`RequestPaymentPlan` maps `requestedBy` from `$identity.userName`, the caller's user name. This is equivalent to `$context.identity.userName`; both spellings remain supported.

`InvoiceDraftStarted.customerId` uses the trailing event-property `subject` role to name the customer instead of the invoice stream. This is report-only lineage metadata, with no executable model or provider output yet.

## Where each construct is used

| Construct | Where |
| --- | --- |
| `domain` with a qualified name, `import` | top of the file |
| `system` with `ability` blocks: the three effect classes (`safe`, `idempotent`, the `once` default), `returns`, `outcome`, `answers later` and an `implementation` with a hint and a `file`; a model that declares abilities selects ESM v50 | PaymentGateway, after the composite types |
| `secret` with a `description`; a `system` that names an `extension` and maps its settings `from secret` or to a literal, gives two of them their own value `in` a rehearsal, and overrides `activation` (`always`, or `on demand` with an `idle after` timeout) | `MailerApiKey`, `MailerSandboxApiKey`, `Mailer` |
| The extension's contract and the lock that pins it: `screenplay.lock` records the version, digest, contract hash and publisher of `ghcr.io/cratis/extension-mail`, and the vendored `extensions/` folder holds the contract the compiler reads (see [extension contracts](../../Documentation/screenplay/extension-contracts.md)) | `screenplay.lock`, `extensions/` |
| A screen that places a component the extension provides with `component <System>.<Component>`: `property` lines and `on <signal>` handled and checked against the contract, and the contract's `platform web ios android` covering both `ui profile`s | `InvoiceBalance` (`Mailer.MailPreview`) |
| `storyline` with a title, a description, step notes and every step kind | GetPaid, at the end of the file |
| Free screens: a top-level `shape` that tightens what a screen needs, a screen declared at the top level, in a module and in a feature that states its data as needs (`data <Shape>[] as <alias>`), a slice that adopts them with `uses screen` and provides each need from a query with `from` mappings, a storyline step that reaches a free screen and `sample data` rows for a shape | InvoiceSummary, InvoiceOverview, InvoiceDigest, InvoiceInbox, the `ListInvoices` slice |
| `identity` with claim, inline code and file sources | The v81 block sits next to authentication. `ApplyDiscount` records the caller's optional department on `DiscountApplied`; the large-discount specification supplies the claim and asserts it. Its policy still uses token claims. |
| Fenced Markdown `documentation` on module, feature, slice, command, read model and reaction; specification `description` | Invoicing, InvoiceManagement, StartInvoiceDraft, InvoiceListReadModel, PaymentReconciler, StartingAnInvoiceDraft |
| `concept` of every primitive, `Enum`, `pii`/`secret` with reasons, secret scope and personal-data special/criminal qualifiers, `file`, concept `validate` with `matches email`, `rule` with a `file` and an inline body, `severity` | Concepts |
| `type` with `description`, `file`, optional and collection properties | Composite value types |
| Component properties holding a list of objects and an empty list as indented [structured values](../../Documentation/screenplay/structured-values.md) | InvoiceList (`invoiceGrid` `columns`, `rowActions none`) |
| `policy` with `require` (`authenticated`, `anonymous`, `role`, `group`, `claim … matches` a literal, `subject` or `$context` path, `not`/`and`/`or`/parentheses, a comparison of a read property with `$identity.userName`, continuation lines), inline ```` ```csharp ```` and `file` bodies (with an optional quoted path on `IsWithinCreditLimit`) | Authorization |
| A [`role`](../../Documentation/screenplay/roles.md) declaration for every role the policies require, with a `description`, roles it `carries` (declared, and Cratis Identity's `cratis-identity:access-reader` and `cratis-identity:access-administrator`) and `operator only`; only another `operator only` role may carry `Service` | `FinanceController`, `Service` |
| A [`group`](../../Documentation/screenplay/groups.md) with a description, checked in a policy and supplied by a specification caller's `groups` claim | `FinanceTeam`, `IsFinanceDepartment` |
| Typed specification `parameter`, named `case` and `case.<parameter>` values | StartingDraftsForCustomers |
| `persona` with single-line and fenced descriptions; `given caller as` with a deterministic authenticated witness | Authorization; StartingAnInvoiceDraft |
| `authentication` with named providers | Authorization |
| `audience` and `availability` (`for`, `when`), persona `audience` lines, a module `provide` and `available for` (including `not <Audience>`) / `available when` / `available with` gates, which [decide before `authorize`](../../Documentation/screenplay/availability.md), and an `available` gate on a screen `data` element that narrows what its query allows | Authorization; Auditing |
| A [`rehearsal`](../../Documentation/screenplay/rehearsals.md) with a `description` and a preset that `grants` an audience and `suspends` a module | `Mail-Sandbox` |
| A module `provide` whose value comes from a file (`Provides/CreditCeiling.cs`) and one from an inline `csharp` block: implementation attachments the reference evaluator treats as opaque (ESM v55) | Invoicing |
| `onboarding` with open self-signup, tenant and member invitations, legal terms, an offering and email templates; the sender and mail server are [environment values](../../Documentation/screenplay/environments.md) | Authorization |
| `trigger` with `description`, `file`, typed and untyped values | Triggers |
| `design system` with `modes`, `default theme`, `tokens`, `components` (`parts`, `variant`, `state`), `words` and a `contrast` rule; two `theme`s that `implements` it with `palette`, `values` and per-mode blocks; a `ui profile` that selects a theme | `InvoicingDesign`, `Nordic`, `NordicDark` |
| two `layout`s with `arrangement flow`, `when width compact`, `gap`; two `ui profile`s | Look and shell |
| `toolbar` `button`s with `slice`, `emphasis` and `icon` that invoke State Change slices; the cancel button asks which invoice to cancel with `choose invoiceId from query ListInvoices show invoiceNumber` | `InvoiceList` |
| Outlets of every kind - `actions`, `filters`, `tabs`, `stats` and `navigation` - with `default` items, changed below the template with `extends`/`overrides`, `hide`, `before` and `group` | `List` template, `InvoiceManagement` |
| `sketch`, `mockup` and `image` on a screen; `shows event` and `shows readmodel` in a slice | `InvoiceList` screen; `CancelInvoice` |
| Placement: `fits dialog, drawer, page` on a slice's screen; hooks that `opens dialog`, `opens drawer` and `opens in slot activity`, act `for item`, `runs` a screenless slice with `enabled when` and `confirm`; `show InvoiceDetails by invoiceId from … .selection` in the routed `detail` pane; a `choose from query` picker | `InvoiceManagement`, `SendInvoiceReminder`, `RegisterInvoiceForm` |
| `outlet topbar of navigation` and `outlet sidebar of navigation` in the `AppShell` layout: `logo`, `item` with `title`, `icon`, `target`, `slot` and nested sidebar items | Application navigation |
| `behavior` with `description`, typed and untyped `parameter`s, `order`, `confirm` and nested continuations | Behaviors |
| module `description` (fenced), `authorize`, `on event`, `contribute to`, `outlet sidebar extends` | `module Invoicing` |
| Slot roles and modifiers: `content page routed primary` in `AppShell`, `sidebar pane routed by invoiceId optional` and `main panel` in `MasterDetail`, `detail pane routed by invoiceId optional` and `activity panel optional` in `List`; a component `slot`, `navigate to` with `slot` and `destination slot` | `layout AppShell`, `module Invoicing` |
| `screen template` with `fits slot`, `flow` with `grid`/`span`, `freeform` with `variant`/`place … hidden`, a `contributes` slot; `dialog template` with `on leave` | `module Invoicing` |
| `form` with `populate via query`, `populate from item`, `field … label/from/compose using`, `on submit navigate` by a returned identity, `on change` | `module Invoicing`; `RegisterInvoiceForm` binds the returned `invoiceId`; `TagInvoiceForm` reuses the selected row |
| feature `authorize`, `depends on`, `uses` with arguments, `on <ApplicationTrigger>`, nested features, feature `contribute to` | InvoiceManagement, Adjustments, Payments, Integrations |
| slice `description`, `file` | RegisterInvoice |
| `generate pattern` with UTC segments and checksum, inline `validate checksum`, `generate random`, direct `generate rule` tagged body; generated identity/value fixtures, numeric fixtures, clock, unique constraints and record returns | InvoiceRef, TicketNumber, TenantOrderId; StartInvoiceDraft |
| `generated identifier`, `generated`, record `returns` with inferred/explicit types, `when … for`, generation fixtures and `then returns`; scalar `returns` and `then returns` | StartInvoiceDraft; CancelInvoice |
| inline `produces event`, typed mappings, event `description` and Markdown `documentation`, implicit identifier destination | TagInvoice |
| command `description`, `identifier`, multi-line `authorize`, every validation rule, named-rule `implementation` hints with the existing file link, `severity`, `require`, inline `validate` block, `$strings` messages | RegisterInvoice, CancelInvoice, TagInvoice, ProcessInvoiceBatch, ApplyDiscount |
| `produces` with `for`, `tag`, every mapping source (`$identity.*`, `$context.*`, `$env`, `$strings`, literals, Booleans, lists, expressions); `produces when` with `and`/`or`/parentheses, `contains`, `starts with` | RegisterInvoice, ApplyDiscount, RecordPayment, NotifyCustomerOnInvoiceRegistered |
| `reads … as … by` and `require` over read state (including left-side arithmetic in ESM v70); `reads … message $strings.<key>` naming the refusal when the instance is missing (ESM v64) | RecordPayment, ReserveInvoiceNumber |
| `title … from data`: the invoice number is the detail heading and breadcrumb; "Invoice" stays the fallback (ESM v65 or later) | InvoiceDetails |
| `filter status = "overdue"` under `data … via query`: show overdue invoices using a fixed query argument, preserving the query's own tenant narrowing | InvoiceList |
| `readmodel` with explicit `passive`, consumed only by a command `reads` | InvoiceReservations |
| `sink Reporting for readmodels` at the root and `sink Reporting` in a read model | application root, InvoiceLineReport |
| `service LedgerApi http` with `allow writes` and `operation` lines, and `sink Ledger for readmodels` with an `external` block (`upsert`, `remove`, `read`, `replay`), and an `idempotent` line under a write operation | application root, InvoiceDashboard |
| A `header <Name> secret "<name>"` and a `body <property> secret "<name>"` line that take a value from a stored secret (`{key}` in the name for one secret per instance), and a `managed identity scope "<scope>" client "<id>"` line on `service LegacyInvoicingApi http` | application root |
| `response`, `paging` and `pages` settings of a `source api` capture | LegacyInvoiceCapture |
| Pending `handler implementation` with hint and unconditional `produces`; attached inline/file handlers; `concurrency` | ApplyLateFee (ESM v23 result contract), ProcessInvoiceBatch, ArchiveOldInvoices, RegisterInvoice |
| `event` with `generation 2`, `file`, `tag` (name, string, `$env`, `$context`), an `@tag` escaped property | RegisterInvoice, TagInvoice |
| `constraint` with `unique … on`, a composite `unique a, b on`, `unique event`, `released by`, `ignore casing`, `message` | RegisterInvoice, RecordPayment |
| `readmodel` with `description` and `file`; `query` with `observable`, `by`/`filter … from`, `scoped to identity`/`global`, `performer` in ```` ```sql ````, ```` ```csharp ```` and `file` | InvoiceList, InvoiceLineReport, ExchangeRates, MyInvoices, CreditStatus |
| Query `tone` with application calendar and status column | InvoiceList computes the due-state words and row emphasis; two clock fixtures cross local midnight. |
| `projection` with `file`, `sequence`, `every`/`exclude children`, `all`, `from A, B`, `from … key … update only`, inline and block keys, a composite `key`, `parent`, `join` with `automap`/`no automap`, `children` with `sort by`, `nested`, `clear with`, `remove with`, `remove via join`, `set … to`, `set once`, `clear`, `increment`/`decrement`/`count`/`add`/`subtract`, templates, `$eventSourceId`, `$eventContext`, `$causedBy` | InvoiceList, InvoiceDetails, InvoiceLineReport, InvoiceDashboard, InvoiceBalances, SystemActivity |
| projection `variant`s with `enters on` and a shared handler | CollectionsBoard |
| `reducer` with inline and `file` rules | InvoiceAging |
| `screen` at all three levels: intent (`data`, `action`, `label`, `navigate to`), structure (`template`, slots, `section`, `title`, `table`, `summary`, `on row-click`) and inline ```` ```react ````/```` ```html ````/```` ```typescript ````; a `file` screen | every state change and state view slice |
| guarded interaction: block-form `when item.status …` and `otherwise` selecting an action list | InvoiceList — double click opens editing only for a draft; InvoiceDetails — click opens cancellation only for a draft |
| guarded screen action: label header, `when item.status … execute`, explicit `with … from` and `otherwise hidden` | CancelInvoiceScreen — cancellation is offered only for a draft |
| interactions: `on load`, `enter`, `click`, `double click`, `select`, `submit`, `change`, `leave`, `interval`, `event … where`; `execute`, `navigate to`/`back`, `open dialog … with … from`, `close dialog`, `refresh`, `set`, `notify`, `confirm`, `raise`; `on success`/`failure`/`result` | InvoiceList, InvoiceLineDetail, ChangeInvoiceStatus, CollectionsBoard, behaviors |
| `on refused by validation` with branch `produces` and `$refusal.reason`/`$refusal.message` | PaymentReconciler |
| `reaction` with `when` an event, `Startup`, a declared trigger; `every`; `at`, `at … on Monday`, `at … on day 1`; trigger values, `reads`, `produces`, `invokes`, `where`, inline and `file` bodies | Automation and Translate slices |
| `direction outbound`, a `public event`, and an event-target `projection` that folds private events into it | InvoiceSentPublication; the inbound half (`direction inbound`, an event `from "origin"`, `source events`) is in the Commerce sample's ReceiveCarrierDispatches, because Invoicing's `all` projection would consume any foreign event |
| `capture` with `source`, `key`, `map`/`translate`/`split`/templates, `append` with `tag` and every `when` form, `children`, `nested`; `direction inbound`; the reaction to the event a capture appends is its own Automation slice | LegacyInvoiceSync, MarkInvoicePaidFromLegacyPayment |
| `specification` with `file`, `given caller`, `given clock`, `given <Event> for`, `given readmodel`, `given capture`, `when <Command> for`, `when append`, `when redelivered`, `then no events`, `when clock`, `when trigger`, `when capture`, `when query`, `then events in any order`, `then <Event> for`, `then readmodel exactly`, `then no readmodel`, `then query` with `arguments`/`result`, `then result exactly`, `then no result`, `then error` with and without a message, `then denied` | throughout |
| `example` with structured values, indented and inline overrides | RegisterInvoice: `AcmeInvoice` supplies repeated command inputs without hiding the caller or outcome |
| `seed` - two blocks | bottom of the file |

`IsAuthenticated` requires only authentication. The module's `IsPerson` policy also excludes the `Service` role and an `actorKind` claim matching `service`. `RejectingAServiceRegisteringAnInvoice` demonstrates a denial even when that service holds the `InvoiceManager` role.

## Specifying what is not a command

Automation and translate slices are driven by time, by application triggers and by capture source records, and the specifications say so:

- `IgnoringAZeroValuePayment` asserts with `then no events` that nothing follows the appended payment.
- `RecoveringAnUndeliveredOverdueReminder` redelivers an existing fact to one observer with `when redelivered`.
- `IssuingTheWeeklyDigestOnMondayMorning` lets the clock reach Monday 07:30 with `when clock`.
- `SynchronizingWhenSomeoneAsks` fires the `BillingDirectorySyncRequested` trigger with `when trigger`.
- `SeeingAnInvoicePaidInTheLegacySystem` hands the legacy capture the record as it was (`given capture`) and as it is now (`when capture`).
- `given clock` fixes when a scenario happens, so `CancellingAnInvoiceWithARefund` can assert the `cancelledAt` mapped from `$context.occurred`.
- `ExchangeRates`, `CreditStatus` and the auditor denial perform their query with `when query` and assert `then result`, `then no result` or `then denied`.

`RegisterInvoice` retains the existing `BeUnusedInvoiceNumber` file selection inside an `implementation` wrapper:

```screenplay
invoiceNumber rule BeUnusedInvoiceNumber message "Invoice number is already in use"
  implementation
    hint "Preserve the existing invoice-number acceptance criteria"
    file Validations/BeUnusedInvoiceNumber.cs
```

This excerpt belongs inside the command's `validate` block. Its hint records guidance without changing the predicate contract or claiming that the selected code ran. The referenced implementation files are not included in this syntax showcase.

`Payments` declares `depends on InvoiceManagement`: it reads invoice state and reacts to invoice events from that feature. The declaration documents that boundary for authoring checks; it does not change execution or slice order.

`StartInvoiceDraft` creates a draft with a generated invoice identity and receipt and returns both only on acceptance. Its specification supplies deterministic UUID fixtures separately from `customerId`, then asserts the fact and response. `CancelInvoice` returns the cancelled invoice identity as a scalar. These constructs select ESM v7; generated values are not request/form inputs and give no retry or idempotency guarantee. `RegisterInvoice` also returns its invoice identity: `RegisterInvoiceForm` resolves it in `on submit navigate to InvoiceDetails by invoiceId`. Compilers and editors recognize returned names in successful UI continuations; renderers still own runtime value binding.

The cancellation row-click in `InvoiceDetails` opens `CancelInvoiceScreen` with `invoiceId` before input. That screen's guarded cancellation button reads the invoice's status and binds its identity explicitly, without navigating to its own input screen after execution. The guard offers an action; it does not authorize it or satisfy `CancelInvoice`'s validation. Remaining inputs come from the renderer. Guarded actions are syntax and renderer contracts, not executable-model assertions; downstream renderer support is required.

`RegisterInvoice` leaves the `InvoiceRegistered.total` field optional instead of calling a host-language function in its event mapping. Mappings do not run such calls; the [raw-expression fixture](../../Documentation/screenplay/fixtures/raw-expression.play) and [PLAY1220](../../Documentation/screenplay/diagnostics.md#raw-expressions) describe that boundary.

## Parsed is not executable

This document is a showcase of the language, not of what runs today. The
[preview constructs](../../.cratis/ai/rules/project/samples.md#preview-constructs) stay in dedicated fixtures
because they refuse the whole model before binding. Other syntax kinds covered by focused, tested fixtures
are pinned in `when_holding_invoicing_to_the_language`. This document compiles with no errors or warnings, but much
of it is outside what the executable semantic model admits. `SystemActivity` uses `include unmatched joins`
to count `InvoicePaid` even if there is no existing activity row to hold the payment timestamp. The binder
refuses this directive with `PLAY0268` (Cratis/Screenplay#1604). Other examples include imported events,
reducers, performers, list queries, attached handlers, command `reads`, `pii` concepts and code policies. The `displayLabel`
string template in the `InvoiceDetails` projection now binds as a text assignment in ESM v68.
Clocks, triggers, captures and reactions are admitted as ESM v6 by
[decision 0022](../../decisions/0022-esm-v6-time-triggers-captures-and-reactions-in-specifications.md), but
because the document as a whole does not bind, the reference specification runner can not execute most of
these specifications here. Direct-producing reactions with `reads` also refuse binding rather than
silently discarding unprotected decisions. Focused executable clock, reaction, trigger and capture
vectors live in `ReactionsCorpus.V6`; full-sample syntax compilation is not reference-execution admission.
For a model whose
core specifications do run, see [Library](../Library).

## Verify

```bash
screenplay --warnaserror Samples/Invoicing
# or, from a clone of this repository
dotnet run --project Source/DotNET/Tool -- --warnaserror Samples/Invoicing
```

`dotnet test` runs the same check for every sample in `for_Samples/when_compiling_the_samples`.

`ListOverdueInvoices` and `ListDormantInvoices` show fixed query row filters (ESM v71): the overdue list uses the local due date, and the dormant list applies a cutoff to the last activity instant. `ListOverdueInvoices` selects the accountant's trusted time zone with `calendar from $context.accountantTimeZone` (ESM v72). Its specification sets that member with `given time zone` to check the result at local midnight. The filters are not caller parameters.

Collection-call scheduling illustrates interval constraints (ESM v73): each booking is its own event source, and `per accountantId` groups competing bookings. The specifications show half-open boundaries, clearance buffers, rescheduling, and cancellation. Review periods show Date endpoints.

The invoice list toolbar opens the existing `InvoiceDetails` screen over the list as a dialog. The `details` item takes `invoiceId` from the grid’s selected invoice. Double-clicking a non-draft row opens the same dialog through an interaction, passing that row’s `invoiceId`. Double-clicking a draft still opens the edit dialog template.
