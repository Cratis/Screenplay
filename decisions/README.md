# Decision records

| ID | Title | Status | Stage | Decided | Decider |
| --- | --- | --- | --- | --- | --- |
| [0001](0001-chronicle-runtime-semantic-authority.md) | Use Chronicle's runtime meaning for portable executable semantics | accepted | implemented | 2026-09-24 | Sindre Alstad Wilting |
| [0002](0002-implementation-attachments-envelope-and-reducer-role.md) | Implementation attachments: envelope first, reducer transitions as the first role | accepted | none | 2026-09-24 | Sindre Alstad Wilting |
| [0003](0003-decision-consistency-for-command-reads.md) | Decision consistency for command reads | accepted | none | 2026-09-24 | Sindre Alstad Wilting |
| [0004](0004-admission-and-governance-of-portable-executable-semantics.md) | Admission and governance of portable executable semantics | accepted | none | 2026-09-24 | Sindre Alstad Wilting |
| [0005](0005-policy-predicates-as-an-implementation-attachment-role.md) | Policy predicates as an implementation attachment role, composed in authored order | accepted | implemented | 2026-09-24 | Sindre Alstad Wilting |
| [0006](0006-reaction-triggers-declare-reads.md) | Reaction triggers declare the views they decide from with reads | accepted | implemented | 2026-09-24 | Sindre Alstad Wilting |
| [0007](0007-affected-read-model-instances.md) | Which read-model instances an event affects follows Chronicle's keys and joins | accepted | implemented | 2026-09-24 | Sindre Alstad Wilting |
| [0008](0008-one-data-subject-per-event.md) | Personal data in an event belongs to one subject | accepted | none | 2026-09-24 | Sindre Alstad Wilting |
| [0009](0009-external-event-origin-and-translation-slices.md) | External events declare their origin; translating them is a Translate slice | accepted | none | 2026-09-24 | Sindre Alstad Wilting |
| [0010](0010-query-paging-ordering-and-live-delivery.md) | Queries: page-number paging, one sort field, change-set live delivery, unordered by default | accepted | none | 2026-09-24 | Sindre Alstad Wilting |
| [0011](0011-event-generations.md) | Event generations are declared in full, each succeeding the one before | accepted | implemented | 2026-09-24 | Sindre Alstad Wilting |
| [0012](0012-typed-context-descriptor-and-command-handler-role.md) | A language-neutral typed-context descriptor, then command handlers as the next role | accepted | implemented | 2026-09-24 | Sindre Alstad Wilting |
| [0013](0013-equivalence-for-screenplay-code-round-trips.md) | What "equivalent" means for Screenplay and code round trips | accepted | none | 2026-09-24 | Sindre Alstad Wilting |
| [0014](0014-diagnostic-repairs-are-typed-workspace-proposals.md) | Diagnostic repairs are typed workspace proposals | accepted | implemented | 2026-09-24 | Sindre Alstad Wilting |
| [0015](0015-event-generations-in-the-executable-model.md) | Event generations in the executable model | accepted | implemented | 2026-09-25 | Sindre Alstad Wilting |
| [0016](0016-exporting-the-executable-model-over-mcp.md) | Exporting the executable model over MCP | accepted | implemented | 2026-09-25 | Sindre Alstad Wilting |
| [0017](0017-map-declared-decision-reads-to-chronicle-decision-reads.md) | Map declared decision reads to Chronicle decision reads | accepted | none | 2026-09-28 | Sindre Alstad Wilting |
| [0018](0018-provider-identifiers-and-portable-default-tenant.md) | Use provider-generated identifiers in code bodies and keep the portable default tenant | accepted | implemented | 2026-09-26 | Sindre Alstad Wilting |
| [0019](0019-publish-the-context-family-separately.md) | Publish the context family in a slim package with compiler type forwarding | accepted | implemented | 2026-09-26 | Sindre Alstad Wilting |
| [0020](0020-keyed-read-model-absence-in-esm-v5.md) | Admit keyed read-model absence assertions in ESM v5 | accepted | none | 2026-09-26 | Sindre Alstad Wilting |
| [0021](0021-commands-produce-events-operations-and-responses.md) | Commands produce events, operations and responses | superseded | none | 2026-09-28 | Sindre Alstad Wilting |
| [0022](0022-esm-v6-time-triggers-captures-and-reactions-in-specifications.md) | Admit clocks, application triggers, capture records and reactions into specifications as ESM v6 | accepted | implemented | 2026-10-02 | Einar Ingebrigtsen |
| [0023](0023-command-production-model.md) | Model command productions and allocate their ESM versions | accepted | none | 2026-10-02 | Sindre Alstad Wilting |
| [0024](0024-exact-numeric-source-mode.md) | Exact numeric source mode and its ESM admission | proposed | none | — | — |
| [0025](0025-allocate-esm-v7-to-responses-and-number-later-versions-at-admission.md) | Allocate ESM v7 to generated values and responses, and number later versions at admission | accepted | none | 2026-10-07 | Sindre Alstad Wilting |
| [0026](0026-generated-values-and-command-responses-in-esm-v7.md) | Admit generated values and command responses as ESM v7 | accepted | none | 2026-10-06 | Sindre Alstad Wilting |
| [0027](0027-policy-negation-joins-esm-v7.md) | Admit policy negation as a byte-preserving ESM v7 extension | accepted | implemented | 2026-10-07 | Sindre Alstad Wilting |
| [0028](0028-declared-module-and-feature-dependencies.md) | Let modules and features declare what they depend on, checked against the inferred graph | accepted | none | 2026-10-07 | Sindre Alstad Wilting |
| [0029](0029-guarded-screen-action-renderer-contract.md) | Select guarded screen commands in authored order without authorization fall-through | accepted | none | 2026-10-07 | Sindre Alstad Wilting |
| [0030](0030-reaction-refusals-and-redelivery.md) | Reaction refusal handling and redelivery specifications | accepted | implemented | 2026-10-07 | Sindre Alstad Wilting |
| [0031](0031-event-source-and-stream-in-specifications.md) | State the event source and stream of specification events with the command route's own lines | accepted | none | 2026-10-07 | Sindre Alstad Wilting |
| [0032](0032-expand-typed-specification-examples-in-the-front-end.md) | Expand typed specification examples in the front end | accepted | none | 2026-10-07 | Sindre Alstad Wilting |
| [0033](0033-composite-event-stream-ids.md) | Declare composite event stream ids as named parts and encode them with an escaped separator | accepted | none | 2026-10-08 | Sindre Alstad Wilting |
| [0034](0034-sensitive-means-operational-secret.md) | Treat sensitive values as operational secrets, not personal data | accepted | implemented | 2026-10-08 | Sindre Alstad Wilting |
| [0035](0035-keep-model-reasoning-as-report-only-metadata.md) | Keep model reasoning as report-only authoring metadata | accepted | implemented | 2026-10-08 | Sindre Alstad Wilting |
| [0036](0036-admit-event-sources-streams-and-command-routes.md) | Admit event sources, streams and command routes into the executable model, with specification routes and composite stream ids | accepted | none | 2026-10-08 | Sindre Alstad Wilting |
| [0037](0037-routes-in-redelivery-locators-and-specification-examples.md) | State routes in redelivery locators and in typed specification examples with the existing route lines | accepted | none | 2026-10-08 | Sindre Alstad Wilting |
| [0038](0038-move-logical-subtrees-with-identity-continuity.md) | Move logical slices and features across parents with identity and behavior continuity | accepted | none | 2026-10-08 | Sindre Alstad Wilting (delegated to the implementing agent's recommendation) |
| [0039](0039-publish-a-machine-readable-screenplay-contract.md) | Publish a machine-readable Screenplay contract | accepted | implemented | 2026-10-08 | Sindre Alstad Wilting (delegated to the implementing agent's recommendation) |
| [0040](0040-description-on-concepts-rules-and-ui.md) | Accept body-line descriptions on concepts, policies, constraints, projections, screens and forms | accepted | implemented | 2026-10-08 | Sindre Alstad Wilting |
| [0041](0041-personal-data-secrets-and-processing-purposes.md) | Mark personal data and secrets on concepts, and declare processing purposes once | accepted | none | 2026-10-08 | Sindre Alstad Wilting |
| [0042](0042-persona-callers-in-specifications.md) | Expand persona callers in specifications and check persona coverage on request | accepted | none | 2026-10-08 | Sindre Alstad Wilting |
| [0043](0043-reaction-identity-runs-as.md) | Declare the system identity under which a reaction's invoked commands run | accepted | implemented | 2026-10-08 | Sindre Alstad Wilting |
| [0044](0044-evolve-event-properties-through-mcp.md) | Add, rename and remove a property along its mapping chain through a planned proposal, with an explicit event-evolution choice | accepted | none | 2026-10-08 | Sindre Alstad Wilting |
| [0045](0045-model-notes-sidecar.md) | Record questions, tasks and notes against model elements in a committed sidecar outside the semantic model | accepted | none | 2026-10-08 | Sindre Alstad Wilting |
| [0046](0046-specification-case-tables.md) | Run one specification over named cases, expanded in the front end | accepted | none | 2026-10-08 | Sindre Alstad Wilting |
| [0047](0047-data-subject-mark-on-event-properties.md) | Mark an event's data subject with a trailing subject modifier on a property (phase 1) | accepted | none | 2026-10-08 | Sindre Alstad Wilting |
| [0048](0048-guarded-on-bindings.md) | Select whole interaction action lists with ordered item conditions | accepted | none | 2026-10-08 | Sindre Alstad Wilting |
| [0049](0049-public-events-and-translation-direction.md) | Mark public events, state their origin as an opaque quoted store name, and give Translate slices a direction | accepted | none |  |  |
| [0050](0050-public-event-execution-semantics.md) | Define the executable meaning of public events, outbound translation, event targets and reaction results | accepted | none | 2026-10-09 | Einar Ingebrigtsen |
| [0051](0051-admit-public-events-as-esm-v9.md) | Admit public events, translation direction, event-target projections and event-source captures as ESM v9 | accepted | none | 2026-10-09 | Einar Ingebrigtsen |
| [0052](0052-identity-details-as-authoring-metadata.md) | Declare one caller detail shape as authoring metadata before executable admission | accepted | implemented | 2026-10-09 | Sindre Alstad Wilting |
| [0053](0053-public-structural-model-comparison.md) | Share typed structural model comparison from the Screenplay library | accepted | implemented | 2026-10-10 | Sindre Alstad Wilting |
| [0054](0054-concept-generation-strategies-and-freshness.md) | Declare how a concept generates its values, and refuse a generated value that is not fresh (V21 phase-3 admission; generated secrets pending) | accepted | none | 2026-10-11 | Sindre Alstad Wilting |
| [0060](0060-declare-read-model-keys-and-bind-lookups-by-name.md) | Declare read-model keys on properties and supply every key part by name in lookups | accepted | implemented | 2026-10-10 | Sindre Alstad Wilting |
| [0061](0061-per-production-route-overrides.md) | Replace the command route per event production | accepted | implemented | 2026-10-10 | Sindre Alstad Wilting |
| [0062](0062-observer-source-and-stream-filters.md) | Filter reactions and reducers by event source and stream | accepted | implemented | 2026-10-10 | Sindre Alstad Wilting |
| [0063](0063-admit-production-routes-and-observer-filters-as-esm-v10.md) | Join the claimed unreleased ESM v10 with production routes and observer filters | accepted | implemented | 2026-10-10 | Sindre Alstad Wilting |
| [0064](0064-exact-number-literals-claim-esm-v11.md) | Claim ESM v11 for exact Double-mode number literal lowering | accepted | implemented | 2026-10-11 | Sindre Alstad Wilting |
| [0065](0065-explicit-enum-member-numbers.md) | Give enum members optional explicit numbers, all or none, and carry them in a later ESM version | accepted | implemented | 2026-10-11 | Sindre Alstad Wilting |
| [0066](0066-published-esm-versions-are-frozen.md) | Freeze an ESM version when any package exposing it is published | accepted | implemented | 2026-10-11 | Sindre Alstad Wilting |
| [0067](0067-report-every-selected-event-property-evolution.md) | Report every explicitly selected event property evolution in one generations array | accepted | none | 2026-10-11 | Sindre Alstad Wilting |
| [0068](0068-admit-concept-compliance-markers-as-esm-v13.md) | Admit concept compliance markers into the executable model as ESM v13 | accepted | implemented | 2026-10-12 | Sindre Alstad Wilting |
| [0069](0069-admit-equality-query-filters-as-esm-v14.md) | Admit caller-supplied equality query filters into the executable model as ESM v14 | accepted | implemented | 2026-10-12 | Sindre Alstad Wilting |
| [0070](0070-derive-event-mutability-from-an-admitted-release-baseline.md) | Derive event mutability from an admitted release baseline committed beside the identity catalog | accepted | none | 2026-10-13 | Sindre Alstad Wilting |
| [0071](0071-whitespace-only-text-does-not-satisfy-not-empty.md) | Whitespace-only text does not satisfy `not empty` | accepted | implemented | 2026-10-13 | Sindre Alstad Wilting |
| [0072](0072-query-arguments-are-validated-against-concept-rules.md) | Query arguments are validated against their concept rules, and a violation is a rejection | accepted | none | 2026-10-13 | Sindre Alstad Wilting |
| [0073](0073-reserve-the-stored-event-stream-name-all.md) | Reserve the stored event stream name All | accepted | none | 2026-10-13 | Sindre Alstad Wilting |
| [0074](0074-admit-no-event-assertions-and-redelivery-before-refusal-branches.md) | Admit explicit no-event assertions and redelivery before reaction refusal branches | accepted | none | 2026-10-13 | Sindre Alstad Wilting |
| [0075](0075-carry-the-stored-event-type-name-in-the-executable-model.md) | Carry the stored event type name in the executable model | accepted | none | 2026-10-13 | Sindre Alstad Wilting |
| [0076](0076-declare-the-validation-gate-in-a-model-root-file.md) | Declare the validation gate in an authored screenplay.json at the model root | accepted | implemented | 2026-10-14 | Sindre Alstad Wilting |
| [0077](0077-present-consumed-public-events-to-captures-over-events.md) | Present a consumed public event to a capture over events as the event itself, and fold it into per-key state as Chronicle does | accepted | implemented | 2026-10-14 | Sindre Alstad Wilting |
| [0078](0078-opt-into-atomic-reaction-production-batches.md) | Opt into atomic reaction-production batches without changing existing models | accepted | implemented | 2026-10-15 | Sindre Alstad Wilting |
| [0079](0079-warn-when-a-directionless-translate-slice-reacts-to-its-own-capture.md) | Warn when a directionless Translate slice reacts to an event its own capture appends | accepted | implemented | 2026-10-15 | Sindre Alstad Wilting |
| [0080](0080-treat-the-first-record-of-a-key-in-a-record-capture-as-added-only.md) | Treat the first record of a key in a record capture as added only, as Chronicle does | accepted | implemented | 2026-10-15 | Sindre Alstad Wilting |
| [0081](0081-choose-the-active-sample-data-pack-once-in-the-ui-profile.md) | Choose the active sample data pack once in the ui profile | accepted | implemented | 2026-10-15 | Einar Ingebrigtsen |
| [0082](0082-admit-a-described-command-handler-as-a-pending-implementation-requirement.md) | Admit a described command handler as a pending implementation requirement with a fixed result contract | accepted | none | 2026-10-15 | Sindre Alstad Wilting |
| [0083](0083-bind-the-generation-context-per-language-target.md) | Bind the version-1 generation context to each language target's native type | accepted | none | 2026-10-15 | Sindre Alstad Wilting |
| [0084](0084-define-matches-patterns-as-a-portable-linear-dialect.md) | Define matches patterns as a portable linear dialect and evaluate them without a timeout | accepted | none | 2026-10-15 | Sindre Alstad Wilting |
| [0085](0085-admit-protected-command-reads-through-an-explicit-preamble.md) | Admit protected command reads in the next ESM version through an explicit preamble | accepted | none | 2026-10-15 | Sindre Alstad Wilting |
| [0086](0086-give-diagnostics-named-typed-arguments-declared-per-code.md) | Give diagnostics named, typed arguments declared per code | accepted | none | 2026-10-16 | Sindre Wilting (delegated to the L0 coordinator) |
| [0087](0087-admit-chronological-date-and-datetime-ordering-in-command-conditions.md) | Admit chronological Date and DateTime ordering in command conditions and record the receipt clock rule | accepted | none | 2026-10-16 | Sindre Wilting (delegated to the L0 coordinator) |
| [0088](0088-admit-composite-read-model-keys-into-the-executable-model.md) | Admit composite read-model keys into the executable model as flat key parts | accepted | none | 2026-10-16 | Sindre Wilting (delegated to the L0 coordinator) |
| [0089](0089-expose-the-reference-evaluators-decide-commit-split-to-hosts.md) | Expose the reference evaluator's decide/commit split to hosts and publish protected-read race vectors | accepted | none | 2026-10-16 | Sindre Wilting (delegated to the L0 coordinator) |
| [0090](0090-admit-uuid-equality-in-command-conditions.md) | Admit Uuid equality in command conditions | accepted | none | 2026-10-16 | Sindre Wilting (delegated to the L0 coordinator) |
| [0091](0091-protected-reads-treat-keys-the-event-store-refuses-as-missing.md) | Protected reads treat keys the event store refuses as missing | superseded | none | 2026-10-17 | Sindre Wilting (delegated to the L0 coordinator) |
| [0092](0092-the-language-is-frozen-at-esm-v28.md) | The language is frozen at ESM v28 | superseded | none | 2026-10-17 | Sindre Wilting (delegated to the L0 coordinator) |
| [0093](0093-give-containers-identities-before-the-model-binds.md) | Give applications, modules, features and slices identities before the model binds | accepted | none | 2026-10-17 | Sindre Wilting (delegated to the L0 coordinator) |
| [0094](0094-report-enum-numeric-identity-changes-in-model-comparison.md) | Report enum numeric identity changes in model comparison | accepted | none | 2026-10-18 | Sindre Wilting (delegated to the L0 coordinator) |
| [0097](0097-a-performer-query-is-an-opaque-read-not-a-refusal.md) | A performer query is an opaque read, not a refusal of the application | proposed | none | — | — |
| [0098](0098-admit-the-constructs-the-acme-commerce-sample-is-blocked-on.md) | Admit the constructs the Acme Commerce sample is blocked on (exception to the freeze) | accepted | none | 2026-10-18 | Einar (owner) |
| [0099](0099-trace-lineage-reports-hops-as-a-paged-tree-with-closed-break-statuses.md) | The lineage report pages hops as a tree with closed roles and break statuses | proposed | none | — | — |
| [0100](0100-retain-notation-conventions-and-park-readable-alternatives.md) | Retain Screenplay's notation conventions and park readable alternatives | accepted | none | 2026-10-19 | Sindre Wilting |
| [0101](0101-a-given-without-an-event-source-belongs-to-the-event-source-the-specification-acts-on.md) | A given without an event source belongs to the event source the specification acts on | accepted | implemented | 2026-10-19 | Sindre Wilting (delegated to the L0 coordinator) |
| [0102](0102-move-a-declaration-between-slices.md) | Move a single declaration between slices, carrying the specifications that cover only it | accepted | none | 2026-10-18 | woksin |
| [0103](0103-admit-the-anonymous-policy-condition-in-esm-v31.md) | Admit the anonymous policy condition in ESM v31 (exception to the freeze) | accepted | none | 2026-10-19 | Sindre Wilting (delegated to the L0 coordinator) |
| [0104](0104-show-csharp-completeness-verdicts-in-vscode.md) | Show the C# completeness verdicts in VS Code through the repair bridge | accepted | none | 2026-10-19 | Sindre Wilting (delegated to the L0 coordinator) |
| [0105](0105-lift-the-screenplay-language-freeze.md) | Lift the Screenplay language freeze | accepted | none | 2026-10-22 | woksin |
| [0106](0106-the-application-calendar-and-clock-operands.md) | The application calendar and clock operands `today` and `now` | accepted | none | 2026-10-23 | L0 (delegated by woksin) |
| [0107](0107-admit-today-and-now-in-command-conditions.md) | Admit `today` and `now` in command conditions | accepted | none | 2026-10-23 | L0 (delegated by woksin) |
| [0108](0108-admit-query-where-predicates-with-clock-operands.md) | Admit fixed query `where` predicates with clock operands | accepted | none | 2026-10-23 | L0 (delegated by woksin) |
| [0109](0109-live-answers-follow-the-clock.md) | A live answer that reads the clock follows the clock | accepted | none | 2026-10-23 | L0 (delegated by woksin) |
| [0110](0110-explicit-action-subjects-and-selection.md) | Actions name their subject explicitly, and selection is separate from visibility | proposed | none | — | — |
| [0111](0111-explicit-reference-choice-for-identifier-inputs.md) | A reference input chooses from a declared query; defaults are declared once | accepted | none | 2026-10-23 | L0 (delegated by woksin) |
| [0112](0112-screen-title-and-shared-fallback-naming-rule.md) | A top-level `title` is the screen title, and names fall back through one shared rule | proposed | none | — | — |
| [0113](0113-performer-bodies-are-rendered.md) | Performer bodies are rendered, with a documented typed context | proposed | none | — | — |
| [0114](0114-events-capture-keys-by-event-source.md) | Let an events capture key by its event source (ESM v33) | accepted | implemented | 2026-10-24 | Sindre Alstad Wilting (delegated repository acceptance) |
| [0115](0115-a-specification-runs-its-own-slice-only.md) | A specification runs its own slice only, and states the commands its reactions invoke (ESM v34) | accepted | implemented | 2026-10-25 | Einar Ingebrigtsen |
| [0118](0118-unknown-preserving-esm-admission.md) | Opt-in unknown-preserving ESM admission and minor allocation | accepted | none | 2026-10-26 | L13 (owner orchestration) |
| [0119](0119-admit-command-handlers-that-declare-possible-events.md) | Admit command handlers that declare a set of possible events (handler result contract v2, ESM v35) | accepted | none | 2026-10-29 | owner orchestration (delegated owner acceptance) |
| [0120](0120-live-performer-binding-contract.md) | Live performers bind a whole-collection stream (ResultVersion 2) | accepted | implemented | 2026-10-29 | woksin (Q-136, delegated through L0) |
| [0121](0121-reaction-effect-and-snapshot-performer-provider-contracts.md) | Reaction-effect and snapshot-performer provider contracts on the body-execution seam (#1099 S6) | accepted | implemented | 2026-10-30 | woksin (delegated through L0) |
| [0122](0122-information-diagnostics-for-redundant-spellings.md) | Report redundant key braces and implicit authorization conjunction as Information | accepted | none | 2026-10-19 | woksin (delegated, L0) |
| [0123](0123-store-backed-sequences-through-a-chronicle-allocator.md) | Store-backed sequences through a Chronicle allocator (design only, no gapless guarantee) | proposed | none | — | proposed by L73 for woksin's review (Q-168) |
| [0124](0124-state-machines-and-workflows-esm-v36.md) | Admit state machines and workflows (ESM v36) | accepted | implemented | 2026-11-01 | Einar Ingebrigtsen (requested in #1118 and #1119) |
| [0125](0125-explicit-synthetic-caller-identity-fixtures.md) | Supply a specification's audit identity through an explicit `given identity` fixture, separate from the caller | proposed | none | — | proposed by L58 for woksin's review; ESM v85 admission |
| [0126](0126-durable-per-item-reaction-fan-out.md) | Fan a reaction out over a collection with durable per-item completion (at-least-once) | proposed | none | — | direction by woksin on 2026-10-30; detailed contract proposed |
| [0127](0127-storylines-across-slices-as-their-own-construct.md) | Scenarios: ordered steps across slices as their own feature-level construct | proposed | none | — | Direction by woksin on 2026-10-30; detailed contract proposed |
| [0128](0128-caller-aware-screens-are-report-only-first.md) | Caller-aware screens: report element availability per persona, never enforce or render it | proposed | none | — | Direction by woksin on 2026-10-30; detailed contract proposed |
| [0129](0129-opt-in-explicit-event-generations-in-projections.md) | Projections and read models may opt in to explicit per-reference event generations; bare names keep their meaning | accepted | none | 2026-10-29 | woksin (ruling on #642) |
| [0130](0130-value-predicates-alongside-capture-change-guards.md) | Capture `when` guards gain value predicates alongside the existing change guards; backticks are deprecated only after a verified repair | accepted | none | 2026-10-29 | woksin (ruling on #955) |
| [0131](0131-selection-bound-panes-use-native-named-selection-sources.md) | Selection-bound panes use native named selection sources | accepted | none | 2026-10-30 | woksin (ruling and refinement on #684) |
| [0132](0132-application-declared-typed-context-members.md) | Applications declare typed-context members, starting with time-zone members, published as sidecar revision 3 | accepted | none | 2026-11-02 | woksin (Q-220, delegated through L0) |
| [0133](0133-derive-hash-sha256-over-utf8-text.md) | `derive` hashes with SHA-256 over UTF-8 text, as lowercase hex, for high-entropy secrets and fingerprints | accepted | none | 2026-11-03 | woksin (delegated through L0) |
| [0134](0134-per-language-implementation-alternatives.md) | A member carries at most one implementation body per language, written as sibling payloads | accepted | none | 2026-11-01 | woksin (direction accepted on #1086; syntax decided under delegated orchestration) |
| [0135](0135-passive-read-models-are-realization-metadata.md) | Passive read models are an explicit realization choice outside portable ESM | accepted | none | 2026-11-02 | Accepted Screenplay#1129 implementation plan (delegated) |
| [0136](0136-collection-sample-values-are-explicit-nested-rows.md) | Collection sample values are explicit nested pack rows | accepted | none | 2026-11-04 | woksin (decision comment on #1000) |
| [0137](0137-admit-event-subject-lineage-as-esm-v39.md) | Admit event subject lineage into the executable model (ESM v39, opt-in until Stage supports it) | proposed | none | — | — |
| [0138](0138-graphs-and-graph-projections-esm-v38.md) | Admit property graphs and graph projections (ESM v38) | accepted | none | 2026-11-05 | Einar Ingebrigtsen (requested in Cratis/Screenplay#1159 and #1160) |
| [0139](0139-graph-reads-collection-iteration-and-event-context-esm-v40.md) | Read a graph with a typed path match, iterate event collections, give graph specifications event context (ESM v40) | accepted | none | 2026-11-06 | Einar Ingebrigtsen (approved in conversation on #1169, #1170 and #1171) |
| [0140](0140-graph-foreach-esm-v41.md) | Run a graph projection handler once per item of an event collection (ESM v41) | accepted | none | 2026-11-06 | Einar Ingebrigtsen (approved in conversation on #1170) |
| [0141](0141-development-users-declared-in-the-model.md) | Declare development and test users in the model with `user ... as <Persona>` | accepted | none | 2026-11-07 | Einar Ingebrigtsen (approved in conversation) |
| [0142](0142-slots-with-roles-screenplay-6.md) | Every region content is placed in is a slot, with an optional role (Screenplay 6) | proposed | none | — | — |
| [0143](0143-outlets-are-item-lists-screenplay-6.md) | An item list a template offers is an outlet that lower levels inherit, extend or override (Screenplay 6) | proposed | none | — | — |
| [0144](0144-placement-hooks-and-bindings-screenplay-6.md) | A slice's screen says where it fits, and a hook opens or runs it (Screenplay 6) | proposed | none | — | — |
| [0145](0145-design-system-and-themes-screenplay-6.md) | One design system per application, implemented by themes (Screenplay 6) | proposed | none | — | — |
| [0146](0146-sinks-are-realization-metadata.md) | Named sinks for read models and graphs are realization metadata outside portable ESM | accepted | none | 2026-11-08 | Accepted Screenplay#1182 design (delegated) |
| [0147](0147-stack-neutral-api-and-ui-contracts.md) | The HTTP API and the screens are stack-neutral contracts derived beside the executable model | proposed | none | — | — |
| [0148](0148-storylines-and-two-way-value-lineage.md) | Name ordered paths through a model with `storyline`, and trace a value's lineage both ways from any property or screen field | accepted | none | 2026-11-09 | Accepted Screenplay#1189 and Screenplay#1190 (delegated) |
| [0149](0149-screens-in-the-executable-model.md) | Screens are admitted to the executable model on request as ESM v42 | accepted | none | 2026-11-09 | Accepted Screenplay#1187 (delegated) |
| [0150](0150-projection-parity-esm-v43.md) | Write once, key a dictionary by the event or its cause, remove a key and order children in projections (ESM v43) | accepted | none | 2026-11-09 | Einar Ingebrigtsen (cross-repository contract on Chronicle#5755) |
| [0151](0151-policies-that-decide-from-recorded-state.md) | Policies decide from recorded state with reads and the shared condition operand | accepted | none | 2026-11-09 | Einar Ingebrigtsen (direct request for StudioIssues#1387) |
| [0152](0152-text-and-membership-conditions-esm-v45.md) | Policy state conditions test text and collection membership in ESM v45 | accepted | none | 2026-11-09 | Einar Ingebrigtsen (direct request for StudioIssues#1387) |
| [0153](0153-policy-inputs-esm-v46.md) | Policies declare typed inputs that an authorizing command or query maps in ESM v46 | accepted | none | 2026-11-09 | Einar Ingebrigtsen (direct request for StudioIssues#1387) |
| [0154](0154-narrow-the-rows-of-a-list-query-by-a-policy-esm-v47.md) | A collection query narrows its rows by a policy in ESM v47 | accepted | none | 2026-11-09 | Einar Ingebrigtsen (direct request for StudioIssues#1387) |
| [0155](0155-explicit-agent-exposure-default-deny.md) | Keep explicit agent exposure default-deny and portable in ESM v48 | proposed | none | — | — |
| [0156](0156-capability-manifest-is-the-agent-allowlist.md) | Emit a capability manifest only from the explicit agents allowlist | accepted | none | 2026-11-10 | User's binding #1199 plan and contract decisions |
| [0157](0157-caller-identifier-in-policy-state-conditions-esm-v49.md) | A policy state condition compares with the caller's identifier in ESM v49 | accepted | none | 2026-11-10 | Einar Ingebrigtsen (direct request for StudioIssues#1387) |
| [0158](0158-screen-element-availability-is-derived-and-reported.md) | Screen element availability is derived from command and query authorization and reported, not enforced | accepted | none | 2026-11-10 | Einar Ingebrigtsen (direct request for StudioIssues#1387) |
| [0159](0159-systems-with-abilities-extensions-and-durable-invocations.md) | Systems declare abilities, extension packages realize them, and every behavior invokes them durably | proposed | none | — | — |
| [0160](0160-extension-contract-file-the-lock-and-restore.md) | The extension contract file, the plain-text lock and restore | proposed | none | — | — |
| [0161](0161-context-values-provided-down-the-model-tree.md) | Models add their own values to `$context` with `provide`, inherited down the model tree | accepted | none | 2026-11-12 | Einar Ingebrigtsen (direct request for the availability epic, Cratis/Screenplay#1296) |
| [0162](0162-availability-gates-audiences-and-engine-ownership.md) | Availability is an authorization-reasoned gate over named audiences, evaluated by the Choreography engine | accepted | none | 2026-11-12 | Einar Ingebrigtsen (direct request for the availability epic, Cratis/Screenplay#1296) |
| [0163](0163-graph-views-collect-nested-rows-esm-v54.md) | A graph query collects nested rows along an edge from its root, as a graph view (ESM v54) | accepted | designed | 2026-11-14 | Direct request for the cross-repository graph views feature (shared specification, Screenplay section 6) |
| [0164](0164-editor-repair-bridge-transport.md) | The VS Code repair bridge talks to a user-installed native server over stdio and offers only advertised repairs | proposed | implemented | 2026-11-15 | Pending - records behavior already implemented for Cratis/Screenplay#341 |
| [0165](0165-then-events-assert-exact-ordered-tags-esm-v55.md) | A then event asserts its tags exactly and in order, or asserts none (ESM v55) | accepted | none | 2026-11-14 | Einar Ingebrigtsen (direct request, Cratis/Screenplay#1138) |
| [0166](0166-free-screens-declared-anywhere-adopted-by-slices-esm-v56.md) | Screens are declared anywhere and adopted by slices, which provide the data they need (ESM v56) | accepted | designed | 2026-11-15 | Direct request for the Scene Design epic (Cratis/Scene#323), issue Cratis/Screenplay#1319 |
| [0167](0167-provide-from-code-is-an-implementation-attachment.md) | A provide whose value comes from code or a file is an implementation attachment (ESM v57) | accepted | none | 2026-11-14 | Einar Ingebrigtsen (direct request for Cratis/Screenplay#1307) |
| [0168](0168-compare-explicit-agent-exposure.md) | Compare explicit agent allowlist membership using bound operation identities | proposed | none | 2026-11-23 | Pending - records the comparison boundary for Cratis/Screenplay#1165; a maintainer accepts or amends it |
| [0169](0169-availability-not-suspension-screen-elements-and-engine-in-arc.md) | Availability part two: `not`, suspension, screen elements and the engine in Arc | accepted | none | 2026-11-24 | Einar Ingebrigtsen (direct request in a design session, Cratis/Screenplay#1377) |
| [0170](0170-graph-projection-declaring-slice.md) | Graph projections name their declaring slice by semantic identity (ESM v60) | accepted | none | 2026-11-24 | Sindre Alstad Wilting (direct implementation request, Cratis/Screenplay#1375) |
| [0171](0171-protected-read-refusals-omit-keys.md) | Protected-read refusals omit keys | accepted | none | 2026-11-24 | Sindre Wilting (delegated to the L0 coordinator) |
| [0172](0172-a-model-declares-its-default-locale.md) | A model declares its default locale | proposed | none | 2026-12-05 | Pending - records the recommended outcome for Cratis/Screenplay#1408; a maintainer accepts or amends it |
| [0173](0173-query-search-filters-esm-v61.md) | Query search filters in ESM v61 | accepted | none | 2026-12-07 | Cratis/Screenplay#1416 |
| [0174](0174-a-clock-expression-is-a-produces-mapping-source.md) | A clock expression is a produces mapping source (ESM v62) | accepted | none | 2026-12-07 | Cratis/Screenplay#1419 |
| [0175](0175-server-computed-query-row-tones.md) | Compute query row status on the server (ESM v63) | accepted | none | 2026-12-08 | Cratis/Screenplay#1417 |
| [0176](0176-record-scaffolding-is-shared-by-the-cli-and-mcp.md) | Record scaffolding is shared by the CLI and MCP | accepted | none | 2026-12-08 | Cratis/Screenplay#1424 |
| [0177](0177-strings-catalogs-are-validated-across-locales.md) | Strings catalogs are validated across locales | accepted | none | 2026-12-08 | Cratis/Screenplay#1412 |
| [0178](0178-the-page-canvas-is-the-design-systems-shell.md) | The page canvas is the design system's Shell | accepted | none | 2026-12-09 | Cratis/Screenplay#1406 |
| [0179](0179-a-protected-read-names-its-refusal.md) | A protected command read names its refusal | accepted | none | 2026-12-10 | Cratis/Screenplay#1211 |
| [0180](0180-a-screen-title-reads-its-own-data.md) | A screen title reads its own data | accepted | none | 2026-12-10 | Cratis/Screenplay#1210 |
| [0181](0181-a-screen-supplies-fixed-query-filters.md) | A screen supplies fixed query filters | accepted | none | 2026-12-10 | Cratis/Screenplay#1203 |
| [0183](0183-projection-text-templates-esm-v68.md) | Text templates in executable projection mappings | accepted | none | 2026-12-09 | Cratis/Screenplay#1227 |
| [0185](0185-clock-value-offsets-and-condition-arithmetic.md) | Value offsets on clock operands and arithmetic on the left of require | accepted | none | 2026-12-10 | Cratis/Screenplay#1228 |
| [0186](0186-fixed-query-row-filters.md) | Fixed query row filters (ESM v71) | accepted | none | 2026-12-10 | Cratis/Screenplay#1229 |
| [0187](0187-query-calendars.md) | Query calendars (ESM v72) | accepted | none | 2026-12-11 | Cratis/Screenplay#1235 |
| [0188](0188-host-independent-iana-zone-registry.md) | A host-independent IANA time zone registry | accepted | none | 2026-12-11 | Cratis/Screenplay#1127 |
| [0189](0189-interval-overlap-constraints.md) | Interval overlap constraints (ESM v73) | accepted | none | 2026-12-11 | Cratis/Screenplay#1226 |
| [0190](0190-host-language-fragments-warn-then-error.md) | Host-language operators and calls outside admitted contexts warn now and become errors in the next language version | accepted | none | 2026-10-30 | woksin (Q-168, delegated through L0) |
| [0191](0191-state-entry-body-role.md) | State-entry body role: typed context, result, effects and determinism | proposed | none | 2026-12-12 | Cratis/Screenplay#139 |
| [0192](0192-event-generation-upgrade-steps.md) | Upgrade an event one generation at a time with rename, default and drop steps | proposed | none | — | direction by woksin on 2026-10-30; detailed contract proposed |
| [0193](0193-rehearsals.md) | Rehearsals: stages inside production with an availability preset and their own settings (ESM v74) | accepted | implemented | 2026-12-11 | Einar Ingebrigtsen (direct request in a design session, Cratis/Architecture#71) |
| [0194](0194-protected-command-reads-by-default-for-new-models.md) | Protected command reads are the default for new models, with an explicit opt-out | proposed | none | — | direction by woksin on #1007 (Option B); acceptance pending |
| [0195](0195-admit-stream-scoped-and-reducer-protected-command-reads.md) | Admit stream-scoped projections, source-wide reducers and per-stream models as protected command reads | proposed | none | — | ruling by woksin on #805; acceptance pending |
| [0197](0197-browser-monaco-repairs-through-a-host-owned-trusted-server-provider.md) | Browser Monaco runs C# repairs through a host-owned provider backed by a trusted server | accepted | none | 2026-12-13 | L0 (release-train coordinator) |
| [0198](0198-rehearsal-access.md) | Rehearsal access: who may select a rehearsal and override availability in it (ESM v77) | accepted | implemented | 2026-12-13 | Einar Ingebrigtsen (design session after round 2 of Cratis/Architecture#71) |
| [0199](0199-role-declarations.md) | Role declarations: the roles an application owns, what they carry and who may assign them (ESM v78) | accepted | implemented | 2026-12-13 | Einar Ingebrigtsen (owner decisions for Cratis Identity access control, 2026-12-13) |
| [0200](0200-property-choice-on-dialogs-and-item-actions.md) | A toolbar button's dialog and an action item choose a command input from a query | accepted | none | 2026-12-13 | woksin (delegated through L0) |
| [0201](0201-navigation-logos-use-model-root-assets.md) | Navigation logos use /assets/ URLs for model-root assets | proposed | none | — | — |
| [0203](0203-group-declarations.md) | Group declarations and membership policies (ESM v80) | accepted | implemented | 2026-12-14 | Einar Ingebrigtsen (owner decisions for Cratis Identity access control) |
| [0204](0204-identity-block-admission.md) | Admit identity details into ESM v81 | accepted | implemented | 2026-12-14 | woksin (Cratis/Screenplay#600) |
| [0205](0205-update-only-projection-handlers.md) | Update-only projection handlers (ESM v82) | accepted | implemented | — | L0 (Q-562 option A; Cratis/Screenplay#716) |
| [0206](0206-caller-sourced-query-keys-esm-v83.md) | Caller-sourced query keys (ESM v83) | accepted | implemented | — | Cratis/Screenplay#1512 |
| [0207](0207-screens-opened-as-dialogs-esm-v84.md) | Screens opened as dialogs (ESM v84) | accepted | implemented | — | woksin; Cratis/Screenplay#685 |
| [0208](0208-operation-approval-by-role.md) | Operation approval by role | proposed | none | — | — |
| [0209](0209-read-model-subject-by-explicit-projection-mapping.md) | Read-model subjects come from explicit projection mappings | accepted | none | 2026-10-29 | woksin (Cratis/Screenplay#559) |
| [0210](0210-host-resolved-identity-details.md) | Pass host-resolved identity details to command execution | accepted | implemented | 2026-12-18 | woksin (Cratis/Screenplay#1529) |
| [0211](0211-rename-occurrences-share-the-rename-plan.md) | Derive rename occurrences from the C# rename plan | proposed | none | — | Cratis/Screenplay#1562 |
| [0212](0212-backend-store-scope-is-the-application-boundary.md) | Backend store scope is the application boundary | accepted | none | 2026-12-20 | L0 (Cratis/Screenplay#1352) |
| [0214](0214-time-of-day-primitive-esm-v86.md) | Time of day is the Time primitive, admitted by ESM v86 | proposed | none | — | Cratis/Screenplay#1596 |
| [0215](0215-persona-callers-satisfy-role-exclusions.md) | Synthesize persona callers for policies that exclude roles | proposed | none | — | Cratis/Screenplay#1608 |
| [0216](0216-keyed-queries-that-require-a-result-stay-refused.md) | Keyed queries that require a result stay refused | proposed | none | — | Cratis/Screenplay#1605 |
| [0217](0217-csharp-result-form-of-compute-bodies.md) | A compute body with several outlets returns through one generated factory per outlet | proposed | none | — | Cratis/Screenplay#1606 |
| [0218](0218-caller-user-name-in-policy-state-conditions-esm-v87.md) | A policy state condition compares with the caller's user name in ESM v87 | proposed | none | — | Cratis/Screenplay#1621 |
| [0219](0219-presence-tests-in-production-conditions-esm-v88.md) | A production condition tests whether an optional command property was supplied in ESM v88 | proposed | none | — | Cratis/Screenplay#1622 |
| [0220](0220-stream-id-prefixes-esm-v89.md) | A keyed stream may declare a stream id prefix, admitted by ESM v89 | proposed | none | — | Cratis/Screenplay#1429 |
| [0221](0221-computed-query-day-differences.md) | A query can return the number of days between two dates | proposed | none | — | Cratis/Screenplay#1600 |
| [0222](0222-external-services-as-sinks.md) | An external HTTP or gRPC service can be the storage of a read model | proposed | none | — | Cratis/Screenplay#1670 |
| [0223](0223-external-service-operation-idempotency.md) | Idempotency is declared on each write operation of an external service | proposed | none | — | Cratis/Screenplay#1670 |
