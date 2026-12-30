---
title: "Grammar"
description: "Reference for Screenplay syntax details: declarative file use, keyword escapes, string escapes and the executable-model notes they carry."
---

# Grammar

This grammar describes how to write Screenplay documents: which declarations and directives can appear,
what they contain, and how they fit together. It uses EBNF to spell out the syntax rather than describe
runtime behavior.

`INDENT`/`DEDENT` represent indented bodies: parsers read lines at greater indentation until the body ends.
PDL and CDL have their own [sub-grammars](sub-languages.md). The C# compiler validates the full language;
the TypeScript compiler models a subset and recognizes the remaining shipped constructs as opaque bodies.
Not every syntax form can execute; see [Executable-model support and diagnostics](#executable-model-support-and-diagnostics)
for the version requirements and refusals.

For the symbols that look like programming-language syntax (`Type[]`, the three `=>` arrows, `==`, backtick templates, `$` value sources, the `@` escape) and why they are kept, see [Notation conventions](notation.md).

Declarations and body directives can appear in any order unless a rule below states otherwise. A repeated group such as { A | B } means its members may appear in any order; it does not allow repeating singleton directives such as description, for or where. References may name declarations later in the document; scope and semantic checks still apply.

```ebnf
(* ============================================================ *)
(* Screenplay DSL — Full EBNF                                    *)
(* ============================================================ *)

Document       = [ NumericPreamble ], [ DomainDecl ], [ ReactionBatchesPreamble ], [ CommandReadsPreamble ], [ TimeZoneDecl ], [ DefaultLocaleDecl ], [ PlatformDecl ], { Import | ConceptDecl | TypeDecl | RoleDecl | GroupDecl | PolicyDecl | AudienceDecl | AvailabilityDecl | RehearsalDecl | PurposeDecl | ProvideDecl
               | PersonaDecl | UserDecl | StorylineDecl | ShapeDecl | ScreenDecl | SinkDecl | ServiceDecl | StickyNoteDecl | AuthenticationDecl | OnboardingDecl | IdentityDecl | ContextDecl | TriggerDecl | DesignSystemDecl | ThemeDecl
               | LayoutDecl | UiProfileDecl | BehaviorDecl | ExposureDecl | InstanceDecl
               | SystemDecl | SecretDecl | StateMachineDecl | WorkflowDecl | EventSourceDecl | ExampleDecl | Module | SeedDecl } ;

(* At most one domain, authentication block, onboarding block, identity block and platform declaration. Put domain first; the compiler
   reports PLAY0004 when it follows another application declaration. *)

(* A document a FileImport placed in a module or feature holds, besides the
   declarations above, the body of that module or feature at its top level - see
   Module and Feature below, and imports.md.                                   *)

(* -------------------------------------------------------------- *)
(* Numeric source mode — syntax-only exact authoring                *)
(* -------------------------------------------------------------- *)

ReactionBatchesPreamble = "reaction", "batches", "atomic", NL ;
(* Application root only, at most once across composed documents (PLAY0693).
   Imported reactions inherit the mode. Absence keeps legacy per-fact behavior;
   explicit presence selects ESM v22. It is not a reaction declaration. *)

CommandReadsPreamble = "command", "reads", "protected", NL ;
(* Application root only, once across composed documents (PLAY0780).
   Imported commands inherit the mode; presence selects ESM v25.
   The two behavioral preambles may appear in either order. This is not a
   command declaration. Without it, legacy command reads remain refused. *)

TimeZoneDecl = "time", "zone", [ "configurable", "default" ], StringLiteral, NL ;
(* At most once across composed application-root documents. ESM v37, decisions
   0106/0107. Zone ids are canonical IANA ids; no machine-local time zone is inferred. *)

DefaultLocaleDecl = "default", "locale", LanguageTag, NL ;
LanguageTag       = ? RFC 5646 langtag or privateuse, except grandfathered tags ? ;
(* Unquoted, well-formed BCP 47 language tags; grandfathered tags are not accepted.
   Variant subtags and extension singletons cannot repeat, ignoring letter case.
   At most once across composed application-root documents, decision 0172.
   A repeated declaration, missing, quoted, or invalid tag, or indented body is PLAY1173.
   A module or feature body rejects the declaration with its normal body diagnostic
   (PLAY0022 or PLAY0024). One of the model's .strings files must carry the locale
   (PLAY1174, checked where the files are known). Absence leaves the default to the host. *)

PlatformDecl = "platform", ( "standard" | "standard-oauth" ), NL ;
(* At the application root, at most once across composed documents (PLAY1260).
   Realization metadata, outside the ESM. The standard profile requires an explicit
   agents block with personal tokens (PLAY1261). The OAuth preset is refused (PLAY1262). *)

NumericPreamble = "numbers", "exact", NL ;

(* The preamble appears at most once, at the top level before domain, imports
   and declarations. Leading blank lines, comments and an initial BOM are
   allowed. Absence selects Legacy mode; "numbers legacy", unknown modes,
   duplicate and late directives are errors. Standalone projection, capture
   and specification documents accept the same preamble before their root.
   Each declaration-bearing physical file selects its own mode; imports do not
   pass it to children. Unmarked import-only barrels are neutral, while marked
   barrels assert mode agreement. Exact mode is authoring-only: executable
   binding reports PLAY0268. See ast-authoring.md and workspace-transport.md. *)

(* -------------------------------------------------------------- *)
(* Domain                                                          *)
(* -------------------------------------------------------------- *)

DomainDecl     = "domain", QualifiedName, NL ;

(* Named application time-zone members (decision 0132, ESM v37). *)
ContextDecl    = "context", NL, [ INDENT, { DescriptionDecl | ContextMember }, DEDENT ] ;
ContextMember  = PropertyName, "time", "zone", NL ;
(* Exactly one block per application folder, at the application root. Members
   have unique unescaped names and no body. Names cannot be timeZone or an
   existing $context root (command, arguments, tenant, causedBy, causation,
   occurred, identity). Commands and queries can read a member as their calendar. *)

(* Caller detail authoring metadata, not executable behavior. *)
IdentityDecl   = "identity", NL, [ INDENT, { DescriptionDecl | IdentityDetail }, DEDENT ] ;
IdentityDetail = PropertyName, TypeRef,
                 ( "from", "claim", StringLiteral, NL
                 | "from", "query", QualifiedName, "by", Expression, NL
                 | NL, INDENT, ( InlineBlock | FileDirective ), DEDENT ) ;
(* Details are unique and cannot redeclare caller built-ins. Query sources must be
   keyed, single-result and type-compatible. Keys and authorization cannot read
   additional identity details. ESM v81 admits scalar details in command event
   mappings; other executable reads report PLAY0268.
   Sourced details have no body: refreshing and caching belong to the runtime. *)

(* -------------------------------------------------------------- *)
(* Imports                                                         *)
(* -------------------------------------------------------------- *)

Import         = "import", QualifiedName, [ EventOrigin ], NL
               | FileImport ;
QualifiedName  = Ident, { ".", Ident } ;

FileImport     = "import", '"', ImportPattern, '"', NL ;
ImportPattern  = ? a path or glob relative to the importing file's folder -
                   "**" any number of folders, "*" within one, "?" one character, ".." climbs ? ;

(* A quoted operand imports .play files; an unquoted one keeps naming a contract
   from another bounded context. At the top level a file import brings in whole
   documents. Inside a module or feature it places each imported file there: the
   file's top level is that module's or feature's body, and also holds whatever
   belongs to the application as a whole. A file matched by several imports is
   imported once, at the deepest placement - see imports.md.                  *)

(* -------------------------------------------------------------- *)
(* External systems and their abilities — ESM v50                  *)
(* -------------------------------------------------------------- *)

SystemDecl     = "system", Ident, NL,
                 [ INDENT, { DescriptionDecl | ExtensionDecl | SettingDecl | ActivationDecl | AbilityDecl }, DEDENT ] ;

SecretDecl     = "secret", Ident, NL,
                 [ INDENT, { DescriptionDecl }, DEDENT ] ;     (* top level; named once, never holds a value *)
ExtensionDecl  = "extension", String, [ "version", Token ], NL ;
SettingDecl    = "setting", Ident, [ "in", RehearsalName ], ( "from", "secret", Ident | "=", Literal ), NL ;
                 (* without "in", the production value; a rehearsal without its own value falls back to it *)
(* The contract file of an extension package is its own document: extension-contracts.md *)
ContractFile   = "extension", Ident, NL,
                 INDENT, { "display", "name", String, NL | DescriptionLine | "icon", String, NL
                         | "image", String, NL, [ INDENT, "caption", String, NL, DEDENT ]
                         | "requires", ( "stage" | "screenplay" ), String, NL | "requires", "platform", Ident, NL
                         | "requires", "runtime", Token, Token, NL | ActivationDecl
                         | "setting", Ident, [ "public" | "secret" ], NL | AbilityDecl | TriggerDecl | ComponentDecl
                         | "backend", "runtime", Token, Token, "assembly", String, NL | "frontend", String, NL }, DEDENT ;
ComponentDecl  = "component", Ident, NL,
                 INDENT, { "kind", ( "react" | "mount" | "screenplay" ), NL | "platform", { Ident }, NL
                         | "placeholder", String, NL | "property", Ident, TypeRef, NL
                         | "raises", Ident, NL, [ INDENT, { Ident, TypeRef, NL }, DEDENT ] | "invokes", Ident, NL }, DEDENT ;
ActivationDecl = "activation", ( "always"
                 | "on", "demand", [ "idle", "after", Integer, ( "second" | "minute" | "hour" | "day" ), "s"? ] ), NL ;
                 (* realization metadata, outside the ESM bytes; see environments.md *)

AbilityDecl    = "ability", Ident, [ EffectClass ], NL,
                 [ INDENT, { DescriptionDecl | AnswersLater | AbilityInput | AbilityReturns
                           | AbilityOutcome | AbilityImplementation | FileDirective | InlineBlock }, DEDENT ] ;
EffectClass    = "safe" | "idempotent" | "once" ;            (* omitted means "once" *)
AnswersLater   = "answers", "later", NL ;
AbilityInput   = [ "@" ], Ident, TypeRef, NL ;               (* not identifier or generated *)
AbilityReturns = "returns", NL,
                 INDENT, { [ "@" ], Ident, TypeRef, NL }, DEDENT ;
AbilityOutcome = "outcome", Ident, NL,
                 [ INDENT, { DescriptionDecl }, DEDENT ] ;   (* no payload; not next, refused, failed, returned or expired *)
AbilityImplementation = "implementation", NL,
                 [ INDENT, { ImplementationHint | FileDirective | InlineBlock }, DEDENT ] ;

(* Systems are application-scoped, including in placed files. A system names an
   external system and the abilities it can be asked to perform; see systems.md.
   Ability names are unique within their system ignoring case. An ability owns at
   most one file OR tagged fence, directly or in its implementation wrapper: the
   AbilityEffect attachment. A model that declares an ability admits its systems in
   ESM v50 (ESM v51 when something invokes one); a system without abilities, operations and their specification steps
   stay authoring-only and bind with PLAY0268. *)

(* -------------------------------------------------------------- *)
(* Invoking an ability — ESM v51 (reactions, workflow actions, state entries) *)
(* -------------------------------------------------------------- *)

AbilityInvocation = "invokes", Ident, ".", Ident, NL,           (* System.Ability; a dotted name is an ability *)
                 [ INDENT, { InputMapping }, { InvocationBranch }, DEDENT ] ;
InputMapping   = Ident, "=", Expression, NL ;                  (* every declared input exactly once *)
InvocationBranch = "on", ( "returned" | "failed" | Ident ), NL, (* Ident is a declared outcome *)
                 INDENT, { "produces", Ident, NL, [ INDENT, { Ident, "=", Expression, NL }, DEDENT ] }, DEDENT ;
InvocationValue = ( "$result" | "$outcome" | "$failure" | "$trigger" ), ".", Ident ;
AbilityAnswer  = "given", Ident, ".", Ident, ( "returns", NL, INDENT, { InputMapping }, DEDENT
                 | "answers", Ident, NL | "fails", [ String ], NL ) ;
(* Workflow: "action" Ident "invokes" System.Ability [ "attempts" Integer ] with mapping lines and one
   outlet per answer ("next", "failed", or a declared outcome); "compute" Ident with "returns" and a C# body;
   "approval" Ident "by" Ident "via" System.Ability "expires after" Integer Unit. State machine:
   "entering invokes" System.Ability with mapping lines, or a bare "entering" with a C# fence or a file.
   Approval via, operation-phase invocations, $trigger values and decide conditions reading an ability or
   compute node result parse and validate but binding reports PLAY0268 (#1507). *)

(* -------------------------------------------------------------- *)
(* State machines — ESM v36                                         *)
(* -------------------------------------------------------------- *)

StateMachineDecl = "statemachine", Ident, NL,
                   INDENT, [ DescriptionDecl ], "follows", Ident, NL,
                   { StateDecl | LifecycleSpecDecl }, DEDENT ;

StateDecl      = "state", Ident, { "initial" | "final" }, NL,
                 [ INDENT, { EnteringDecl | TransitionDecl }, DEDENT ] ;

EnteringDecl   = "entering", ( "invokes" | "starts" ), Ident, NL ;     (* a command, or a workflow *)
(* "entering send", "entering start", "action ... sends" and "then sends" are deprecated spellings of "invokes" and "starts" (PLAY0397). *)

TransitionDecl = "on", QualifiedName, [ "when", Condition ], "->", Ident, NL ;

(* Exactly one state is initial; a final state has no transitions. The condition is the
   condition of "produces when", over the followed read model. A state allows the targets
   of the transitions written under it; an event takes the first transition on it, in
   declaration order, whose condition holds and whose target the current state allows.
   Anything else is ignored. *)

(* -------------------------------------------------------------- *)
(* Workflows — ESM v36                                              *)
(* -------------------------------------------------------------- *)

WorkflowDecl   = "workflow", Ident, NL,
                 INDENT, [ DescriptionDecl ], "for", Ident, NL,
                 { WorkflowNode | LifecycleSpecDecl }, DEDENT ;

WorkflowNode   = ( TriggerNode | ActionNode | DecideNode | WaitNode | ApprovalNode | ForEachNode | JoinNode ), NL,
                 [ INDENT, { WorkflowEdge }, DEDENT ] ;

TriggerNode    = "trigger", [ Ident ], ( "on", QualifiedName
                                       | "when", Ident, "enters", Ident
                                       | TriggerSchedule                (* "every <n> <unit>" | "at HH:mm ..." *)
                                       | "manual" ) ;
ActionNode     = "action", Ident, "invokes", Ident,
                 [ "attempts", Number ], [ "timeout", Duration ], [ "retry", "after", Duration ] ;
DecideNode     = "decide", Ident, "when", Condition ;
WaitNode       = "wait", Ident, "for", ( Duration | QualifiedName, [ "expires", "after", Duration ] ) ;
ApprovalNode   = "approval", Ident, "by", Ident, [ "expires", "after", Duration ] ;
ForEachNode    = "foreach", Ident, "over", Ident, [ "parallel", Number ] ;
JoinNode       = "join", Ident, ( "all" | "any" | "at", "least", Number ) ;
Duration       = Number, ( "second" | "seconds" | "minute" | "minutes" | "hour" | "hours" | "day" | "days" ) ;

WorkflowEdge   = ( Ident | StringLiteral ), "->", Ident, NL      (* outlet -> node *)
               | "->", Ident, NL ;                               (* a trigger's next *)

(* The node words are contextual: they are read only on the lines directly inside a
   workflow. A workflow runs once at a time per subject, the key of the "for" read model.
   Outlets: trigger next; action next, failed; wait resumed, expired; approval approved,
   rejected, expired; foreach each, completed; join next; a decide names exactly two of
   its own, the first taken when the condition holds. An unconnected failed, rejected or
   expired outlet fails the run; any other unconnected outlet ends the branch. *)

(* A specification written inside a state machine or a workflow. *)

LifecycleSpecDecl = "specification", Ident, NL,
                    INDENT, { DescriptionDecl
                            | "given", QualifiedName, [ InlineFixtureAssignment ], NL,
                              [ INDENT, { SpecificationEventSource | PropertyMapping }, DEDENT ]
                            | "when", "append", QualifiedName, [ InlineFixtureAssignment ], NL,
                              [ INDENT, { SpecificationEventSource | PropertyMapping }, DEDENT ]
                            | "when", "start", Expression, NL
                            | "outcome", Ident, Ident, NL
                            | "then", ( "is", Ident | "invokes", Ident | "starts", Ident | "completes"
                                      | "fails", "at", Ident | "waits", "at", Ident ), NL }, DEDENT ;

(* -------------------------------------------------------------- *)
(* Event sources and streams — ESM v8                              *)
(* -------------------------------------------------------------- *)

EventSourceDecl = "eventsource", Ident, NL,
                  [ INDENT, { EventDescriptionDecl | EventIdDecl
                            | SourceIdentifierDecl | EventStreamDecl | "position", Integer, Integer, NL }, DEDENT ] ;
SourceIdentifierDecl = "identifier", QualifiedName, NL ;
EventStreamDecl = "stream", Ident, NL,
                  [ INDENT, { EventDescriptionDecl | EventIdDecl | StreamIdentifierDecl | StreamIdPartsDecl
                            | StreamIdPrefixDecl }, DEDENT ] ;
StreamIdentifierDecl = "streamId", QualifiedName, NL ;
StreamIdPartsDecl = "streamId", NL, INDENT, StreamIdPart, StreamIdPart, { StreamIdPart }, DEDENT ;
StreamIdPart = Ident, QualifiedName, NL ;
StreamIdPrefixDecl = "prefix", StringLiteral, NL ;
(* At most one, only on a stream with a streamId: nonempty Unicode NFC text
   without control characters or child lines (PLAY1269). The stored id is the
   prefix followed by the canonical key, and the whole id must be NFC. A prefix
   selects ESM v89. *)
(* Parts have exact unique names and nonoptional scalar stream-id types, with no
   modifiers or children. Scalar and composite key forms are mutually exclusive.
   Declaration order is identity-bearing; changing a stored schema needs a new
   stream identity or a validated migration. *)

(* Sources belong to the application; streams belong to their physical parent.
   A duplicate parent makes its children's ownership ambiguous. Identifier and
   stream-id types are nonoptional scalars. Known stream-id types are limited to
   text and UUID values and their nominal concepts, plus integer-backed concepts;
   bare Int is rejected and unavailable imported shapes remain unresolved.
   The shared formatter checks route literals and encodes executed routes.
   Description, id and identifier/streamId directives appear at most once per
   declaration. Pins retain stored names; catalog addresses supply semantic ids.
   Description is report-only metadata. *)

(* -------------------------------------------------------------- *)
(* Concepts                                                        *)
(* -------------------------------------------------------------- *)

PurposeDecl    = "purpose", Ident, NL,
                 [ INDENT, { DescriptionDecl
                 | "basis", PurposeBasis, [ QuotedString ], NL
                 | "interest", QuotedString, NL
                 | "condition", PurposeCondition, [ QuotedString ], NL
                 | "authorization", QuotedString, NL
                 | "subjects", Ident, { ",", Ident }, NL
                 | "retention", QuotedString, NL
                 | "recipient", QuotedString, NL
                 | "transfer", QuotedString, "safeguard", QuotedString, NL
                 | "erasure", "exception", ErasureException, NL }, DEDENT ] ;
PurposeReference = "purpose", Ident, NL ;
ProvideDecl    = "provide", Ident, TypeRef,
                 ( "from", "query", QualifiedName, [ "by", Expression, { ",", Expression } ], NL
                 | "from", "host", NL
                 | "from", ( Literal | Expression ), NL
                 | NL, INDENT, ( InlineBlock | FileDirective ), DEDENT ) ;
(* Adds a named value to $context for everything beneath the application, module, feature or slice
   that declares it. Inheritance is by name and the nearest declaration wins; an override keeps the
   type. The built-in names tenant, identity, causedBy, causation, occurred, audiences, command and
   arguments are reserved. A query source must be a keyed snapshot query whose result type matches.
   Provided values may not read each other in a cycle. A file or code source is an opaque attachment, ESM v57. *)
PurposeBasis   = "consent" | "contract" | "legalObligation" | "vitalInterests"
               | "publicTask" | "legitimateInterests" ;
PurposeCondition = "explicitConsent" | "employmentLaw" | "vitalInterests" | "notForProfit"
                 | "madePublic" | "legalClaims" | "substantialPublicInterest" | "healthCare"
                 | "publicHealth" | "research" ;
ErasureException = "expression" | "legalObligation" | "publicTask" | "publicHealth" | "archiving" | "legalClaims" ;

ConceptDecl    = "concept", Ident, ":", PrimitiveType, { Attribute }, NL,
                   [ INDENT, { DescriptionDecl | FileDirective | AttributeReason | ComplianceSetting | GenerationDecl | ConceptValidate }, DEDENT ]
               | "concept", Ident, ":", "Enum", { Attribute }, NL,
                   INDENT, { DescriptionDecl | FileDirective | AttributeReason | ComplianceSetting | EnumMember | ConceptValidate }, DEDENT ;

EnumMember     = [ "@" ], LowerIdent, [ "=", EnumMemberNumber ], NL ;
EnumMemberNumber = [ "-" ], ( "0" | NonZeroDigit, { Digit } ) ;
NonZeroDigit   = "1".."9" ;
(* Numbers are unique int32 values, all or none per enum. No fraction, exponent,
   plus sign or leading zeros. -0 prints as 0. Positional pins preserve ESM bytes;
   other numbers select ESM v12 with numbers parallel to values. *)

AttributeReason = AttributeName, "reason", StringLiteral, NL ;
(* Compliance markers and settings select ESM v13 on primitive concepts only.
   Reasons remain report-only; enum and identity compliance are refused.
   Personal data or explicit subject-scoped secrets in an event with an explicit
   subject mark are refused at binding until lineage is admitted. *)
ComplianceSetting = ( "pii" | "personal" ), "special", SpecialCategory, NL
                  | ( "pii" | "personal" ), "criminal", NL
                  | "secret", "scope", ( "subject" | "namespace" | "global" ), NL ;
SpecialCategory = "racialOrEthnicOrigin" | "politicalOpinions"
                | "religiousOrPhilosophicalBeliefs" | "tradeUnionMembership"
                | "genetic" | "biometric" | "health" | "sexLifeOrSexualOrientation" ;

GenerationDecl = "generate", GenerationStrategy, { GenerationModifier }, NL,
                 [ INDENT, ( FileDirective | InlineBlock ), DEDENT ] ;
(* A direct body is required only for generate rule Name: exactly one file OR
   tagged fence. No implementation wrapper; other strategies have no body. *)
GenerationStrategy = "uuid" | "uuidv7" | "ulid"
                   | "typeid", String
                   | "nanoid", [ Integer ]
                   | "bytes", Integer, ( "base64url" | "hex" | "base32" )
                   | "pattern", String
                   | "random", Integer, "..", Integer
                   | "rule", Ident
                   | "sequence" ;
GenerationModifier = "alphabet", String | "prefix", String
                   | "case", ( "lower" | "upper" )
                   | "checksum", ( "luhn" | "mod11" | "mod97" ) ;
(* At most one generate line. Strategy arguments and modifiers are validated by
   primitive and strategy: Uuid allows only unmodified uuid/uuidv7; Int only random;
   String all other strategies. NanoID size 1..256, bytes count 1..512. Prefix
   modifiers use <=32 printable ASCII characters; TypeID has its own 0..63 prefix.
   pattern/random/rule and checksum validation select ESM v21. Pattern grammar:
   # digits, ? A-Z, * A-Z0-9, positive classes/ranges, escaped reserved characters,
   repeats 1<=m<=n<=64, UTC {yyyy}/{yy}/{MM}/{dd}. Final length including check
   digits <=256. See generated-values/patterns.md for support budgets and clocks. *)

ConceptValidate = "validate", ( ConceptRule | NL,
                   INDENT, ( { ConceptRule } | InlineBlock | FileDirective ), DEDENT ) ;
ConceptChecksum = "checksum", ( "luhn" | "mod11" | "mod97" ) ;
(* Checksum is String-concept-only, not a command property rule. Both inline
   validate checksum and nested checksum forms select ESM v21. *)

ConceptRule    = ( RuleOp | ConceptChecksum ), [ "severity", ValidationSeverity ], [ "message", LocalizableString ], NL,
                   [ INDENT, RuleImplementation, DEDENT ] ;

PrimitiveType  = "Uuid" | "String" | "Int" | "Decimal" | "Bool"
               | "Date" | "DateTime" | "Time" ;
(* A locally declared concept, type or enum named Time takes the name from the primitive.
   Time is written "HH:mm", "HH:mm:ss" or "HH:mm:ss.fffffff" and selects ESM v86. *)

Attribute      = AttributeName | "@pii" | "@sensitive" ;
AttributeName  = "pii" | "personal" | "secret" | "sensitive" ;
(* pii is canonical; personal is a diagnostic-free alias. sensitive, @sensitive
   and @pii are legacy spellings (PLAY0565); printing and repair use pii/secret.
   Repeated markers with the same wire identity warn (PLAY0653); only the first is retained.
   Settings accept these legacy spellings too. Unknown markers are errors.
   special/criminal require pii; one special and one scope at most. Markers and
   settings remain refused at binding (PLAY0268), not executable protection. *)

(* -------------------------------------------------------------- *)
(* Composite value types                                           *)
(* -------------------------------------------------------------- *)

TypeDecl       = "type", Ident, NL,
                 INDENT, { DescriptionDecl | FileDirective | PropertyLine }, DEDENT ;
(* A type must have at least one property. *)

(* -------------------------------------------------------------- *)
(* Policies                                                        *)
(* -------------------------------------------------------------- *)

PolicyDecl     = "policy", Ident, NL,
                 INDENT, [ DescriptionDecl ], PolicyBody, DEDENT ;

PolicyBody     = PolicyExpr
               | InlineBlock
               | FileDirective ;

RoleDecl       = "role", RoleName, NL,
                 [ INDENT, { DescriptionDecl | "carries", RoleName, NL | "operator", "only", NL }, DEDENT ] ;
RoleName       = ( Letter | "_" ), { Letter | Digit | "_" | "." | ":" | "-" } ;
GroupDecl      = "group", GroupName, NL, [ INDENT, { DescriptionDecl }, DEDENT ] ;
GroupName      = RoleName ;
(* A group takes at most one single-line description (PLAY1234); group names are unique (PLAY1235).
   A group atom takes a quoted name (PLAY1233) and names a declared or external prefix:name group (PLAY1236). *)
(* Top level; unique and case-sensitive (PLAY1225). A RoleName written prefix:name
   belongs to another system and is never declared. A role cannot carry itself
   (PLAY1226). Once any role is declared, a policy 'role' condition or a
   'carries' line naming an undeclared role that is not prefix:name warns
   (PLAY1227). Only an 'operator only' role may carry another 'operator only'
   role, directly or indirectly (PLAY1258). See Documentation/screenplay/roles.md. *)

(* An InlineBlock or FileDirective policy body implements the same bool answer
   against PolicyContext as the PolicyExpr it stands in for -
   see Documentation/screenplay/policies.md.                                  *)

PolicyExpr     = "require", PolicyCondition ;

PolicyCondition = PolicyAnd, { "or", PolicyAnd } ;

PolicyAnd      = PolicyUnary, { "and", PolicyUnary } ;

PolicyUnary    = "not", PolicyUnary | PolicyOperand ;

(* Policy "not" binds tighter than "and" and "or"; it may be repeated or
   applied to a parenthesized condition. It is not a general value operator. *)

PolicyOperand  = "authenticated"
               | "anonymous"     (* the whole condition only: PLAY0804, PLAY0805 *)
               | "role", StringLiteral
               | "group", StringLiteral
               | "claim", StringLiteral, "matches", ClaimTarget
               | "(", PolicyCondition, ")" ;

ClaimTarget    = "subject"
               | MappingSource ;

(* A quoted ClaimTarget is the literal value the claim must equal; every other
   MappingSource form - a path, "$context.", "$identity.", "$env." - names where
   the value to compare against is read from.                                 *)

(* Every condition in the language - a policy "require", a "produces when" -
   is the same grammar over different operands, and combines the same way:
   "and" binds tighter than "or", both are left associative, and parentheses
   override that. "a or b and c" therefore means "a or (b and c)", and
   "a or b or c" means "(a or b) or c" - what a general purpose language does.
   Printing writes the parentheses back wherever the grouping is not the one
   these rules produce, so a document always reads back as what it says.     *)

(* -------------------------------------------------------------- *)
(* Personas                                                        *)
(* -------------------------------------------------------------- *)

PersonaDecl    = "persona", Ident, NL,
                 INDENT,
                   { DescriptionDecl | "goal", String, NL | "policy", Ident, NL | "audience", Ident, NL
                   | "position", Integer, Integer, NL | "size", Integer, Integer, NL },
                 DEDENT ;

(* A person a development or test session can act as. One line; authoring *)
(* metadata for tooling, never part of the executable model.             *)
UserDecl       = "user", Ident, [ String ], [ "as", Ident, { ",", Ident } ], NL ;

(* A named, ordered path through the model, such as a user journey. Each step *)
(* names one element by kind (PLAY0941); a step naming nothing warns          *)
(* (PLAY0942). Authoring metadata, never part of the executable model.        *)
StorylineDecl  = "storyline", Ident, [ String ], NL,
                 INDENT, { DescriptionDecl | StorylineStep }, DEDENT ;
StorylineStep  = ( "module" | "feature" | "slice" | "command" | "event" | "readmodel" | "query" | "screen" | "reaction" ),
                 QualifiedName, [ String ], NL ;

(* A named sink: a logical place read models or graphs are stored, which the  *)
(* deployment maps to real storage. One line (PLAY0931); names are unique      *)
(* ignoring case (PLAY0932); an unused sink warns (PLAY0938). Realization      *)
(* metadata, never part of the executable model. Without one, everything uses *)
(* its kind's implicit default sink.                                           *)
SinkDecl       = "sink", Ident, "for", ( "readmodels" | "graphs" ), NL,
                 [ INDENT, "external", Ident, NL,
                   INDENT, { SinkOperation | SinkReplay }, DEDENT, DEDENT ] ;
SinkOperation  = ( "upsert" | "remove" | "read" ), Ident, NL ;
SinkReplay     = "replay", ( "allowed" | "none" ), NL ;
(* An external block stores the sink's read models in an external service. The
   service must exist (PLAY1280), allow writes (PLAY1283), declare each named
   operation with the matching role (PLAY1281, PLAY1282), and the block needs
   upsert and read (PLAY1279); replay is optional and can only narrow what the
   write operations allow (PLAY1291, PLAY1292). Only a "for readmodels" sink may
   have one (PLAY1284). *)
ServiceDecl    = "service", Ident, ( "http" | "grpc" ), NL,
                 [ INDENT, { "allow", "writes", NL | ServiceManagedIdentity | ServiceOperation }, DEDENT ] ;
(* Calls are authorized with the identity of the platform Chronicle runs on; no
   secret is stored. At most one, with a non-empty scope (PLAY1277). *)
ServiceManagedIdentity = "managed", "identity", "scope", StringLit, [ "client", StringLit ], NL ;
ServiceOperation = "operation", Ident, ( "upsert" | "remove" | "read" ),
                 ( HttpVerb, "/" Route | GrpcMethod ), NL,
                 [ INDENT, { HeaderLine | SecretHeaderLine | "body", "none", NL
                           | BodySecretLine | ( "key" | "body" ), Ident, NL
                           | OperationIdempotency }, DEDENT ] ;
(* A write operation (upsert or remove) says whether repeating it leaves the same
   result. An HTTP operation defaults from its verb; a gRPC write operation must
   say (PLAY1290). A read operation says nothing (PLAY1277). *)
OperationIdempotency = ( "idempotent" | "not", "idempotent" ), NL ;
HttpVerb       = "GET" | "POST" | "PUT" | "PATCH" | "DELETE" ;
GrpcMethod     = Ident, { ".", Ident }, "/", Ident ;
HeaderLine     = "header", Ident, StringLit, NL ;
(* A header value or a body property that comes from a secret stored with Chronicle.
   The name holds letters, digits and "." "_" "-" "/" (PLAY1294) and "{key}" at most
   once, for one secret per instance (PLAY1295). "{env:NAME}" in a header value or
   a route is retired (PLAY1293). Body secrets are for HTTP and not with "body none". *)
SecretHeaderLine = "header", Ident, "secret", StringLit, NL ;
BodySecretLine = "body", Ident, "secret", StringLit, NL ;

(* Authoring metadata for the domain canvases; never part of the executable model. *)
StickyNoteDecl = "sticky", "note", "on", ( "personas" | "eventsources" | "givencontexts" | "seeddata" ), NL,
                 INDENT,
                   { DescriptionDecl | "colour", ( "yellow" | "pink" | "green" | "blue" ), NL
                   | "position", Integer, Integer, NL | "size", Integer, Integer, NL },
                 DEDENT ;

(* -------------------------------------------------------------- *)
(* Authentication                                                  *)
(* -------------------------------------------------------------- *)

AuthenticationDecl = "authentication", NL,
                 INDENT, { ProviderDecl }, DEDENT ;

ProviderDecl   = "provider", Ident, [ "name", Ident ], NL ;

(* A provider names which identity provider signs users in, and nothing about
   how to reach one - an authority, a client id and its secret are what running
   the application needs to know rather than what it is, and they differ per
   environment while the document does not. "name" distinguishes two providers
   of the same kind, which a generic OpenId or OAuth provider needs.         *)

(* -------------------------------------------------------------- *)
(* Onboarding                                                      *)
(* -------------------------------------------------------------- *)

OnboardingDecl = "onboarding", NL,
                 INDENT,
                   { SignupDecl | InviteTenantDecl | InviteMemberDecl | LegalTermsDecl
                   | OfferingDecl | EmailsDecl },
                 DEDENT ;

SignupDecl     = "signup", "open", ( "creates" | "joins" ), "tenant", NL ;

InviteTenantDecl = "invite", "tenant", "as", PersonaList, NL ;

InviteMemberDecl = "invite", "member", NL,
                 INDENT, ( ( "by", PersonaList, NL, "grant", PersonaList, NL )
                         | ( "grant", PersonaList, NL, "by", PersonaList, NL ) ), DEDENT ;

PersonaList    = Ident, { ",", Ident } ;

LegalTermsDecl = "legal", "terms", NL,
                 INDENT, FileDirective, { FileDirective }, DEDENT ;

OfferingDecl   = "offering", Ident, NL ;

EmailsDecl     = "emails", NL,
                 INDENT, { EmailTemplateDecl | ImagesDecl }, DEDENT ;

EmailTemplateDecl = ( "invitation" | "welcome" | "signupDeclined" ), "file", FilePath, NL ;

ImagesDecl     = "images", FilePath, NL ;

(* Each directive appears at most once, and an invitation of each kind at most
   once. The block needs an authentication block and every persona must be
   declared. Self-signup is off without a signup line. The offering is an opaque
   name resolved where the application is provisioned; the sender and the mail
   server are environment values, never in the model - see environments.md.   *)

(* -------------------------------------------------------------- *)
(* Themes and ui profiles                                          *)
(* -------------------------------------------------------------- *)

DesignSystemDecl = "design", "system", Ident, NL,
                 INDENT,
                   { DesignModesDecl | DefaultThemeDecl | DesignTokensBlock | DesignComponentsBlock
                   | DesignWordsBlock | DesignRulesBlock },
                 DEDENT ;

DesignModesDecl = "modes", DesignName, { ",", DesignName }, NL ;

DefaultThemeDecl = "default", "theme", Ident, NL ;

DesignName     = ( Letter | "_" ), { Letter | Digit | "_" | "-" } ;

DesignTokensBlock = "tokens", NL,
                 INDENT, { DesignTokenCategory }, DEDENT ;

DesignTokenCategory = TokenCategory, NL,
                 INDENT, { DesignTokenDecl }, DEDENT ;

TokenCategory  = "color" | "space" | "size" | "radius" | "border" | "shadow"
               | "font" | "type" | "motion" | "opacity" | "z" ;

DesignTokenDecl = DesignName, [ StringLiteral ], NL ;

DesignComponentsBlock = "components", NL,
                 INDENT, { DesignComponentDecl }, DEDENT ;

DesignComponentDecl = Ident, NL,
                 INDENT, { DesignPartsDecl | DesignVariantDecl }, DEDENT ;

DesignPartsDecl = "parts", ComponentPart, { ",", ComponentPart }, NL ;

ComponentPart  = "text" | "background" | "border" | "radius" | "height"
               | "padding" | "shadow" | "font" ;

DesignVariantDecl = "variant", DesignName, NL,
                 [ INDENT, { PartAssignment | DesignStateDecl }, DEDENT ] ;

DesignStateDecl = "state", DesignState, NL,
                 [ INDENT, { PartAssignment }, DEDENT ] ;

DesignState    = "default" | "hover" | "focus" | "active" | "disabled" | "selected" ;

PartAssignment = ComponentPart, "=", TokenAddress, NL ;

TokenAddress   = TokenCategory, ".", DesignName ;

DesignWordsBlock = "words", NL,
                 INDENT, { ( "voice" | "naming" ), NL,
                   INDENT, { DesignName, "=", StringLiteral, NL }, DEDENT }, DEDENT ;

DesignRulesBlock = "rules", NL,
                 INDENT, { ContrastRuleDecl }, DEDENT ;

ContrastRuleDecl = "contrast", ComponentPart, "on", ComponentPart, "at", "least", Ratio, NL ;

Ratio          = Digit, { Digit }, [ ".", Digit, { Digit } ] ;

(* A design system is the contract of an application's look: its modes, what each
   token is for, how components are made of tokens, its words and its rules. There
   is exactly one per application and it holds no concrete values. The categories,
   parts and states are closed lists. A part takes only tokens of a category it
   accepts: text and background take color; border takes color or border; radius
   takes radius; height takes size or space; padding takes space or size; shadow
   takes shadow; font takes font or type. Each section may appear once, in any
   order, and "default theme" is required. A contrast rule is evaluated for every
   theme, mode, variant and state except disabled.                            *)

ThemeDecl      = "theme", Ident, NL,
                 INDENT, { CompatibleWithDecl | ImplementsDecl | ThemePaletteBlock | ThemeValuesBlock
                         | ThemeModeBlock }, DEDENT ;

CompatibleWithDecl = "compatible", "with", PackageName, NL ;

ImplementsDecl = "implements", Ident, NL ;

ThemePaletteBlock = "palette", NL,
                 INDENT, { ThemeAssignment }, DEDENT ;

ThemeValuesBlock = "values", NL,
                 INDENT, { ThemeAssignment }, DEDENT ;

ThemeModeBlock = DesignName, NL,
                 INDENT, { ThemeAssignment }, DEDENT ;

ThemeAssignment = ( DesignName | TokenAddress ), "=", ( StringLiteral | ThemeReference ), NL ;

ThemeReference = ( "palette" | TokenCategory ), ".", DesignName ;

(* A theme that implements a design system gives its tokens values: a palette of
   raw values, values that hold in every mode, and a block per mode of the design
   system. Every color token needs a value in every mode. A theme never redefines
   a component. A theme without "implements" only declares which component
   packages it is built for; a package may be declared compatible once.       *)

UiProfileDecl  = "ui", "profile", Ident, NL,
                 INDENT,
                   { TargetPlatformDecl | TargetSizeDecl | PackagesBlock
                   | ProfileLayoutDecl | ProfileThemeDecl | ProfileRootDecl | ProfileIdentityDecl | ProfileAppearanceDecl
                   | NewScreensDecl | ProfileSampleDataDecl },
                 DEDENT ;

TargetPlatformDecl = "target", "platform", PlatformName, { ",", PlatformName }, NL ;

PlatformName   = Ident ;

TargetSizeDecl = "target", "size", ProfileSizeClass, NL ;

ProfileSizeClass = "compact" | "regular" | "expanded" ;

PackagesBlock  = "packages", NL,
                 INDENT, PackageName, { PackageName }, DEDENT ;

ProfileLayoutDecl = "layout", Ident, NL ;

ProfileThemeDecl = "theme", ( Ident | StringLiteral ), NL ;

ProfileRootDecl = "root", "template", TemplateRefName, NL,
                 [ INDENT, { ShellOptionDecl }, DEDENT ] ;

ShellOptionDecl = "option", Ident, ShellOptionValue, NL ;

ShellOptionValue = Ident | StringLiteral | Number | "true" | "false" ;

ProfileIdentityDecl = "identity", NL,
                 INDENT, { IdentityNameDecl | LogoDecl | ShowNameDecl }, DEDENT ;

IdentityNameDecl = "name", StringLiteral, NL ;

LogoDecl       = "logo", ( "initials", StringLiteral
                         | "icon", Ident
                         | "image", StringLiteral ), NL ;

ShowNameDecl   = "show", "name", ( "true" | "false" ), NL ;

ProfileAppearanceDecl = "appearance", NL,
                 INDENT, { ColorSchemeDecl | AccentDecl | CornersDecl | FontDecl }, DEDENT ;

(* Accent, corners and font are deprecated (PLAY0929): the value belongs in the
   selected theme as a color, radius or font token. Only "color scheme" stays. *)

CornersDecl    = "corners", ( "sharp" | "default" | "round" ), NL ;

FontDecl       = "font", FontId, NL ;

ColorSchemeDecl = "color", "scheme", ( "light" | "dark" | "system" ), NL ;

AccentDecl     = "accent", StringLiteral, NL ;

NewScreensDecl = "new", "screens", "use", "template", TemplateRefName, NL ;

PackageName    = Ident, { ".", Ident } ;

ProfileSampleDataDecl = "sample", "data", NL,
                 INDENT, { SampleActiveDecl | SampleMapDecl | SampleBindDecl }, DEDENT ;

SampleActiveDecl = "active", SamplePackRef, NL ;

SampleMapDecl  = "shape", Ident, "maps", "to", Ident, NL ;

SampleBindDecl = "bind", Ident, "to", SamplePackRef, NL ;

SamplePackRef  = Ident | "blueprint", BlueprintPackId ;

BlueprintPackId = Lower, { Lower | Digit | ".", "_", "-" } ;

(* Each of the nine is optional and may appear at most once, in any order - the
   body is read line by line rather than positionally. The size class names a
   class rather than a pixel breakpoint, because a narrow browser window and a
   compact phone are the same class and a breakpoint means nothing natively.
   A profile's "theme" and "layout" each select one declared elsewhere in the
   document; a profile with no "theme" uses the design system's default theme - the layout being the navigational shell the build renders inside.
   The width x height matrix an arrangement resolves against is a separate
   concern. The "root template" is the same reference a "template" assignment
   uses (an own template by name, or "blueprint <Blueprint> <Name> [version
   <range>]"), naming the shell the whole application is drawn in; its
   "option" lines set what that shell exposes, each name once. "layout" stays
   readable beside it. "identity" holds at most one "name", one "logo" and one
   "show name"; "appearance" holds at most one "color scheme", "accent",
   "corners" and "font"; "new screens use template" is the template a new screen starts
   from. The "sample data" block is where the whole application's active
   sample data pack is chosen, once; "active" and "shape ... maps to ..." may
   each appear as often as it is distinct, "active" at most once.            *)

(* -------------------------------------------------------------- *)
(* Sample data                                                     *)
(* -------------------------------------------------------------- *)

SampleDataDecl = "sample", "data", Ident, NL,
                 INDENT, { SampleTitleDecl | SampleLocaleDecl | SampleShapeDecl }, DEDENT ;

SampleTitleDecl  = "title", StringLiteral, NL ;

SampleLocaleDecl = "locale", LocaleTag, NL ;

LocaleTag      = Letter, Letter, [ Letter ], { "-", Alnum, Alnum, { Alnum } } ;

SampleShapeDecl = "shape", Ident, NL,
                 [ INDENT, { SampleRowDecl }, DEDENT ] ;

SampleRowDecl  = "row", NL,
                 [ INDENT, { SampleFieldDecl }, DEDENT ] ;

SampleFieldDecl = Ident, "=", SampleLiteral, NL
                | Ident, NL, [ INDENT, { SampleRowDecl }, DEDENT ] ;

(* A bare field is an explicit collection of rows of a declared top-level type,
   including an empty collection when it has no child rows. Collections may nest
   recursively. Read-model shapes are not member types (PLAY0273). *)

SampleLiteral  = StringLiteral | Number | "true" | "false" | "null" ;

(* Sample data is design and preview time only: demo rows a design surface or
   preview shows instead of a backend. It is not part of the executable semantic
   model (PLAY0269) and never reaches backend or production output. A shape
   supplies rows for the read model of the same name, or the one a profile's
   "shape ... maps to ..." names, and every field must be a property of it.   *)

(* -------------------------------------------------------------- *)
(* Module                                                          *)
(* -------------------------------------------------------------- *)

Module         = "module", Ident, NL,
                 INDENT,
                   { DescriptionDecl | DocumentationDecl | PurposeReference | ProvideDecl
                   | AvailableDecl | AuthorizeDecl
                   | DependsOnDecl
                   | FileImport
                   | ScreenDecl                       (* a free screen, adopted by slices *)
                   | ScreenTemplateDecl
                   | DialogTemplateDecl
                   | FormDecl
                   | ContributionDecl
                   | OutletChangeDecl                 (* changes an outlet for its screens *)
                   | NavigationRegionDecl             (* Screenplay 5; an error since 6 *)
                   | ToolbarDecl                      (* Screenplay 5; an error since 6 *)
                   | InteractionBinding
                   | UsesBehaviorDecl
                   | ExampleDecl
                   | Feature },
                 DEDENT ;

DependsOnDecl  = "depends", "on", QualifiedName, NL ;

(* Declared dependencies are authoring metadata naming modules or features.
   One target per line; self, ancestor and descendant targets raise warning PLAY0554. *)

(* A module or feature may attach an inline interaction with "on" or a
   named behavior with "uses". These bindings reach its descendant screens. *)

(* -------------------------------------------------------------- *)
(* Interactions                                                    *)
(* -------------------------------------------------------------- *)

BehaviorDecl   = "behavior", Ident, NL,
                 [ INDENT, { DescriptionDecl | FileDirective
                   | "parameter", Ident, [ RequiredTypeRef ], NL
                   | "order", SignedInteger, NL | InteractionBinding }, DEDENT ] ;

InteractionBinding = "on", InteractionTrigger, NL,
                 INDENT, ( InteractionPlainBody | InteractionChoiceBody ), DEDENT ;
InteractionPlainBody = { "where", BindingText, NL | InteractionAction } ;
InteractionChoiceBody = InteractionAlternative, { InteractionAlternative }, [ InteractionOtherwise ] ;
InteractionAlternative = "when", Condition, NL, INDENT, InteractionAction, { InteractionAction }, DEDENT ;
InteractionOtherwise = "otherwise", NL, INDENT, InteractionAction, { InteractionAction }, DEDENT ;

UsesBehaviorDecl = "uses", Ident, NL,
                 [ INDENT, { Ident, BehaviorArgument, NL }, DEDENT ] ;
BehaviorArgument = ? nonempty argument text (literal, binding or parameter) ? ;
SignedInteger  = [ "-" ], Integer ;

InteractionTrigger = "click" | "double", "click" | "select" | "submit"
                   | "change" | "load" | "unload" | "enter" | "leave"
                   | "event", QualifiedName
                   | "interval", Integer, IntervalUnit
                   | Ident ; (* declared application trigger; starts uppercase *)

InteractionAction = InteractionActionHeader, NL,
                    [ INDENT, { InteractionArgument | InteractionContinuation }, DEDENT ] ;
InteractionActionHeader = "execute", QualifiedName
                        | "navigate", "to", QualifiedName | "navigate", "back"
                        | "open", "dialog", QualifiedName | "close", "dialog" (* a dialog template receives no `with` value: PLAY1276 *)
                        | "open", "dialog", "screen", QualifiedName (* `with` binds the screen's keys *)
                        | "refresh", QualifiedName
                        | "set", Path, "to", BindingText
                        | "notify", ( "info" | "warning" | "error" ), InteractionMessage
                        | "confirm", InteractionMessage
                        | "raise", QualifiedName ;
InteractionArgument = "with", Ident, "from", BindingText, NL ;
InteractionMessage = LocalizableString | Path ;
InteractionContinuation = "on", ( "success" | "failure" | "result" ), NL,
                          INDENT, { InteractionAction }, DEDENT ;
BindingText    = ? nonempty remainder of the line, stored verbatim ? ;
(* Bare value operands in form on submit and execute on success resolve returned names
   after existing form fields and behavior parameters. On failure cannot use the failed
   command's returned names unless an outer successful response supplies them (PLAY0685).
   Dotted paths, $-rooted bindings, literals and other opaque text remain unchanged. *)

(* A plain binding needs at least one action and at most one where guard. Choices
   are only valid on click/double click/select/change, use strict item Condition operands,
   and cannot mix with plain actions or where. Otherwise is optional and final.
   Item-trigger where is deprecated (Warning if strict, Information otherwise);
   other triggers keep opaque where. Set values and arguments remain opaque text.
   on success/failure are allowed only on execute, refresh, confirm, open dialog
   and raise; on result only on open dialog. Continuations nest up to 16 action
   levels. An interval below 5 seconds warns. See interactions.md. *)

(* -------------------------------------------------------------- *)
(* Forms and contributions                                         *)
(* -------------------------------------------------------------- *)

FormDecl       = "form", Ident, "for", QualifiedName, NL,
                 INDENT, { DescriptionDecl | FormDirective }, DEDENT ;

FormDirective  = FormPopulateDecl
               | FormFieldDecl
               | FormSubmitDecl | InteractionBinding | UsesBehaviorDecl ;

FormPopulateDecl = "populate", "via", "query", QualifiedName, [ "by", Ident ], NL
                 | "populate", "from", "item", NL ;

FormFieldDecl  = "field", Path,
                 [ "from", Path | "compose", "using", Ident ],
                 [ "label", LocalizableString ], NL ;

FormSubmitDecl = "on", "submit", NavigateDecl ;

ContributionDecl = "contribute", "to", Ident, NL,
                 [ INDENT, { ContributionDirective }, DEDENT ] ;

ContributionDirective = NavigateDecl
                      | OutletItem
                      | "label", LocalizableString, NL
                      | "order", Integer, NL
                      | ( "id" | "icon" | "presentation" | "group" ), ( Ident | String ), NL
                      | "destination", ( "slot", Ident | "dialog", Ident | "external", String ), NL ;

(* An outlet is a named list of items a layout or template offers. The
   declaration names its kind, what the items act on and the slot that shows
   it, and lists its default items - each in its kind's item form without the
   item's keyword. A module, feature or slice screen changes an outlet for the
   screens beneath it: "inherits" (the default when absent; lists nothing),
   "extends" (the inherited items, then its own) or "overrides" (its own only).
   "hide" drops an inherited item; "before"/"after" under an item places it
   next to an inherited one. The logo is the application's and is declared
   once, in a layout's navigation outlet. "target" names a module, or a module
   and a feature path; optional "screen" selects one page-capable executable
    screen of that exact feature, requiring a feature-qualified target.
    Without it, the consumer keeps its existing landing fallback. "slot"
    names a layout slot. The clauses may occur in any order. See outlets.md.            *)

OutletDecl     = "outlet", Ident, "of", OutletKind, [ "for", ( "item" | "screen" ) ], [ "in", Ident ], NL,
                 [ INDENT, { NavigationLogoDecl | "default", OutletItemBody }, DEDENT ] ;

OutletKind     = "actions" | "filters" | "tabs" | "stats" | "navigation" ;

OutletChangeDecl = "outlet", Ident, ( "inherits" | "extends" | "overrides" ), NL,
                 [ INDENT, { "hide", Ident, NL | OutletItem }, DEDENT ] ;

OutletItem     = ToolbarButton
               | "group", Ident, "title", LocalizableString, [ "icon", ( Ident | String ) ], NL,
                 INDENT, { ToolbarButton | OutletPosition }, DEDENT
               | "filter", Ident, "title", LocalizableString, [ "sets", QualifiedName ], NL, [ INDENT, OutletPosition, DEDENT ]
               | "tab", Ident, "title", LocalizableString, [ "shows", Ident ], NL, [ INDENT, OutletPosition, DEDENT ]
               | "stat", Ident, "title", LocalizableString, [ "value", "from", QualifiedName ], NL, [ INDENT, OutletPosition, DEDENT ]
               | NavigationItemDecl ;

(* An OutletItemBody is an OutletItem without its leading keyword. *)

OutletPosition = ( "before" | "after" ), Ident, NL ;

(* A model asset URL /assets/<path> refers to assets/<path> under the model root. *)
NavigationLogoDecl = "logo", "image", String, "title", LocalizableString, NL ;

NavigationItemDecl = "item", ( Ident | String ), "title", LocalizableString,
                 [ "icon", ( Ident | String ) ], [ "target", QualifiedName ], [ "screen", Ident ], [ "slot", Ident ], NL,
                 [ INDENT, { NavigationItemDecl | OutletPosition }, DEDENT ] ;

(* Screenplay 5 navigation regions. Since Screenplay 6 the form is an error
   (PLAY0894) whose message names "screenplay migrate --from 5 --to 6".       *)

NavigationRegionDecl = "navigation", ( "topbar" | "sidebar" ), [ "inherits" | "extends" | "overrides" ], NL,
                 [ INDENT, { (* skipped *) }, DEDENT ] ;

(* Forms describe command input and optional query-backed population. A
   contribution adds a navigable entry, or items of the outlet's kind, to an
   outlet. Forms are module-scoped; contributions may be declared on modules or
   features and may target any outlet.                                       *)

(* -------------------------------------------------------------- *)
(* Layout, screen template and dialog template                     *)
(* -------------------------------------------------------------- *)

(* A "layout" is the application's base navigational look and is selected by a
   "ui profile". A "screen template" is a reusable shape inside that shell and
   names the slot of its parent it fills. A "dialog template" opens over the
   application, so it fills no slot. The body is otherwise identical.        *)

LayoutDecl     = "layout", Ident, NL,
                 INDENT, StructureBody, DEDENT ;

ScreenTemplateDecl = "screen", "template", Ident, NL,
                 INDENT, { FitsSlotDecl | SlotDecl | OutletDecl | ArrangementDecl | TemplatePicker | SlotContentDecl
                         | InteractionBinding | UsesBehaviorDecl }, DEDENT ;

DialogTemplateDecl = "dialog", "template", Ident, NL,
                 INDENT, { SlotDecl | OutletDecl | ArrangementDecl | TemplatePicker | SlotContentDecl
                         | InteractionBinding | UsesBehaviorDecl }, DEDENT ;

(* Template picker metadata and the content a template provides for its own
   slots - Scene's ScreenTemplate/DialogTemplate DisplayName, Description,
   Metadata.Scopes and Content. A layout may declare "scopes" only.          *)

TemplatePicker = "display", String, NL
               | "description", String, NL
               | TemplateScopes ;

TemplateScopes = "scopes", ( TemplateScopeItem, { ",", TemplateScopeItem } | "none" ), NL ;

TemplateScopeItem = TemplateScope
                  | "slice", SliceKindList ;           (* narrows a slice scope *)

TemplateScope  = "application" | "module" | "feature" | "subfeature" | "slice" ;

SliceKindList  = SliceKindName, { "|", SliceKindName } ;

SliceKindName  = "statechange" | "stateview" ;         (* case-insensitive *)

(* Every layout, screen template and dialog template declares a "category" -
   a warning (PLAY0720) when it does not, an error in a blueprint package
   build, which treats warnings as errors.                                   *)

SlotContentDecl = "content", Ident, NL,
                 INDENT, { ScreenDirective }, DEDENT ;

FitsSlotDecl   = "fits", "slot", Ident, NL ;

StructureBody  = { SlotDecl | OutletDecl | ArrangementDecl | TemplateScopes | InteractionBinding | UsesBehaviorDecl } ;
(* At most one arrangement; a screen template has at most one fits slot. *)

SlotDecl       = Ident, [ SlotRole ], [ "routed", [ "by", Ident ] ], [ "primary" ], [ "optional" ], NL ;
(* Screenplay 5's "<slot> contributes <Point>" is an error since Screenplay 6
   (PLAY0895): write "outlet <Point> of navigation in <slot>".                *)
SlotRole       = "page" | "pane" | "panel" ;
(* A slot is a region content is placed in. The role and modifiers follow the
   name in this order and each is optional. Screenplay 5's "outlet" forms -
   "outlet <name>" in a structure (PLAY0893) or component (PLAY0890), under
   "navigate to" (PLAY0892) and "destination outlet" (PLAY0891) - are errors
   naming "screenplay migrate --from 5 --to 6"; write "slot <name>". *)

ArrangementDecl = "arrangement", "flow", NL,
                 INDENT, { ArrangementNode }, { WhenDecl }, DEDENT
                | "arrangement", "freeform", NL,
                 INDENT, { VariantDecl }, DEDENT ;

(* The tree hangs directly off "arrangement" - there is no separate block for
   it, so "template" means a screen or dialog template and nothing else. An
   arrangement is optional: a body of plain slot names is a complete
   declaration on its own.                                                   *)

ArrangementNode = ContainerDecl | ArrangementSlot ;

ContainerDecl  = ( "row" | "column" | "grid" ), [ "gap", Number ],
                 [ "columns", Number ], [ "rows", Number ],     (* grid only *)
                 [ "grow", [ Number ] ], [ "span", Number ], NL,
                 INDENT, { ArrangementNode }, DEDENT ;

ArrangementSlot = Ident,
                 [ "width", Number ],
                 [ "height", Number ],
                 [ "grow", [ Number ] ],
                 [ "span", Number ],
                 NL ;

WhenDecl       = "when",
                 ( "width", ArrangementSizeClass, [ ",", "height", ArrangementSizeClass ]
                 | "height", ArrangementSizeClass ), NL,
                 INDENT, { ArrangementNode }, DEDENT ;

(* What a layout or template lets whatever sits inside it configure, and the
   values an instance stores for it - Scene's ExposureDeclaration and
   InstanceContribution. A component is an identifier or a quoted exact
   stable id; values are typed literals.                                     *)

ExposureDecl   = "exposure", "for", Ident, NL,
                 INDENT, { ExposedProperty }, DEDENT ;

ExposedProperty = "property", ComponentPath,
                 [ "label", String ],
                 [ "operations", ( CollectionOperation, { ",", CollectionOperation } | "none" ) ],
                 [ "fields", ( Ident, { ",", Ident } | "none" ) ],
                 [ "reexposes", Ident ], NL ;

CollectionOperation = "add" | "remove" | "reorder" | "edit-fields" ;

InstanceDecl   = "instance", Ident, NL,
                 INDENT, { InstanceValue }, DEDENT ;

InstanceValue  = "set", ComponentPath, "=", Scalar, NL
               | "set", ComponentPath, StructuredBlock
               | "items", ComponentPath, NL,
                 INDENT, { ContributedItem }, DEDENT ;

ContributedItem = "item", ( Ident | String ), NL,
                 INDENT, { Ident, "=", Scalar, NL | Ident, StructuredBlock }, DEDENT ;

ComponentPath  = ( Ident | String ), ".", Ident, { ".", Ident } ;

VariantDecl    = "variant", "width", ArrangementSizeClass, ",", "height", ArrangementSizeClass, NL,
                 INDENT, { PlaceDecl }, DEDENT ;

PlaceDecl      = "place", Ident,
                 ( "hidden"
                 | "at", Number, ",", Number, "size", SizeValue, ",", SizeValue ),
                 NL ;

SizeValue      = "fill" | Number ;

ArrangementSizeClass = "compact" | "regular" ;

(* -------------------------------------------------------------- *)
(* Features                                                        *)
(* -------------------------------------------------------------- *)

Feature        = "feature", Ident, NL,
                 INDENT,
                   { DescriptionDecl | DocumentationDecl | PurposeReference | ProvideDecl
                   | AvailableDecl | AuthorizeDecl
                   | DependsOnDecl
                   | FileImport
                   | Feature
                   | ScenarioDecl
                   | SliceDecl
                   | ScreenDecl                       (* a free screen, adopted by slices *)
                   | ExampleDecl
                   | ContributionDecl
                   | OutletChangeDecl                 (* changes an outlet for its screens *)
                   | ToolbarDecl                      (* Screenplay 5; an error since 6 *)
                   | InteractionBinding
                   | UsesBehaviorDecl },
                 DEDENT ;

(* -------------------------------------------------------------- *)
(* Slices                                                          *)
(* -------------------------------------------------------------- *)

SliceDecl      = "slice", SliceType, Ident, NL,
                 INDENT, { DescriptionDecl | DocumentationDecl | PurposeReference | ProvideDecl | AvailableDecl | SlicePlacementDecl | FileDirective | SliceBody }, DEDENT ;

(* A linked copy of an event or read model declared in another slice, drawn again on this slice of the
   timeline. Presentation only: the executable model never sees it. PLAY0953 malformed, PLAY0954 unknown
   element (warning), PLAY0955 the slice declares it itself or shows it twice (warning). *)
SlicePlacementDecl = "shows", ( "event" | "readmodel" ), Path, NL ;

SliceType      = "StateChange" | "StateView" | "Automation" | "Translate" ;

(* Direction is source only (no executable model admits it): once, on Translate only. Omission is legacy inbound.
   Explicit direction refuses semantic compilation with PLAY0268 (#480). *)
TranslationDirectionDecl = "direction", ( "inbound" | "outbound" ), NL ;

SliceBody      = TranslationDirectionDecl
               | UsesScreenDecl
               | EventDecl
               | OperationDecl
               | CommandDecl
               | QueryDecl
               | ReadModelDecl
               | GraphDecl
               | ProjectionDecl
               | GraphProjectionDecl
               | ReducerDecl
               | CaptureDecl
               | SpecificationDecl
               | ExampleDecl
               | ReactionDecl
               | ScreenDecl
               | ConstraintDecl ;

ReadModelDecl  = "readmodel", Ident, NL,
                 INDENT, { DescriptionDecl | DocumentationDecl | FileDirective | PassiveDirective | ReadModelStream | SinkDirective | PropertyLine }, DEDENT ;

ReadModelStream = "stream", Ident, ".", Ident, NL ;
(* A readmodel body directive under command reads protected, for a passive model
   folded from one stream kind. It takes no stream id. A viable property reading
   and a viable stream reading are ambiguous (PLAY0505); if the source is known
   but its stream is missing, PLAY0504. Otherwise it remains a property. *)

GraphDecl      = "graph", Ident, NL,
                 INDENT, { DescriptionDecl | DocumentationDecl | FileDirective | SinkDirective | GraphNodeDecl | GraphEdgeDecl }, DEDENT ;

(* A graph declares the shape of a property graph: node labels with typed properties,
   exactly one of them "key" (PLAY0864), and edge types between declared labels
   (PLAY0865). A property is a primitive, a concept over one, or an array of those
   (PLAY0863). An edge is identified by (type, source key, target key), or also by
   the "identified by" property (PLAY0871). *)
GraphNodeDecl  = "node", Ident, NL,
                 INDENT, { PropertyLine }, DEDENT ;

GraphEdgeDecl  = "edge", Ident, "source", Ident, "target", Ident, [ "identified", "by", Ident ], NL,
                 [ INDENT, { PropertyLine }, DEDENT ] ;

PassiveDirective = "passive", NL ;
(* A bare readmodel body directive, never a header modifier. Defaults to active,
   never inferred. Repeated passive is idempotent (PLAY0858 Warning).
   Passive models are command-read-only (PLAY0859 Error); unused ones warn
   (PLAY0860). This is realization metadata, not portable ESM. *)

SinkDirective  = "sink", Ident, NL ;
(* A bare readmodel or graph body directive of the matching kind (PLAY0934).
   In a graph every sink line is the directive, and an undeclared name is
   PLAY0933. In a readmodel the line has the shape of a property, so it is the
   directive only when Ident is a sink the application declares, matched exactly;
   otherwise it stays the property named sink it always was. An escaped name
   ("@sink Type"), a collection, optional or modifier is always a property. A
   property whose type differs only in case from a declared sink warns
   (PLAY0939). A repeated identical directive warns (PLAY0937); two different
   sinks error (PLAY0936); a passive read model has no sink (PLAY0935).
   Realization metadata, not portable ESM. *)

ReducerDecl    = "reducer", Ident, "=>", Ident, NL,
                 INDENT, { DescriptionDecl | ObserverFilter | ReducerRule }, DEDENT ;

ReducerRule    = "on", Ident, NL,
                 [ INDENT, [ DescriptionDecl ], [ FileDirective | InlineBlock ], DEDENT ] ;

(* In an explicitly outbound Translate slice the "=>" target of a projection or
   reducer may name the slice's public event instead of a read model; resolution,
   not the parser, decides which (PLAY0618). The source-only form is refused for
   execution with PLAY0268 (#482). *)

(* A read model declares what it is, never what composes it. Whatever builds it
   - a projection or a reducer - names it with "=>", so the arrow always points
   the same way and a reader follows one direction to find where state comes
   from. Exactly one thing may build a read model; two builders leave no answer
   to which produced the value in front of you.                              *)

(* A reducer is for the views a projection cannot express - current state plus
   an event gives the next state. Each rule reduces one event, inline or from a
   file, against ReducerContext. Its State is null on the first event, because
   nothing built the instance before the first fold.                         *)

(* -------------------------------------------------------------- *)
(* Events                                                          *)
(* -------------------------------------------------------------- *)

(* Public visibility and origin are source only; PLAY0268 (#481) refuses binding. *)
EventOrigin    = "from", StringLiteral ;         (* nonblank opaque origin, not a path or name reference *)
EventDecl      = [ "public" ], "event", Ident, [ "generation", PositiveUInt32 ], [ EventOrigin ], NL,
                 INDENT, { FileDirective | EventMetadata | TagDecl | PropertyLine }, DEDENT ;

EventMetadata  = EventDescriptionDecl | DocumentationDecl | EventIdDecl ;

EventDescriptionDecl = "description", ( StringLiteral | EventFencedText ), NL ;
EventIdDecl    = "id", StringLiteral, NL ;        (* nonempty old persisted name; at most one *)
DocumentationDecl = "documentation", NL, INDENT,
                    "```markdown", NL, { AnyLine }, "```", NL, DEDENT ;

(* Without a marker the generation is 1. Declarations of the same event name in
   the same slice are complete, distinct revisions and must be numbered from 1
   consecutively. A different slice owns a different event contract.          *)

PositiveUInt32 = Digit, { Digit } ;              (* value 1..4294967294; 4294967295 is Chronicle's unspecified sentinel *)

TagDecl        = "tag", TagValue, NL ;

TagValue       = Ident
               | StringLiteral
               | "$context.", Path
               | "$identity.", Path
               | "$env.", Ident ;

Path           = Ident, { ".", Ident } ;

PropertyLine   = [ "@" ], Ident, TypeRef,
                 ( [ "generated" ], [ "identifier" ], [ "subject" ] | "key" ), NL ;
(* key is valid only on required, noncollection, top-level read-model properties.
   Explicit keys replace inference. Multipart key parts must be scalar. *)
(* subject is last and only valid on event properties: one required scalar identity
   per event generation, not pii/secret. It is report-only (PLAY0270), adding no ESM bytes.
   Read models are not yet supported; commands, types and responses refuse it. *)

(* "generated" is command-only and requires a required scalar generatable concept.
   Generated values and responses select ESM v7. Pre-generation references report
   PLAY0273. Generated concept rules select ESM V20: Refuted reports PLAY0688,
   Unproven reports PLAY0689, and Proven binds silently. *)

(* "identifier" is only accepted on a command property, and on at most one of
   them - it marks the property a runtime resolves the event source id from.  *)

TypeRef        = QualifiedName, [ "[]" ], [ "optional" | "?" ] ;
RequiredTypeRef = QualifiedName, [ "[]" ] ;

(* "optional" follows the complete type, including any collection marker.
   It is case-sensitive and contextual, not a reserved name. The attached ?
   suffix still parses, with information diagnostic PLAY0479; prefer optional. Modifiers cannot
   be repeated. Optional reads are not yet supported. *)

(* -------------------------------------------------------------- *)
(* Commands                                                        *)
(* -------------------------------------------------------------- *)

CommandDecl    = "command", Ident, NL,
                 INDENT,
                   { DescriptionDecl | DocumentationDecl | PropertyLine | ReadsDecl | AvailableDecl | AuthorizeDecl | ApproveDecl
                   | ValidateDecl | ProducesDecl | HandlerDecl | ConcurrencyDecl | CommandResponse | CommandStreamDecl | CommandCalendarDecl },
                 DEDENT ;

(* A command cannot have both produces and handler. At most one concurrency
   block; repeated authorize lines combine with and in authored order. *)

ApproveDecl = "approve", "by", Ident, NL ;
(* At most once per command. Names a policy requiring a role, or a persona with such a policy.
   Syntax only: executable binding refuses the clause (PLAY1256). *)

CommandCalendarDecl = "calendar", ( StringLiteral | "from", "$context.", QualifiedName ), NL ;
(* At most once per command (ESM v37). "from" names $context.timeZone or a declared member.
   See clocks-and-calendars.md for precedence between zone sources. *)

CommandStreamDecl = "stream", Ident, ".", Ident, NL,
                    [ INDENT, ( "streamId", "=", MappingSource, NL | CommandStreamIdParts ), DEDENT ] ;
CommandStreamIdParts = "streamId", NL, INDENT, { CommandStreamIdPart }, DEDENT ;
CommandStreamIdPart = Ident, "=", MappingSource, NL ;
(* A composite route maps every declared part exactly once, in any authored order.
   Part sources follow the scalar route rules; empty text parts are refused. *)

(* At most one authored command route, including on a handler command. It selects
   classification, not the identity destination supplied by for. Resolve exact
   headers once against the complete immutable compilation input and authoritative
   import placements: @stream Qualified.Type and modified property forms remain
   properties; production stream mappings remain payload. A uniquely owned route
   and a viable imported value type together produce blocking PLAY0505 with both
   candidates retained. A known source with missing/duplicate stream ownership
   produces PLAY0504. Neither resolved interpretation keeps legacy property syntax,
   including deeper legacy members and unknown-type evidence. A nested streamId
   does not force route interpretation; typo sources are not distinguishable from
   unresolved qualified property types by spelling alone. Every ambiguous or duplicate
   header is retained structurally in streamCandidates; stream holds at most one
   unambiguous route. Invalid candidate drafts support syntax JSON transport, but
   printing and folder expansion refuse them with InvalidSyntaxJson. *)

CommandResponse = "returns", [ "@" ], Ident, NL
                | "returns", NL, INDENT, ResponseField, { ResponseField }, DEDENT ;
ResponseField  = [ "@" ], LowerIdent, [ TypeRef ], "=", [ "@" ], LowerIdent, NL ;
(* At most one unconditional response. A two-token returns line refers to a source
   only when that source is another property of the same command. Otherwise it is
   a property declaration. @returns Type forces a property; returns @name forces
   a response. Types are inferred or must exactly match the direct source. *)

ReadsDecl      = "reads", Ident, [ "as", LowerIdent ],
                 [ "by", LowerIdent ], NL,
                 [ INDENT, ( ReadsByParts, [ ReadStream ] | ReadStream, [ ReadsByParts ] ), DEDENT ] ;
ReadStream     = "stream", Ident, ".", Ident, NL,
                 [ INDENT, ( "streamId", "=", MappingSource, NL | CommandStreamIdParts ), DEDENT ] ;
(* Only protected command reads may select a stream. One stream child is allowed;
   it supplies scalar or composite stream id mappings as declared by that stream.
   A source without a stream kind is refused (PLAY0781 all-streams). *)
ReadsByParts   = "by", NL, INDENT, ReadsKeyPart, ReadsKeyPart, { ReadsKeyPart }, DEDENT ;
ReadsKeyPart   = LowerIdent, "=", Path, NL ;
(* Named parts supply every read-model key part exactly once, from required
   noncollection compatible property paths. Literals are refused. *)

(* The read model a command consults before it decides. Declaring it puts the
   read model in scope for the rest of the command body, so a produces mapping
   can be fed from state - "consultantId = EngagementScope.consultantId" - and
   a validation rule can be stated against it. "by" names the command property
   the read model is looked up by, and is absent for a read model that is not
   looked up by a key. An alias is required for every instance when the same
   read model is read twice by one command. Aliases must be unique in that
   command and must not match a command property or the keywords "as", "by",
   or "reads". Under command reads protected, omitted by uses the command
   identifier; a by block remains authoring-only (PLAY0781 by-parts).
   An unambiguous view name and an alias may qualify paths in a
   require condition.                                                       *)

ConcurrencyDecl = "concurrency", NL,
                 INDENT, { ConcurrencyDim }, DEDENT ;

ConcurrencyDim = "eventSource", NL
               | "sourceType", Ident, NL
               | "streamType", Ident, NL
               | "streamId", Ident, NL
               | "events", Ident, { ",", Ident }, NL ;

AuthorizeDecl  = "authorize", PolicyRequirement, NL ;

AudienceDecl   = "audience", Ident, NL,
                 [ INDENT, [ DescriptionDecl ], DEDENT ] ;
RehearsalDecl  = "rehearsal", RehearsalName, NL,
                 [ INDENT, { DescriptionDecl | AvailableDecl | RehearsalAuthorize | RehearsalOverrides
                           | "grants", Ident, NL | "suspends", PartPath, NL }, DEDENT ] ;
                 (* at most one 'authorize' and one 'overrides'; with neither 'available' nor 'authorize' nobody may
                    select the rehearsal outside Development (PLAY1223, information) *)
RehearsalAuthorize = "authorize", Ident, NL ;           (* one declared policy over the caller alone: no inputs or reads *)
RehearsalOverrides = "overrides", ( "narrow" | "widen" ), "for", AudienceRequirement, NL,
                 [ INDENT, RehearsalAuthorize, DEDENT ] ;
RehearsalName  = Letter, { Letter | Digit | "-" } ;     (* at most 32 characters; not Production or Main; unique ignoring case *)
PartPath       = Ident, { "/", Ident } ;                (* Module, Module/Feature, Module/Feature/Slice, nested features between *)
AvailabilityDecl = "availability", Ident, NL,
                 [ INDENT, { DescriptionDecl | AvailabilityLine }, DEDENT ] ;
AvailabilityLine = "for", AudienceRequirement, NL
                 | "when", Condition, NL
                 | "with", AvailabilityRequirement, NL ;
AvailableDecl  = "available", AvailabilityLine ;
AudienceRequirement     = AudienceTerm, { ( "and" | "or" ), AudienceTerm } ;
AudienceTerm            = Ident | "not", Ident | "(", AudienceRequirement, ")" ;
AvailabilityRequirement = AvailabilityTerm, { ( "and" | "or" ), AvailabilityTerm } ;
AvailabilityTerm        = Ident | "(", AvailabilityRequirement, ")" ;
(* Audiences and availabilities decide whether a part of the model is there at all, before 'authorize'
   decides who may use it. A gate takes one form per line: 'for' names audiences, 'when' reads $context,
   'with' names a reusable availability; several 'available' lines on one construct all have to hold, and
   gates AND down the module, feature, slice and construct. A persona's 'audience' lines are authoring
   metadata only. $context.audiences holds the audiences of the tenant, the user and the system caller,
   and an unknown value never opens a gate. 'not' binds tighter than 'and', which binds tighter than 'or';
   it applies to one audience name, never to a group, to another 'not' or to an availability in 'with', and
   'not' of an unknown audience is unknown, so the part stays closed (ESM v58). A gate is also allowed on
   a screen 'action' and a screen 'data' element, where it can only narrow what the bound command or
   query allows (ESM v59). PLAY1130 to PLAY1141, PLAY1171 and PLAY1172. *)

PolicyRequirement = PolicyAll, { "or", PolicyAll } ;

PolicyAll      = PolicyRequirementOperand, { [ "and" ], PolicyRequirementOperand } ;

PolicyRequirementOperand = PolicyRef
               | "(", PolicyRequirement, ")" ;

PolicyRef      = Ident ;

(* Two policies written next to each other mean both, which is what "authorize
   A B" has always meant, and "and" says the same thing out loud. Combining is
   the language's one condition rule - "and" binds tighter than "or", both are
   left associative, parentheses override - so "A or B and C" groups here
   exactly as it groups in a policy. A requirement may continue on the next
   line at deeper indentation.                                              *)

ValidateDecl   = "validate", NL,
                   INDENT, ( { ValidationRule | RequireRule } | InlineBlock | FileDirective ), DEDENT ;

ValidationRule = Path, RuleOp, [ "severity", ValidationSeverity ], [ "message", LocalizableString ], NL,
                   [ INDENT, RuleImplementation, DEDENT ] ;

RequireRule    = "require", Condition, NL,
                   [ INDENT, { "severity", ValidationSeverity, NL
                             | "message", LocalizableString, NL }, DEDENT ] ;
(* At most one severity directive per require. *)

ValidationSeverity = "information" | "warning" | "error" ;

(* Severity defaults to error and affects presentation, not whether a failure rejects.
   A validation rule puts severity before the end-of-line message; require keeps
   both directives in its body so a condition is never confused with metadata. *)

(* A rule about the whole artifact rather than one of its properties, and where
   a rule that guards the domain lands - "the month is not already started".
   Its operands are properties of the artifact, or paths into state a "reads"
   declaration brought into scope. The Condition is the one every construct
   shares, so "and" and "or" mean here what they mean in a policy.          *)

RuleOp         = "not empty"
               | "max", Number
               | "min", Number
               | ">", Value
               | ">=", Value
               | "<", Value
               | "<=", Value
               | "==", Value
               | "!=", Value
               | "length", "==", Number
               | "contains", StringLiteral
               | "not", "contains", StringLiteral
               | "starts", "with", StringLiteral
               | "ends", "with", StringLiteral
               | "matches", ( "email" | StringLiteral )
               | "all", ">", Value
               | "all", ">=", Value
               | "rule", Ident ;

(* "email" is the one defined named match pattern. StringLiteral here holds an
   portable flagless JavaScript regular expression, not another named pattern;
   see Commands / Portable match dialect for admitted forms, escapes by context,
   refused constructs (PLAY0699) and substring-matching semantics.
   UTF-16 code units; $ means end of input, never before a trailing newline.
   At most 1000 source code units and 3000 expanded nodes: one per literal,
   class, anchor and optional/loop/alternative choice point. Counted repeats
   multiply the body by the upper bound, or by lower + 1 when unbounded,
   adding a choice point per optional copy (one loop when unbounded).      *)

(* RuleImplementation is only meaningful after "rule", Ident - the other RuleOp
   forms are already fully declarative and take no implementation body. *)
RuleImplementation = FileDirective
                    | InlineBlock
                    | CommandRuleImplementation ;
CommandRuleImplementation = "implementation", NL,
                    [ INDENT, { ImplementationHint | FileDirective | InlineBlock }, DEDENT ] ;
(* CommandRuleImplementation is accepted only on command property named predicates.
   Hints are ordered, nonblank quoted strings. Zero or one source: file OR tagged fence.
   Duplicate wrappers and wrapped/direct mixtures are errors. Pending is authoring-valid
   but fails executable binding with PLAY0268; attached wrappers keep the existing
   RulePredicate contract and do not change canonical ESM bytes. Concept predicates,
   builtins and whole-command validation do not accept the wrapper. *)

(* A RuleImplementation and a "validate" InlineBlock both compile against
   RuleContext. The rule implementation answers with a bool; the "validate csharp"
   block yields the message of every rule the artifact breaks -
   see Documentation/screenplay/context.md.                                  *)

Value          = Number | StringLiteral | "today" | "true" | "false" | "null" | Path ;

(* "max" and "min" take their meaning from the property type: a text length or
   a number's value. In a ValidationRule a Path operand names a member of an
   enum concept. ESM v26 admits same-primitive Date/DateTime comparisons in
   command require and produces when (required command properties or literals),
   and in command/property rules (literal only). Concept date rules, reaction
   where, read paths, context and today stay refused. DateTime compares UTC ticks.
   ESM v28 admits Uuid == and != (same concept when both sides are concepts, canonical
   literal) in command require and produces when; Uuid validation rules stay refused.
   ESM v88 admits "==" and "!=" null on a direct optional command property in a
   command's produces when only; "!=" lets that property fill a required event
   property. "null" on the left and in every other command condition is refused.
   See Documentation/screenplay/commands.md for the rules the executable model admits.                                                  *)

(* -------------------------------------------------------------- *)
(* Produces                                                        *)
(* -------------------------------------------------------------- *)

ProducesDecl   = "produces", ProductionReference, NL,
                   [ INDENT, { ForDecl | CommandStreamDecl | TagDecl | PropertyMapping }, DEDENT ]
               | "produces", "when", Condition, NL,
                   INDENT, ProductionReference, NL,
                   [ INDENT, { ForDecl | CommandStreamDecl | TagDecl | PropertyMapping }, DEDENT ],
                   DEDENT
               | InlineEventProduction
               | InlineOperationProduction ;

ProductionReference = Ident | QualifiedOperationReference ;
QualifiedOperationReference = Ident, ".", Ident, { ".", Ident } ;
(* A qualified production must resolve to an explicit operation declaration.
   Event productions retain their existing bare-name grammar and binding rules.
   Operations have no for destination or event metadata and do not participate
   in event destination defaults. Plain references never declare a target. *)

InlineEventProduction = "produces", "event", Ident, NL,
                        [ INDENT, { ForDecl | CommandStreamDecl | TagDecl | EventMetadata | TypedMapping }, DEDENT ] ;
TypedMapping   = [ "@" ], Ident, TypeRef, [ "subject" ], "=", MappingSource, NL ;
(* subject applies only to inline event mappings, not operation inputs. *)
ForDecl        = "for", MappingSource, NL ;

(* InlineEventProduction is allowed only inside commands. It declares a slice-owned
   generation-1 event; origin and generation are forbidden. Tags are event-type tags.
   At most one for, id, description and documentation directive is allowed.
   An inline omission means the command identifier only when no production names
   another source and no plain production omits for. Otherwise every destination
   must be explicit. Typed payload property names must be unique (PLAY0168).
   Plain omission retains legacy allocation semantics. ESM v7 commands with a generated
   identifier may route explicitly to another required scalar command property;
   named event sources and streams remain unadmitted.
   Unescaped namespace, sequence, correlation, causation, causedBy and occurred
   are reserved system-assigned metadata in both production forms. *)

(* At most one for directive in each production. A conditional production has
   one event child, not a list of alternative events. Conditions combine as
   policy conditions do - see the note under Policies. *)

Condition      = ConditionAnd, { "or", ConditionAnd } ;

ConditionAnd   = ConditionOperand, { "and", ConditionOperand } ;

ConditionOperand = ( Path | ClockOffset | DateOf ), CompOp, ( Value | ClockOffset | DateOf )
               | ArithmeticLeft, NumericCompOp, ( Path | Number )
               | "(", Condition, ")" ;
ArithmeticLeft = ArithmeticTerm, ( "+" | "-" ), ArithmeticTerm,
                 { ( "+" | "-" ), ArithmeticTerm } ;
ArithmeticTerm = Path | Number ;
NumericCompOp  = "==" | "!=" | ">" | ">=" | "<" | "<=" ;
(* ESM v70: ArithmeticLeft is only admitted in command require and produces when.
   Read paths are limited to require. Terms are required scalar Int or Decimal
   values. Write spaces around each sign. Terms are evaluated left to right. *)
ClockOffset    = ( "today" | "now" ), ( "+" | "-" ), ClockAmount, ClockUnit ;
ClockAmount    = Integer | Identifier | Identifier, ".", Identifier ;
ClockUnit      = "day" | "days" | "hour" | "hours" | "minute" | "minutes" ;
DateOf         = "date", "of", ( Path | ClockOffset ) ;
ClockOperand   = "today", [ ( "+" | "-" ), Integer, ( "day" | "days" ) ]
               | [ "date", "of" ], "now", [ ( "+" | "-" ), Integer, ClockUnit ] ;
(* Clock offsets and date-of are admitted in command conditions and validate
   comparison rules (ESM v37, decisions 0106/0107); elsewhere they report PLAY0268.
   Integer is nonnegative and at most 2147483647. ESM v69 admits a required
   Int or Decimal command property as the amount, or a protected read value
   in require only. today takes days only. ClockOperand in a mapping stays
   literal-only. Bare today/now remain paths;
   property names are not globally reserved by these contextual spellings.
   See clocks-and-calendars.md for the receipt-instant rule and admitted positions. *)

CompOp         = "==" | "!=" | ">" | ">=" | "<" | "<="
               | "contains" | "starts", "with" ;

(* The word operators compare text: "contains" for a substring anywhere,
   "starts with" for one at the beginning. "starts with" is two words because
   that is the phrase, so an operator is not always a single token.          *)

PropertyMapping = [ "@" ], Ident, "=", MappingSource, NL
                | [ "@" ], Ident, StructuredBlock ;

MappingSource  = Ident                         (* command property   *)
               | ClockOperand                  (* command produces event property only; ESM v62, PLAY1181, decision 0174 *)
               | ContextPath
               | IdentityPath
               | "$env.", Ident
               | "$strings.", Path
               | StringLiteral
               | Number
               | "true" | "false" | "null"
               | Expression ;

(* No method-call form is admitted outside inline code and capture backtick
   guards: '&&', '||' and calls in a raw expression warn PLAY1220. *)

(* Screenplay has no JSON. An object or a list is an indented block under the line
   that names it - see structured-values.md. A value written as inline JSON
   ({...} or [...]) is PLAY0833.                                         *)
StructuredBlock = NL, INDENT, ObjectMember, { ObjectMember }, DEDENT    (* object *)
                | NL, INDENT, ListItem, { ListItem }, DEDENT            (* list   *)
                | "none", NL                                            (* empty list *)
                | "empty", NL ;                                         (* object without members *)
ObjectMember    = MemberName, "=", Scalar, NL
                | MemberName, StructuredBlock ;
ListItem        = "item", Scalar, NL
                | "item", StructuredBlock ;
MemberName      = [ "@" ], Ident | StringLiteral ;     (* "@item" names a member item *)
Scalar          = StringLiteral | Number | "true" | "false" | "null" ;

(* A block whose first line is an "item" is a list; otherwise it is an object.
   Structured values are typed syntax in mapping sources; projection expressions
   accept them only in exact numeric mode.                               *)

(* The context paths mirror the members of CommandContext / QueryContext -
   see Documentation/screenplay/context.md. Everything after
   "identity.claims." is the name of a claim and is not checked.             *)

ContextPath    = "$context.", ContextRoot, { ".", Ident } ;

(* The caller root is equivalent to $context.identity; claim suffixes are opaque.
   Unknown properties warn with PLAY0155; a path is required. *)
IdentityPath   = "$identity.", IdentityProp, { ".", Ident } ;

ContextRoot    = "command" | "arguments" | "tenant" | "causedBy"
               | "causation" | "occurred" | "identity" ;

IdentityProp   = "id" | "name" | "userName" | "isAuthenticated"
               | "roles" | "claims" ;

Expression     = (* any other text is kept as an opaque raw expression; '&&', '||' and calls warn PLAY1220 *) ;

(* -------------------------------------------------------------- *)
(* Operations — syntax-only                                        *)
(* -------------------------------------------------------------- *)

OperationDecl  = "operation", Ident, NL,
                 INDENT, { DescriptionDecl | UsesSystem | OperationInput | OperationPhase }, DEDENT ;
InlineOperationProduction = "produces", "operation", Ident, NL,
                 INDENT, { DescriptionDecl | UsesSystem | TypedMapping | OperationPhase }, DEDENT ;
UsesSystem     = "uses", Ident, NL ;
OperationInput = [ "@" ], Ident, TypeRef, NL ;
OperationPhase = ( "execute" | "compensate" ), NL,
                 [ INDENT, { DescriptionDecl | FileDirective | InlineBlock | OperationImplementation }, DEDENT ] ;
OperationImplementation = "implementation", NL,
                 [ INDENT, { ImplementationHint | FileDirective | InlineBlock }, DEDENT ] ;

(* Operations are slice-owned and command-only; event and operation names share
   the slice namespace. Exactly one uses must resolve to a declared system.
   Each phase occurs at most once and owns at most one file OR tagged fence;
   wrapped and direct sources cannot mix. Hints are ordered and nonblank.
   Inputs cannot be identifier or generated properties. Code and phases are
   optional: intent-only and description-only forms remain valid authoring.
   New words are contextual, not globally reserved property names. Within an
   operation, @uses escapes an input named uses; event metadata input names
   also use @. Typed inputs named execute or compensate are not phase headers.
   Execution, failure fixtures and compensation are not admitted by any supported ESM version yet. *)

(* -------------------------------------------------------------- *)
(* Handler                                                         *)
(* -------------------------------------------------------------- *)

HandlerDecl    = "handler", NL,
                 INDENT, ( FileDirective | InlineBlock | HandlerImplementation ), DEDENT ;
HandlerImplementation = "implementation", NL,
                        [ INDENT, { ImplementationHint | FileDirective | InlineBlock }, DEDENT ] ;
ImplementationHint = "hint", StringLiteral, NL ;
(* The handler wrapper retains its existing contract: hints are ordered, nonblank quoted strings.
   At most one payload (file OR tagged fence); direct and wrapped sources cannot mix.
   A bare or hints-only implementation is pending, not executable.
   Operation phases and command property named rules also support a wrapper;
   forms on other owners are deferred. *)

(* -------------------------------------------------------------- *)
(* Queries                                                         *)
(* -------------------------------------------------------------- *)

QueryDecl      = "query", Ident, "=>", [ "observable" ], TypeRef, NL,
                 [ INDENT,
                     { DescriptionDecl | ByClause | FilterClause | QueryRowFilter | ScopeDecl
                     | AvailableDecl | AuthorizeDecl | PerformerDecl | QueryToneDecl | QueryComputeDecl
                     | CommandCalendarDecl },
                   DEDENT ] ;

(* "observable" qualifies the return type as a live read - the query keeps
   pushing as the read model changes. Without it the query answers once.      *)

ScopeDecl      = "scoped", "to", Ident, NL ;

(* What the caller sees, as distinct from who may call. Absent, a query is
   scoped to the tenant it runs for - the common case, so it stays unstated.
   "scoped to global" reaches past the tenant; "scoped to identity" narrows to
   the caller. The scope is a name rather than a closed set, because what
   scopes exist follows the identity model of whatever runs the document.   *)

ByClause       = "by", Ident, TypeRef, [ FromClause ], NL
               | "by", NL, INDENT, QueryKeyPart, QueryKeyPart, { QueryKeyPart }, DEDENT ;
QueryKeyPart   = Ident, TypeRef, [ FromClause ], NL ;
(* Single and block by forms are mutually exclusive. Single-instance queries
   supply every declared key part; collection queries may filter by a subset. *)
FilterClause   = "filter", Ident, TypeRef, [ FromClause ], [ "matching", Condition ], NL ;
QueryRowFilter = "filter", Condition, NL ; (* scalar row field vs literal, today or now; ESM v71 *)
(* A matching contains comparison may test a collection, or one direct member
   of its elements: <collection>[.<member>] contains <filter>. *)

QueryToneDecl  = "tone", Ident, NL, INDENT, QueryToneCase, { QueryToneCase },
                 [ "otherwise", RowTone, LocalizableString, NL ], DEDENT ;
QueryToneCase  = RowTone, LocalizableString, "when", Condition, NL ;
RowTone        = "success" | "warning" | "danger" ;
(* One block per query; a label may repeat only with the same tone. *)

QueryComputeDecl = "compute", Ident, "=", "days", "from", QueryDate, "to", QueryDate, NL ;
QueryDate      = "today" | Ident ;          (* Ident is a scalar Date field of the read model *)
(* At least one side is a field. The form parses, validates and prints, but binding
   reports PLAY0268 (#1600). *)

(* "from" fills a parameter from the query context instead of the caller.     *)

FromClause     = "from", MappingSource ;

PerformerDecl  = "performer", NL,
                 INDENT, ( FileDirective | InlineBlock ), DEDENT ;

(* A query that reads a graph returns an ordinary read model (decision 0139).
   See projections/graphs.md#reading-a-graph.                                 *)

GraphQueryDecl = "query", Ident, "=>", [ "observable" ], TypeRef, "graph", Ident, NL,
                 INDENT,
                   { DescriptionDecl | ByClause | FilterClause | AuthorizeDecl
                   | GraphMatch | GraphWhere },
                   GraphReturn,
                 DEDENT ;
GraphMatch     = [ "optional" ], "match", GraphNode, { GraphHop }, NL ;
GraphNode      = [ Ident, ":" ], Ident ;
GraphHop       = ( "-", [ Ident, ":" ], Ident, "->" | "<-", [ Ident, ":" ], Ident, "-" ), GraphNode ;
GraphWhere     = "where", GraphCondition, { "and", GraphCondition }, NL ;
GraphCondition = Ident, ".", Ident, "=", ( "$", Ident | Literal ) ;
GraphReturn    = "return", NL,
                 INDENT, { GraphAssignment | GraphCollect }, DEDENT ;
GraphAssignment = Ident, "=", Ident, ".", Ident, NL ;

(* A collect assigns a read-model property the rows reached along one edge from
   the query's root (decision 0163, ESM v54): a list of a composite type gets
   every row, an optional composite type the first or null. Each row line reads
   the reached node or the followed edge. A query that collects has one
   "match" of its root alone; a collect nested in a collect is PLAY1146.
   See projections/graphs.md#collect-nested-rows.                             *)

GraphCollect   = Ident, "=", "collect", Ident, GraphHop, NL,
                 INDENT, GraphAssignment, { GraphAssignment }, DEDENT ;

(* -------------------------------------------------------------- *)
(* Projections — PDL sub-language                                  *)
(* -------------------------------------------------------------- *)

ProjectionDecl = "projection", QualifiedName, [ "=>", QualifiedName ], NL,
                 INDENT, [ DescriptionDecl ], PDLBody, DEDENT ;

(* Variant groups omit the target: each variant names its read model.
   A non-variant projection in a Screenplay application needs a target to bind
   its read model. Standalone PDL also accepts a targetless header. *)

GraphProjectionDecl = "projection", Ident, "=>", "graph", Ident, NL,
                 INDENT, [ DescriptionDecl ], { GraphNodeBlock | GraphEdgeBlock }, DEDENT ;

(* Declared in a slice only (PLAY0877). Read-model constructs are refused (PLAY0872).
   Mappings are those of a read-model projection. See projections/graphs.md. *)
GraphNodeBlock = "node", Ident, NL,
                 INDENT, { GraphNodeFrom | GraphEvery | GraphNodeRemove }, DEDENT ;

GraphNodeFrom  = "from", Ident, "key", Expression, NL,
                 [ INDENT, { Mapping }, DEDENT ] ;

GraphNodeRemove = "remove", "with", Ident, "key", Expression, [ "detach" ], NL ;

GraphEdgeBlock = "edge", Ident, NL,
                 INDENT, { GraphEdgeFrom | GraphEvery | GraphEdgeRemove }, DEDENT ;

GraphEdgeFrom  = "from", Ident, "source", Expression, "target", Expression, [ "identified", "by", Expression ], NL,
                 [ INDENT, { Mapping }, DEDENT ] ;

GraphEdgeRemove = "remove", "with", Ident, "source", Expression, "target", Expression, [ "identified", "by", Expression ], NL ;

GraphEvery     = "every", NL,
                 INDENT, { Mapping }, DEDENT ;

PDLBody        = (* Projection Declaration Language grammar - covers the projection
                    directives (automap, sequence, file, key), the from/every/join/
                    children/nested blocks (including root-only "from", TypeRef, "key", Path,
                    "update", "only"), property mapping, expressions and removal
                    - see Documentation/screenplay/projections/grammar.md *) ;

(* -------------------------------------------------------------- *)
(* Captures — CDL sub-language                                     *)
(* -------------------------------------------------------------- *)

CaptureDecl    = "capture", Ident, NL,
                 INDENT, CDLBody, DEDENT ;

(* "source api" over an HTTP service can state where the list is and how to reach
   the next page: "response <path>", "paging url <path>" | "paging token <path>
   as <parameter>" | "paging link" and "pages <n>" (PLAY1296 - PLAY1300). *)

(* "source events" with one or more "from <Event>" lines reads the public events of
   another application in an explicitly inbound Translate slice (PLAY0619, PLAY0620);
   it is refused for execution with PLAY0268 (#483). *)

CDLBody        = (* Change Data Capture Language grammar - covers source/key/map
                    (including split), append/when (added, removed, template,
                    property, value-transition, or/and-chains), children and
                    nested - see Documentation/screenplay/captures/grammar.md *) ;

(* -------------------------------------------------------------- *)
(* Specifications — Given/When/Then sub-language                   *)
(* -------------------------------------------------------------- *)

ExampleDecl    = "example", Ident, ":", QualifiedName, NL,
                 [ INDENT, { DescriptionDecl | SpecificationEventSource | SpecificationStream | SpecificationNoStream | PropertyMapping | GeneratedFixture }, DEDENT ] ;

(* One typed fixture, never a caller, clock or sequence of steps. Its underlying
   declaration is an event, command or read model, not another example. Examples
   may be declared at document, module, feature or slice scope, and alongside
   specifications in a standalone specification document. *)

InlineFixtureAssignment = Path, "=", ConcreteValue ;

ScenarioDecl  = "scenario", Ident, NL,
                INDENT, [ DescriptionDecl ], { ScenarioSetup }, ScenarioStep, { ScenarioStep }, DEDENT ;
ScenarioStep  = "step", Ident, NL,
                INDENT, [ ScenarioCaller ], ScenarioAction, { SpecificationThen }, DEDENT ;
ScenarioSetup = SpecificationGiven ;  (* only event, readmodel, caller, clock or capture *)
ScenarioCaller = SpecificationGiven ; (* only caller or caller as *)
ScenarioAction = SpecificationWhen ;   (* excludes when redelivered *)

SpecificationDecl = "specification", Ident, NL,
                 INDENT, { DescriptionDecl | FileDirective | SpecificationParameter | SpecificationCase | SpecificationGiven | SpecificationWhen | SpecificationThen }, DEDENT ;

SpecificationParameter = "parameter", PropertyName, TypeRef, NL ;
SpecificationCase = "case", Ident, [ Path, "=", ConcreteValue ], NL,
                    [ INDENT, { Path, "=", ConcreteValue, NL }, DEDENT ] ;
CaseValue = "case.", PropertyName ;
(* CaseValue occupies a whole specification value position, including then error.
   Every case assigns every typed parameter once. Callers, clocks, redelivery
   locators, example bodies and structured-literal members exclude CaseValue. *)

GraphStep      = ( "has", "node", Ident, Expression
                 | "has", "edge", Ident, "from", Expression, "to", Expression, [ "identified", "by", Expression ] ), NL,
                 [ INDENT, { PropertyMapping }, DEDENT ] ;

GraphAbsence   = ( "no", "node", Ident, Expression
                 | "no", "edge", Ident, "from", Expression, "to", Expression, [ "identified", "by", Expression ] ), NL ;

SpecificationGiven = OperationFailureFixture
               | "given", "caller", "as", Ident, NL
               | "given", "caller", NL,
                 [ INDENT, { "authenticated", NL | "role", StringLiteral, NL | "claim", StringLiteral, "=", StringLiteral, NL }, DEDENT ]
               | "given", "identity", NL, INDENT, SpecificationIdentityMember, { SpecificationIdentityMember }, DEDENT
               | "given", "readmodel", QualifiedName, [ InlineFixtureAssignment ], NL,
                 [ INDENT, { PropertyMapping }, DEDENT ]
               | "given", "graph", Ident, NL,
                 INDENT, { GraphStep }, DEDENT
               | "given", "time", "zone", StringLiteral, NL
               | "given", "clock", StringLiteral, NL
               | "given", "capture", Ident, NL,
                 [ INDENT, { PropertyMapping }, DEDENT ]
               | "given", QualifiedName, [ InlineFixtureAssignment ], NL,
                 [ INDENT, { SpecificationEventSource | SpecificationStream | PropertyMapping }, DEDENT ] ;

SpecificationIdentityMember = ( "subject" | "name" | "userName" ), StringLiteral, NL ;
(* At most one given identity per specification, separate from given caller.
   At least one member; each may appear once and in any order. Omitted values
   become empty strings. ESM v85. *)

(* "given clock" states the ISO 8601 instant the scenario happens at - the
   occurrence time of everything it does. "given capture" states an earlier record
   of a capture's source, so a value transition has something to transition from. *)

SpecificationWhen = "when", QualifiedName, [ InlineFixtureAssignment ], NL,
                 [ INDENT, { SpecificationEventSource | PropertyMapping | GeneratedFixture }, DEDENT ]
               | "when", "append", QualifiedName, [ InlineFixtureAssignment ], NL,
                 [ INDENT, { SpecificationEventSource | SpecificationStream | PropertyMapping }, DEDENT ]
               | "when", "redelivered", QualifiedName, "to", QualifiedName, NL,
                 [ INDENT, { SpecificationEventSource | SpecificationStream | SpecificationNoStream | PropertyMapping }, DEDENT ]
               | "when", "clock", StringLiteral, NL
               | "when", "trigger", Ident, NL,
                 [ INDENT, { PropertyMapping }, DEDENT ]
               | "when", "capture", Ident, NL,
                 [ INDENT, { PropertyMapping }, DEDENT ]
               | "when", "query", QualifiedName, NL,
                 [ INDENT, { PropertyMapping }, DEDENT ] ;

(* One action per specification. "when clock" lets the clock reach an instant, so
   a reaction scheduled with "every" or "at" is due. "when trigger" fires an
   application trigger with the values it carries. "when capture" hands a capture
   one record of its source. "when query" performs a query with its arguments;
   its outcome is "then result", "then no result", "then denied", or one
   "then error" asserting a Validation rejection (ESM v18).                *)

GeneratedFixture = "generated", LowerIdent, "=", ConcreteValue, NL
                 | "generated", LowerIdent, StructuredBlock ;
ReturnExpectation = "then", "returns", ConcreteValue, NL
                  | "then", "returns", "value", StructuredBlock  (* an object or list response *)
                  | "then", "returns", NL, INDENT, ReturnField, { ReturnField }, DEDENT ;
ReturnField    = LowerIdent, "=", ConcreteValue, NL
               | LowerIdent, StructuredBlock ;
ConcreteValue  = ? a completely consumed scalar literal, without raw expressions ? ;
(* Generated fixtures and return expectations select ESM v7.
   Reached generation without a fixture is Unsupported(IdentityAllocation).
   Generated identifiers use SpecificationEventSource, not GeneratedFixture.
   Return expectations require a command and cannot accompany errors or denial. *)

OperationFailureFixture = "given", "operation", QualifiedName, "fails", NL ;
OperationExpectation = "then", "operation", QualifiedName, NL,
                 [ INDENT, { OperationValue }, DEDENT ] ;
OperationValue = Path, "=", ConcreteValue, NL ;
CompensationExpectation = "then", "compensated", QualifiedName, NL ;
(* Failure and compensation lines are leaves. Operation assertions may be partial
   but require compatible concrete values. All three require an operation-kind
   reference and a command action; compensation must be declared. These forms
   are syntax-only, not admitted by any supported ESM version yet. *)

SpecificationThen = ReturnExpectation
               | OperationExpectation
               | CompensationExpectation
               | "then", "readmodel", QualifiedName, [ "exactly" ], [ InlineFixtureAssignment ], NL,
                 [ INDENT, { PropertyMapping }, DEDENT ]
               | "then", "graph", Ident, NL,
                 INDENT, { GraphStep | GraphAbsence }, DEDENT
               | "then", "no", "readmodel", Ident, "for", Expression, NL
               | "then", "no", "readmodel", Ident, "for", StructuredBlock
               | "then", "query", QualifiedName, [ "exactly" ], NL,
                 [ INDENT, { SpecificationQueryDirective }, DEDENT ]
               | "then", "result", [ "exactly" ], NL,
                 [ INDENT, { PropertyMapping }, DEDENT ]
               | "then", "no", "result", NL
               | "then", "no", "events", NL
               | "then", "error", [ StringLiteral ], NL
               | "then", "denied", NL
               | "then", "events", "in", "any", "order", NL
               | InvocationExpectation
               | "then", QualifiedName, [ InlineFixtureAssignment ], NL,
                 [ INDENT, { SpecificationEventSource | SpecificationStream | SpecificationNoStream | PropertyMapping }, DEDENT ] ;

InvocationExpectation = "then", "invokes", QualifiedName, NL,
                 [ INDENT, { PropertyMapping }, DEDENT ] ;
(* An invocation the specification's own slice's reactions are expected to make,
   with the values it passes; unstated properties are not compared. Once one is
   stated, every invocation must match in count and order (any order under
   "then events in any order"). A reaction of the specification's own slice must
   invoke the command (PLAY0816). Executable from ESM v34. *)

SpecificationEventSource = "for", Expression, NL ;
SpecificationStream = "stream", Ident, ".", Ident, NL,
                 [ INDENT, ( "streamId", "=", ConcreteValue, NL | SpecificationStreamIdParts ), DEDENT ] ;
SpecificationStreamIdParts = "streamId", NL, INDENT, { SpecificationStreamIdPart }, DEDENT ;
SpecificationStreamIdPart = Ident, "=", ConcreteValue, NL ;
SpecificationNoStream = "no", "stream", NL ;
SpecificationTag = "tag", ( Ident | String ), NL ;
SpecificationNoTags = "no", "tags", NL ;
(* Only a then event takes SpecificationTag lines (ordered, exact, duplicates kept)
   or one SpecificationNoTags; the two never mix and take no children (PLAY1148).
   Tag expectations are executable from ESM v55. *)
(* A route occurs at most once. Then, redelivery locators and event examples
   accept no stream. Only event examples carry routes; steps replace inherited
   routes as a whole. Routed given and when append require for; then and
   redelivery locators may omit it. streamId is required exactly for
   scalar keyed streams. Composite streams instead require every declared named
   part exactly once, each a compatible concrete literal; neither form substitutes
   for the other. Empty text is refused, but whitespace is accepted.
   Routing lines under when Command are refused. Fixture routes and no stream
   assertions are admitted by ESM v8. Routed fixtures use
   their source's identifier type, with an unambiguous producer-type fallback.
   Redelivery is executable from ESM v17. *)

SpecificationQueryDirective = "arguments", NL,
                 [ INDENT, { PropertyMapping }, DEDENT ]
               | "result", NL,
                 [ INDENT, { PropertyMapping }, DEDENT ] ;

(* By default read-model and query-result property comparison is subset;
   "exactly" requires all properties. Event assertions are ordered and exact
   by default; "then events in any order" retains exact count and payload
   comparison while ignoring their order. Append actions are event occurrences,
   not commands; optional "for" asserts the typed event source (ESM v2). *)

(* "then no readmodel" requires a concrete key of the view identifier's type;
   it has no "exactly" qualifier or child mappings. It selects ESM v5, and
   contradicts "then readmodel" for the same view and key. *)

(* Repeat "result" to assert several results in authored comparison order. A
   "then query" with no result blocks asserts an empty result unless followed
   by "then denied" or a query validation "then error". A query error needs
   no action, exactly one queried call, one error, and no other outcomes,
   including no "then no result". It selects ESM v18. The query declaration
   supplies the result read-model type, so it is not repeated. *)

(* A bare "then error" states a rejection whose reason the specification does
   not name; the quoted form names it. Both match regardless of validation severity.
   For an actionless query they assert exactly Validation, not Contract,
   Unauthorized or Unsupported. A bare actionless error without a query is invalid. *)

(* -------------------------------------------------------------- *)
(* Event seeding                                                   *)
(* -------------------------------------------------------------- *)

SeedDecl       = "seed", [ StringLiteral ], NL,
                 INDENT, { SeedGroup | "position", Integer, Integer, NL }, DEDENT ;

SeedGroup      = "for", StringLiteral, NL,
                 INDENT, { SeedEvent }, DEDENT ;

SeedEvent      = Ident, NL,
                 [ INDENT, { PropertyMapping }, DEDENT ] ;

(* -------------------------------------------------------------- *)
(* Extension boundary                                              *)
(* -------------------------------------------------------------- *)

(* Construct keywords are closed and every accepted construct appears in this
   grammar. Inline language tags are open: the compiler carries a registered
   block as opaque text, but registration does not add a new host-language
   construct. Editor-only sub-language registrations are not valid Screenplay
   syntax until the compiler itself gains that construct. See
   sub-languages.md.                                                *)

(* -------------------------------------------------------------- *)
(* Constraints                                                     *)
(* -------------------------------------------------------------- *)

ConstraintDecl = "constraint", Ident, NL,
                 INDENT, [ DescriptionDecl ], ConstraintBody, DEDENT ;

ConstraintBody = { ConstraintOption }, UniquePropertyRule,
                   { UniquePropertyRule | ConstraintOption }
               | { ConstraintOption }, UniqueEventRule,
                   { UniqueEventRule | ConstraintOption }
               | { ConstraintOption | BufferOption }, OverlapRule,
                   { OverlapRule | ConstraintOption | BufferOption }
               | FileDirective ;  (* file <Path>: Chronicle IConstraint, uniqueness only;
                                     PLAY0396 warns; ESM rejects with PLAY0268 *)
UniquePropertyRule = "unique", Ident, { ",", Ident }, "on", Ident, NL ;
UniqueEventRule = "unique", "event", Ident, NL ;
OverlapRule = "no", "overlap", Ident, IntervalEnd, "on", Ident,
              [ "per", Ident, { ",", Ident } ], NL ;
IntervalEnd = "for", ( Integer | Ident ), ClockUnit | "until", Ident ;
BufferOption = "buffer", ( "before" | "after" ), Integer, ClockUnit, NL ;
ConstraintOption = "released", "by", Ident, NL
                 | "message", String, NL
                 | "ignore", "casing", NL ;  (* property rules only *)

(* -------------------------------------------------------------- *)
(* Reactions and triggers                                          *)
(* -------------------------------------------------------------- *)

ReactionDecl   = "reaction", Ident, NL,
                 INDENT,
                   { DescriptionDecl | DocumentationDecl | ObserverFilter | ReactionIdentityDecl | TriggerClause | WhereDecl },
                 DEDENT ;

ReactionIdentityDecl = "runs", "as", "system",
                       [ "role", String, { "and", "role", String } ], NL ;
(* Identity is one reaction-level line, at most once; roles are nonempty, distinct
   quoted literals. It prints after documentation and before the first trigger.
   Admitted by released ESM v10; system claim conditions are unknown. *)

ObserverFilter = "from", Ident, [ ".", Ident ], NL ;
(* At most one leaf filter. Source and optional stream use stored names.
   Stream ids are not filtered; unrouted facts never match. A filtered reaction
   uses only declared-event triggers. Production routes are command-event-only,
   occur at most once per production, and replace the whole command route. *)

(* A reaction needs at least one trigger and at most one where condition.
   A trigger with no body is a complete statement of intent - the reaction runs
   when that happens. The file reference and the inline block are optional
   realization metadata.                                                      *)

TriggerClause  = TriggerSource, NL,
                 [ INDENT,
                     { DescriptionDecl | TriggerValue | ReadsDecl | ProducesDecl
                     | InvokesDecl | FileDirective | InlineBlock },
                   DEDENT ] ;

TriggerSource  = "when", Ident                      (* event, declared or registered trigger *)
               | "when", Ident, ".", Ident          (* a trigger of a system's extension; extension-contracts.md *)
               | "every", Integer, IntervalUnit     (* every 15 minutes                      *)
               | "at", Time, [ "on", ( Weekday | "day", Integer ) ] ;

IntervalUnit   = "second"  | "seconds"
               | "minute"  | "minutes"
               | "hour"    | "hours"
               | "day"     | "days" ;

Weekday        = "Monday" | "Tuesday" | "Wednesday" | "Thursday"
               | "Friday" | "Saturday" | "Sunday" ;

Time           = Digit, Digit, ":", Digit, Digit ;   (* 24 hour, HH:mm *)

(* A bare name selects a value the occurrence carries, so it is written without a
   type - the shape belongs to the event or the trigger declaration.          *)

TriggerValue   = [ "@" ], Ident, [ TypeRef ], NL ;

(* Under a reaction trigger, ReadsDecl's "by" names one of its selected
   TriggerValues. Clock sources take no values, so they cannot use "by".
   Repeated views require distinct aliases, which must not match trigger values.
   "@reads" selects a trigger value
   named reads; "for each <View>" is reserved, not admitted here. Reactions
   do not yet bind in the executable semantic model. *)

WhereDecl      = "where", Condition, NL ;

(* The trigger declaration. It says the name exists and what an occurrence hands
   the reaction - never what makes one occur, which belongs to whatever provides
   it. That boundary is what lets the set of triggers be open.                *)

TriggerDecl    = "trigger", Ident, NL,
                 INDENT, { DescriptionDecl | FileDirective | TriggerValue }, DEDENT ;

InvokesDecl    = "invokes", Ident, NL,
                 [ INDENT, { PropertyMapping | RefusalBranch }, DEDENT ] ;
RefusalBranch  = "on", "refused",
                 [ "by", ( "validation" | "authorization" | "constraint", [ QualifiedName ] ) ], NL,
                 INDENT, ( "acknowledge", NL | ProducesDecl, { ProducesDecl } ), DEDENT ;
RefusalValue   = "$refusal.", ( "reason" | "constraint" | "message" ) ;

(* Refusal branches and values are executable from ESM v19.
   "when redelivered" and "then no events" are executable from ESM v17.
   Branches are ordered; bare refusal excludes authorization. RefusalValue is
   a String source only in branch event mappings; constraint requires a
   "by constraint" selector. Branches cannot produce operations or inline events.
   Redelivery names one compatible event-trigger reaction and locates exactly
   one given event by optional "for" and all stated values, without appending it.
   "then no events" asserts the action appended nothing, also after "when append",
   and is executable from ESM v17; it cannot accompany events, event-order, error or denial expectations. *)

(* What the reaction sets off. Plain "produces" has the same form as on a command;
   InlineEventProduction is not allowed inside reactions.
   A command is not produced but asked for, so it is "invokes" - an event is a
   fact the reaction appends, a command is an intent it hands on, and something
   else may still reject it. One word for both would say those are the same
   kind of consequence.                                                      *)

(* -------------------------------------------------------------- *)
(* Screens                                                         *)
(* -------------------------------------------------------------- *)

(* A screen binds to a query, a command or another screen by name. A bare name
   resolves from the inside out - the slice it is written in, then the feature,
   then the module, then the document - and the innermost match wins, so a
   slice keeps its own vocabulary. A name matching two declarations equally
   well is a warning naming both, never a silent pick. Qualify with the scope
   that holds it - "Queue.All", "Preparation.Queue.All" - to reach across.  *)

ScreenDecl     = "screen", Ident, NL,
                 INDENT, [ DescriptionDecl ], { AvailableDecl }, { ScreenVisualDecl }, ScreenBody, { ScreenContributionDecl | OutletChangeDecl }, DEDENT ;

(* A sketch, an HTML/CSS mockup page or an image the screen carries, stored beside the model and named by a
   path relative to the model root. Authoring metadata: kept, printed and exported, never executable.
   PLAY0950 no path, PLAY0951 an image that is not PNG/JPG/GIF/SVG/WebP or a mockup that is not .html/.htm
   (warning), PLAY0952 the file is not there when the model is opened (warning). *)
ScreenVisualDecl = ( "sketch" | "mockup" | "image" ), FilePath, NL ;

(* Content a screen contributes to an outlet elsewhere in the tree -
   Scene's Screen.Contributions.                                             *)

ScreenContributionDecl = "contribute", "to", Ident, [ "order", Integer ], NL,
                 INDENT, { ScreenDirective }, DEDENT ;

ScreenBody     = FileDirective                          (* full external file  *)
               | { ScreenDirective } ;                  (* declarative levels  *)

ScreenDirective = DataDecl
               | ActionDecl
               | SectionDecl
               | ToolbarDecl
               | TemplateRef
               | InteractionBinding
               | UsesBehaviorDecl
               | InlineBlock ;

(* A screen, a section and a filled slot attach interactions the same way a
   module or feature does - see interactions.md.                              *)

(* A screen toolbar holds items - an action, a navigation or a dialog entry - and
   buttons. A feature or module "toolbar" is a Screenplay 5 form and an error
   since Screenplay 6 (PLAY0896): write "outlet <name> extends". A button invokes a State Change slice: the slice names the command
   and the dialog it opens over the page. "slice" is a dotted path
   Module.Feature.Slice or any unambiguous suffix of it; without one the button
   invokes nothing and warns. Item and button ids are unique in the toolbar.   *)

ToolbarDecl    = "toolbar", Ident, NL,
                 [ INDENT, { ToolbarItem | ToolbarButton }, DEDENT ] ;

ToolbarItem    = "item", Ident, "action", QualifiedName, [ ActionSubject ], [ "label", LocalizableString ], NL,
                 [ INDENT, { "parameter", Ident, "from", (* UI binding *) NL
                           | "label", LocalizableString, NL
                           | "icon", ( Ident | String ), NL
                           | PropertyChoice | ToolbarConfirm }, DEDENT ]
               | "item", Ident, "dialog", QualifiedName, NL,
                 [ INDENT, { "label", LocalizableString, NL
                           | "icon", ( Ident | String ), NL
                           | ToolbarConfirm }, DEDENT ]
               | "item", Ident, "navigate", "to", QualifiedName, NL ;

ToolbarButton  = "button", ( Ident | String ), "title", LocalizableString,
                 [ "slice", QualifiedName ],
                 [ "emphasis", ( "primary" | "secondary" | "quiet" ) ],
                 [ "icon", ( Ident | String ) ], [ "runs", ( "close" | "submit" | "refresh" ) ], NL,
                 [ INDENT, { AuthorizeDecl | ToolbarConfirm | OutletPosition | PropertyChoice }, DEDENT ] ;

(* Only a button that opens a slice's command screen or an action item can choose a command input.
   Only one choice per non-generated input. *)
PropertyChoice = "choose", Ident, "from", "query", QualifiedName, "show", Ident, NL ;

ToolbarConfirm = "confirm", LocalizableString, NL ;   (* asked before the command runs or the dialog opens *)

DataDecl       = "data", RequiredTypeRef, "via", "query", QualifiedName,
                 [ "by", Ident ], NL,
                 [ INDENT, { AvailableDecl }, DEDENT ]
               | NeedDecl ;

(* An available gate on a data element, as on an action element below, can only narrow what the bound
   query allows (ESM v59). PLAY1172 warns when it can be on while the query is not available.          *)

(* A need: data a free screen reads and an adopting slice provides. The type is a shape name, a list
   when it ends in "[]"; "as" tells two needs of one shape apart, and the alias names the need in the
   screen's directives and in the provision. A malformed data directive is PLAY0104.                  *)
NeedDecl       = "data", Ident, [ "[]" ], [ "as", Ident ], NL ;

(* A shape is the typed contract of the data a screen needs. Fields are written like a read model's
   properties but carry no key, identifier, subject or generated modifier; a shape is declared once, at the
   top level of a document. PLAY1149 malformed or misplaced, PLAY1151 declared twice.                       *)
ShapeDecl      = "shape", Ident, NL,
                 INDENT, [ DescriptionDecl ], { PropertyDecl }, DEDENT ;

(* A slice adopts a screen declared elsewhere and provides each need from a query of its own. A mapping
   says which read model path provides a field whose name differs. PLAY1150 malformed, PLAY1154 adopted
   twice, PLAY1155 a need is not provided, PLAY1156-PLAY1163 the provision does not hold, PLAY1164 a free
   screen nothing adopts is design-only.                                                                  *)
UsesScreenDecl = "uses", "screen", Ident, NL,
                 [ INDENT, { ProvisionDecl }, DEDENT ] ;
ProvisionDecl  = "data", Ident, "via", "query", QualifiedName, [ "by", Ident ], NL,
                 [ INDENT, { Ident, "from", Path, NL }, DEDENT ] ;

ActionSubject  = "for", ( "item" | "screen" ) ;

ActionDecl     = "action", QualifiedName, [ ActionSubject ], [ "label", LocalizableString ], NL,
                 [ INDENT, { ActionOption }, DEDENT ]
               | "action", LocalizableString, [ ActionSubject ], NL,
                 INDENT, { ActionAlternative | ActionOtherwise | NavigateDecl }, DEDENT ;

ActionAlternative = "when", Condition, "execute", QualifiedName, NL,
                    [ INDENT, { InteractionArgument }, DEDENT ] ;
ActionOtherwise   = "otherwise", "hidden", NL
                  | "otherwise", "execute", QualifiedName, NL,
                    [ INDENT, { InteractionArgument }, DEDENT ] ;
(* A guarded action requires at least one alternative; otherwise is optional,
   occurs once after all alternatives, and hidden has no arguments. At most one
   navigate is allowed. Conditions compare item.<field>[.<field>...] to literals;
   ordering requires numbers, contains / starts with require strings. *)

ActionOption   = NavigateDecl
               | InteractionArgument
               | AvailableDecl                       (* a plain command action only, ESM v59 *)
               | "label", LocalizableString, NL
               | "presentation", Ident, LocalizableString, NL ;
(* Action presentation requires an explicit "for item" on a plain command action.
   Keys are unique and placement is nonempty. "row-menu" requests advisory grouping;
   unknown keys and nonempty placement values are retained. No hint means the flat
   action bar, regardless of action count. Guarded actions do not accept it. *)

NavigateDecl   = "navigate", "to", QualifiedName, [ "by", Ident ], NL,
                 [ INDENT, { NavigateOption }, DEDENT ] ;

NavigateOption = "route", LocalizableString, NL
               | "slot", Ident, NL
               | "parameter", Ident, "from", ( "data" | "query" | "component" | "literal" ), (* binding *) NL
               | "parameter", Ident, "from", "literal", (* modifiers *) StructuredBlock ;

TemplateRef    = "template", TemplateRefName, NL,
                 INDENT, { FilledSlot }, DEDENT ;

(* An own template by name, or a template a blueprint package ships with the
   semver range of the blueprint the author accepts. The same reference
   assigns a default template at application, module, feature or slice scope
   ("template" on its own line, no body).                                    *)

TemplateRefName = Ident
                | "blueprint", Ident, Ident, [ "version", String ] ;

FilledSlot     = Ident, NL,
                 [ INDENT, { ScreenDirective }, DEDENT ] ;

SectionDecl    = "section", Ident, NL,
                 INDENT, { ScreenDirective | WidgetDecl }, DEDENT
               | "title", LocalizableString, NL ;

WidgetDecl     = ( "table" | "summary" ) , ( TypeRef | Ident ), NL,
                 [ INDENT, { WidgetOption }, DEDENT ] ;

WidgetOption   = "column", Ident, [ "label", LocalizableString ], NL
               | "field",  Ident, "label", LocalizableString, NL
               | "on", "row-click", NavigateDecl
               | TableSearch ; (* table only *)
TableSearch    = "search", "sets", Path, ".", Ident, [ "label", StringLiteral ], NL ;

(* -------------------------------------------------------------- *)
(* Shared                                                          *)
(* -------------------------------------------------------------- *)

DescriptionDecl = "description", ( StringLiteral | FencedText ), NL ;

FencedText     = NL, INDENT, ( "```text" | "```" ), NL, { AnyLine }, "```", DEDENT ;
EventFencedText = NL, INDENT, ( "```text" | "```markdown" | "```" ), NL, { AnyLine }, "```", DEDENT ;
(* Bare description fences are accepted for compatibility with warning PLAY0397.
   Only event descriptions accept the markdown tag; documentation requires it. *)

LocalizableString = StringLiteral
               | "$strings.", Path ;

FileDirective  = "file", FilePath, NL ;
FilePath       = (* repository relative path, never absolute *) ;

(* One keyword, and the construct it sits on says which of the language's two
   file relationships is meant. On a construct that HAS an implementation - a
   handler, a performer, a reducer rule, a reaction trigger, a rule predicate,
   a constraint, a screen - it stands in for the inline body: the implementation
   lives there. A constraint file names a Chronicle IConstraint class, which can
   declare only uniqueness; prefer the portable unique forms instead. On a pure
   declaration - concept, type, event, readmodel,
   projection, slice, specification, trigger - there is no body to delegate, so
   it can only say which file realizes the declaration. Those are different
   relationships, but the construct already decides which one, so a second
   keyword would say nothing the reader does not already know and would be one
   more word to learn.

   A path is repository relative, so it means the same thing on every machine,
   and it is never resolved by the compiler - a document is read in a designer,
   in a build and where the tree is absent, so a path that has gone stale must
   not be what makes a valid document invalid. An absolute one is reported as a
   warning, because it is wrong without looking anything up.

   In a block that also reads property lines - event, readmodel, type - the
   directive is told from a property named "file" by shape: a type reference is
   a bare identifier, so a value carrying a separator or an extension is a path
   and nothing else, and the property wins the tie. This is the rule
   "description" already follows in the same blocks. A trigger body reserves the
   word outright, as it always has, so a trigger value named after it is written
   "@file".                                                                  *)

InlineBlock    = "```", LanguageTag, NL, { AnyLine }, "```", NL ;

(* The fence's info string is the one place a block names its language. The
   earlier forms - "validate csharp" on the keyword line, and a language tag on
   its own line above a bare fence - still parse, with a deprecation warning
   (PLAY0397), and print back in the form above.                            *)
LanguageTag    = "csharp" | "java" | "typescript" | "react" | "html" | "sql"
               | (* any language registered with the compiler *) ;

(* The six above are what the language ships with: both compilers recognize
   them and the editors highlight them. Recognition preserves an opaque body;
   it does not promise execution or rendering - the Cratis target refuses Java
   bodies, which are for targets that render Java. A consumer adds to the
   set by handing the compiler a language registry; the compiler then
   carries a registered block as text without claiming to read it. See
   sub-languages.md.                                                        *)

StringLiteral  = '"', { StringChar }, '"' ;
StringChar     = ? any char except '"', '\' and newline ? | Escape ;
Escape         = "\", ( '"' | "\" | "n" | "r" | "t" ) ;
Number         = LegacyNumber | ExactNumber ;
LegacyNumber   = [ "-" ], Digit, { Digit }, [ ".", Digit, { Digit } ] ;
ExactNumber    = LegacyNumber, [ Exponent ] ;
Exponent       = ( "e" | "E" ), [ "+" | "-" ], Digit, { Digit } ;
(* Select LegacyNumber without a preamble and ExactNumber with "numbers exact"
   for scalar tokens, including the scalars inside a structured block.
   Exact values must be representable without rounding: after normalization,
   the unsigned coefficient is at most 79228162514264337593543950335 and the
   scale is 0..28. Complete out-of-range tokens are errors, never Double or raw
   fallbacks. Canonical text is fixed-point without insignificant zeros;
   every spelling of zero becomes 0. No leading plus, hex, separators, suffixes
   or special values are numeric literals. *)
Integer        = Digit, { Digit } ;
Ident          = Letter, { Letter | Digit | "_" } ;
LowerIdent     = ( "a".."z" | "_" ), { Letter | Digit | "_" } ;
Letter         = "A".."Z" | "a".."z" ;
Digit          = "0".."9" ;

NL             = ? newline ? ;
INDENT         = ? increase in indentation level ? ;
DEDENT         = ? decrease in indentation level ? ;
AnyLine        = ? any text until newline ? ;
```

Descriptions on concepts, policies, constraints, projection headers, screens and forms are report-only body metadata. The canonical forms above put them first, before `file`; source may place them later. They never satisfy a policy implementation, constraint rule or projection directive requirement, and do not add markdown `documentation` to these kinds. In an enum, bare `description` without an indented fence remains a value and prints as `@description`.

## Executable-model support and diagnostics

The grammar includes authoring forms that are not executable. These notes describe which forms are
admitted by the executable semantic model (ESM) and which diagnostics apply.

> Operations, operation phases and their specification forms in this grammar, and systems that declare no ability, are syntax-only authoring. These constructs are not admitted by any supported executable model (ESM) version yet (`PLAY0268`); see [Operations and external systems](operations.md). A phase source or wrapper is not an admitted executable implementation role.

> [Event sources, source-owned streams and command stream routes](event-sources.md), specification routes and composite stream ids are admitted by executable semantic model (ESM) v8. Command mappings may read direct, required, non-collection, non-generated inputs or literals; property paths remain refused with `PLAY0268`, and attached file/inline handler routes require a constrained implementation attachment (`PLAY0800`). Pending command handler intents with unconditional `produces` select ESM v23: the body owns payload values and `produces` doubles as result contract v1 (`PLAY0695`). No productions and conditional productions refuse binding with `PLAY0696` and `PLAY0697`. Production route overrides and reaction/reducer observer filters select ESM v10. Flat composite read-model keys, complete caller-supplied optional single-instance queries by parts, and root projection/removal parts keys select ESM v27. Collection by-block queries, context-sourced parts and non-optional single-instance returns remain `PLAY0268`. New concurrency flags, occurrence time and constraint scopes remain unadmitted.

> Caller-supplied equality `filter` parameters on collection queries are admitted by ESM v14. Names match scalar primitive/concept/enum read-model properties, with the same nominal type ignoring optionality. `T optional` permits omission; supplied null is refused. `by` and supplied filters combine with AND. Context-sourced and single-result filters, and explicit query scopes remain unadmitted (`PLAY0268`). A query a performer answers is opaque realization metadata (`PLAY0270`, informational): it is left out of executable queries and specifications. It cannot declare its own `available` gate (`PLAY1263`); put the gate on the enclosing slice or answer the query without a performer. Collection specification rows compare without regard to order. See [Queries](queries.md).

Concept `generate` strategies uuid, uuidv7, ulid, typeid, nanoid and bytes are admitted by ESM v15. Unmodified Uuid `generate uuid` is the implicit default and selects no new version. Pattern (String), random (Int) and constrained `generate rule` are admitted at ESM v21; a named rule needs an unmarked String concept and exactly one file or tagged inline body, and binds as an implementation requirement. Sequence is reserved. Generation breadth is tracked in [#614](https://github.com/Cratis/Screenplay/issues/614). Rules on generated concepts select ESM V20 and report Proven, Refuted (`PLAY0688`) or Unproven (`PLAY0689`) consistency. Explicit generation with compliance markers remains refused. See [Generated values](generated-values.md).

Event `id` pins that differ from the display name select ESM v16 and carry the effective stored type name as `storedName`; equal-name pins keep the earlier version and bytes. Invalid identifier pins, generation disagreements and duplicate stored names are binding errors. See [Events](events.md).

## Declarative first — `file` is never required

Screenplay's workflow is *author the document first, then Stage performs it*. That only holds if the language can describe everything **before any code exists**, so the language guarantees one thing:

> **A document must be expressible — and meaningful — with zero `file` references.**

`file <path>` is **realization metadata**: a pointer attached once a slice has been implemented. It is an alternative to a declarative body, never the only way to give a construct meaning. Hand-authored documents precede code and *gain* `file` lines as slices get built; generated documents arrive with them already attached. Same language, two directions.

| Construct | Declarative story | Realization escape hatch |
| --- | --- | --- |
| `concept` / `type` | primitive or properties, attributes, `validate` | a ```` ```csharp ```` block under `validate` |
| `command` | `produces` with mappings and conditions | `handler` |
| `query` | `=>` return type with optional `observable`, `by`/`filter`, `description` | `performer` |
| `policy` | `require` conditions | inline `csharp` |
| `reaction` | `description` on the reaction and on each trigger, plus trigger `reads`, `produces` / `invokes` / `where` | `file` / inline block |
| `screen` | title, sections, tables, `data`, `action`, `navigate`, `template` | `file` |
| `constraint` | `unique …` forms | `file` |
| `projection` / `capture` | fully declarative (PDL / CDL) | — |

## The other `file` — where a declaration is realized

The table above is `file` standing in for an implementation. A **declaration** has no implementation to stand in for, so on `concept`, `type`, `event`, `readmodel`, `projection`, `slice`, `specification` and `trigger` the same keyword says something else: **which file realizes this declaration**.

```screenplay
concept InvoiceId : Uuid
  file Invoicing/InvoiceId.cs
```

```screenplay
slice StateChange RegisterInvoice
  file Invoicing/RegisterInvoice/RegisterInvoice.cs

  event InvoiceRegistered
    file Invoicing/RegisterInvoice/RegisterInvoice.cs
    invoiceId InvoiceId
```

One keyword covers both, because the construct it sits on already decides which is meant — a second word would carry no information a reader does not already have, and would be one more thing to learn. It changes nothing about the guarantee above: a declaration still says everything it says without a `file`, and adding one never replaces any part of it. A `projection` still needs its blocks, an `event` still needs its properties.

Two rules follow from a path being data rather than a claim about a machine:

- **Repository relative, never absolute** — the same path means the same thing wherever the document is read. An absolute one is a warning ([`PLAY0264`](diagnostics.md)), not an error.
- **Never resolved** — the compiler does not look for the file. A document is read in a designer, in a build and on a machine where the tree is absent, so a path that has gone stale is not what makes a valid document invalid. Whatever *can* resolve paths decides for itself what an unresolvable one means.

In `event`, `readmodel` and `type` — the bodies that also read property lines — `file` is told from a property named `file` by shape. A type reference is a bare identifier, so a value carrying a separator or an extension is a path and nothing else, and a property wins the tie:

```screenplay
type Upload
  file Attachment
  size Int
```

That is a property named `file` of type `Attachment`, exactly as it was before the directive existed. A `trigger` body reserves the word outright, as it always has, so a trigger value named after it is written `@file`.

So this is a complete, valid statement of intent for a reaction nobody has written yet:

```screenplay
reaction AcceptedInvitationProvisioner
  description "Provisions the account when an invitation to join is accepted"
  when InvitationAccepted
```

Any construct added to the language follows the same rule: declarative meaning first, code pointer optional.

## Keyword escape

Screenplay is line based: a block decides what a line is from its first word. That makes a handful of words reserved inside each block, and `description` or `tag` is an ordinary name for a domain field.

Most of the time shape settles it. The directives that take no operand cannot be confused with a property, so a line with property shape is a property:

```screenplay
command RegisterInvoice
  description String     // a property called description
  description "Registers a new invoice"   // the directive
```

The same holds for `validate`, `handler` and `concurrency`.

Where shape cannot settle it - `authorize CanManageInvoice` and `tag Audit` are legitimate directives *and* legitimate property lines - prefix the name with `@`:

```screenplay
command RegisterInvoice
  @authorize AuthorizationCode   // a property called authorize
  authorize  CanManageInvoice    // the directive

event InvoiceRegistered
  @tag TagType                   // a property called tag
  tag  audit                     // a static tag
```

The escape works wherever a name of your choosing meets a reserved first word - property lines, property mappings, enumeration values, and projection `from` mappings (`@key`, `@parent`). The `@` is not part of the name, and the printer puts it back when it is needed.

| Block | Reserved first words |
|---|---|
| `command` body | `authorize`, `produces`, `reads` (`approve`, `description`, `validate`, `handler` and `concurrency` resolve by shape) |
| `event` body | `tag` (`id`, `description`, and `documentation` resolve by shape) |
| inline `produces event` body | `tag`, `for`, `generation`, `origin`, `namespace`, `sequence`, `correlation`, `causation`, `causedBy`, `occurred`; metadata names resolve by shape |
| reaction trigger body | `description`, `file`, `produces`, `invokes`, `reads` (use `@reads` for a value named `reads`) |
| plain `produces` body | `tag`, `for`, `namespace`, `sequence`, `correlation`, `causation`, `causedBy`, `occurred` |
| other mapping blocks | `tag`; the printer also escapes the production metadata names above |
| projection `from` block | `key`, `parent` |
| projection `clear` mapping target | `with` |
| enumeration `concept` body | `validate` |

An unescaped `tag Audit` or a bare `validate` enumeration value keeps the meaning it has always had - the directive - and the compiler warns that the line does not declare what it looks like.

## String escapes

A string literal carries `"` and `\` through the backslash escapes above, so a value survives the trip out to text and back:

```screenplay
description "He said \"hello\" loudly"
```

Only `\"`, `\\`, `\n`, `\r` and `\t` are recognized. Any other backslash sequence is kept verbatim - `\d` stays `\d` - which is what lets a regular expression operand read naturally:

```screenplay
invoiceNumber matches "^INV-\d{6}$"
```

The printer escapes on the way out, so a value holding a quote prints as `\"` and compiles back to the same value. That is what makes [printing](printing.md) the inverse of compiling.
