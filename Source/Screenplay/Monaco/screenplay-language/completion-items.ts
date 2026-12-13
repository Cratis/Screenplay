// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { parse } from '@cratis/screenplay-compiler';
import type { DocumentSymbols } from './symbols';
import { documentationItem } from './documentation-item';
import { provideItems } from './provide-items';
import { providedValuesAt } from './provided-values';
import { purposeReferenceItem } from './purpose-items';
import { availabilityDeclarationItems, availableItems } from './availability-items';

import { eventContextPaths } from './event-context';
import { identityProperties } from './language';
import { exampleDeclarationItems } from './example-declaration-items';

export const optionalTypeItems: CompletionEntry[] = [
    { label: 'optional', insertText: 'optional', documentation: 'Allows the complete value, including a collection, to be absent.' },
];

export interface CompletionEntry {
    label: string;
    insertText: string;
    documentation: string;
    sortText?: string;
    detail?: string;
}

const fenced = (tag: string) => `\`\`\`${tag}\n\${1}\n\`\`\``;

export { exampleDeclarationItems } from './example-declaration-items';

export const agentItems: CompletionEntry[] = [
    { label: 'tokens personal', insertText: 'tokens personal', documentation: 'Only caller-owned personal tokens are supported; existing authorization still applies.' },
    { label: 'query', insertText: 'query ${1:Qualified.Query}\n    scope read\n    description "${2:Read one item}"', documentation: 'Expose an explicit, keyed single-result query. Global and collection queries are refused.' },
    { label: 'command', insertText: 'command ${1:Qualified.Command}\n    scope write\n    description "${2:Change one item}"', documentation: 'Expose an explicit command with write scope; no approval directive is supported.' },
];

export const agentOperationItems = (command: boolean): CompletionEntry[] => [
    { label: command ? 'scope write' : 'scope read', insertText: command ? 'scope write' : 'scope read', documentation: 'Commands require write scope. A query can require read or write scope.' },
    ...(!command ? [{ label: 'scope write', insertText: 'scope write', documentation: 'Require write scope for this query.' }] : []),
    { label: 'description', insertText: 'description "${1:Purpose of this operation}"', documentation: 'A non-empty description is required for every exposed operation.' },
];

export const identityItems: CompletionEntry[] = [
    { label: 'description', insertText: 'description "${1:caller details}"', documentation: 'Describes the caller metadata.' },
    { label: 'detail from claim', insertText: '${1:detail} ${2:Type} from claim "${3:claim}"', documentation: 'One typed detail sourced from a token claim.' },
    { label: 'detail from query', insertText: '${1:detail} ${2:Type} from query ${3:Query} by \\$identity.id', documentation: 'A keyed, single-result query authorized without additional caller details.' },
    { label: 'detail from code', insertText: '${1:detail} ${2:Type}\n    ```csharp\n    ${3:return value;}\n    ```', documentation: 'An opaque inline source; authoring metadata, not executable.' },
    { label: 'detail from file', insertText: '${1:detail} ${2:Type}\n    file ${3:Path}', documentation: 'One file source; no refresh or cache directives.' },
];

export function contextVariableEntries(symbols: DocumentSymbols, lines: string[] = [], lineIndex = 0): CompletionEntry[] {
    const details = [...new Map((symbols.identityDetails ?? []).map(detail => [detail.name, detail])).values()];
    const provided = providedValuesAt(lines, lineIndex).map(value => ({ label: `$context.${value.name}`, insertText: `\\$context.${value.name}`, detail: value.type, documentation: `Provided at the ${value.level} level${value.isOpaque ? '; opaque, the model never evaluates it' : ''}.` }));
    return [...contextVariableItems, ...provided, ...details.filter(detail => !identityProperties.includes(detail.name)).map(detail => ({ label: `$identity.${detail.name}`, insertText: `\\$identity.${detail.name}`, detail: detail.type, documentation: 'Declared caller detail. Authoring metadata only; executable reads report PLAY0268 until admitted (#600).' }))];
}

export function calendarContextEntries(lines: string[], prefix = ''): CompletionEntry[] {
    const members = parse(lines.join('\n')).value.context?.members.map(member => member.name) ?? [];
    return [...new Set(['timeZone', ...members])].map(member => ({
        label: `$context.${member}`,
        insertText: prefix.startsWith('$context.') ? member : prefix ? `context.${member}` : `\\$context.${member}`,
        documentation: 'ESM v37 admits $context.timeZone or a member declared in the context block; other context paths remain refused. ESM v72 admits the same forms for query calendars.',
    }));
}

export const applicationContextItems: CompletionEntry[] = [
    { label: 'time zone member', insertText: '${1:bookingZone} time zone', documentation: 'A typed application time-zone input. ESM v37 admits calendar from $context.timeZone or a member declared in the context block; other context paths remain refused.' },
    { label: 'description', insertText: 'description "${1:context intent}"', documentation: 'Describes the application context; does not supply a runtime value.' },
];

export const topLevelItems: CompletionEntry[] = [
    ...availabilityDeclarationItems,
    ...provideItems,
    { label: 'secret', insertText: 'secret ${1:Name}\n    description "${2:what the secret is for}"', documentation: 'A named secret, declared once. The model never holds its value; a system setting maps to it with from secret.' },
    { label: 'context', insertText: 'context\n    ${1:bookingZone} time zone', documentation: 'Typed application time-zone inputs. ESM v37 admits calendar from $context.timeZone or a member declared in the context block; other context paths remain refused. At most one block per application.' },
    { label: 'time zone', insertText: 'time zone "${1:Europe/Oslo}"', documentation: 'ESM v37 application calendar using an IANA zone. Never falls back to the machine zone.' },
    { label: 'time zone configurable default', insertText: 'time zone configurable default "${1:Europe/Oslo}"', documentation: 'ESM v37 application calendar default. Command calendar, scenario zone and execution-context zone take precedence.' },
    { label: 'default locale', insertText: 'default locale ${1:nb}', documentation: 'The locale the application uses when a user has not chosen one, as a BCP 47 tag that one of the model\'s .strings files carries. English stays the source catalog. Omit it to leave the default to the host.' },
    { label: 'command reads protected', insertText: 'command reads protected', documentation: 'Opts the application into protected command reads (ESM v25). Required absence rejects with Validation; matching intervening facts conflict. Each view and input key must pass admission; targets require separate version support.' },
    { label: 'reaction batches atomic', insertText: 'reaction batches atomic', documentation: 'Opts the composed application into atomic direct and refusal-branch reaction batches (ESM v22). Omit only to retain legacy per-fact behavior.' },
    { label: 'agents', insertText: 'agents\n    tokens personal\n    query ${1:Qualified.Query}\n        scope read\n        description "${2:Read one item}"', documentation: 'Explicit application allowlist for personal tokens. Ungated, global and unsupported query shapes are refused; ESM authoring-only (PLAY0268).' },
    { label: 'identity', insertText: 'identity\n    ${1:detail} ${2:Type} from claim "${3:claim}"', documentation: 'Typed additional caller details; authoring metadata only, at most one block per application.' },
    { label: 'purpose', insertText: 'purpose ${1:Name}\n    description "${2:processing intent}"\n    basis ${3|consent,contract,legalObligation,vitalInterests,publicTask,legitimateInterests|}', documentation: 'Report-only processing metadata. Not legal advice; referenced by module, feature and slice.' },
    ...exampleDeclarationItems,
    { label: 'eventsource', insertText: 'eventsource ${1:Name}\n    identifier ${2:Type}\n    stream ${3:Name}', documentation: 'Application-owned source with nested streams, admitted by ESM v8. Pin the stored name before renaming a source with stored events; Default is reserved.' },
    { label: 'system', insertText: 'system ${1:Name}\n    description "${2:external system}"', documentation: 'Application-scoped external system. Declare abilities on it (ESM v50); a system without abilities is not admitted by any supported executable model (ESM) version.' },
    { label: 'statemachine', insertText: 'statemachine ${1:Name}\n    follows ${2:ReadModel}\n    state ${3:Placed} initial\n        on ${4:Event} -> ${5:Paid}\n    state ${5:Paid} final', documentation: 'Where a thing is in its lifecycle, derived from the read model it follows (ESM v36). Exactly one initial state; a transition is `on <Event> [when <condition>] -> <State>`; `entering send <Command>` or `entering start <Workflow>` says what entering a state does.' },
    { label: 'workflow', insertText: 'workflow ${1:Name}\n    for ${2:ReadModel}\n    trigger on ${3:Event}\n        -> ${4:Step}\n    action ${4:Step} invokes ${5:Command}', documentation: 'A durable process that runs one at a time per subject (ESM v36): trigger, action, decide, wait, approval, foreach and join nodes connected by outlets. An unconnected failed, rejected or expired outlet fails the run.' },
    { label: 'import', insertText: 'import ${1:Module}.${2:Type}', documentation: 'Imports a type from another module by its qualified name.' },
    { label: 'import from', insertText: 'import ${1:Module}.${2:Event} from "${3:origin}"', documentation: 'Imports a public event contract with a nonblank opaque origin, not a file path. An import has no local shape, so executable binding still refuses it with PLAY0268.' },
    { label: 'import "…"', insertText: 'import "${1:**/*.play}"', documentation: 'Imports other `.play` files by path or glob, relative to this file\'s folder, as whole documents of the application.' },
    { label: 'concept', insertText: 'concept ${1:Name} : ${2|Uuid,String,Int,Decimal,Bool,Date,DateTime|}', documentation: 'Declares a formalized value type wrapping a primitive.' },
    { label: 'concept (enum)', insertText: 'concept ${1:Name} : Enum\n    ${2:value}', documentation: 'Declares a positional enumeration. Reordering or inserting members changes their stored numbers.' },
    { label: 'concept (pii with reason)', insertText: 'concept ${1:Name} : ${2|String,Uuid,Int,Decimal,Bool,Date,DateTime|} pii\n    pii reason "${3:why this value is personal data}"', documentation: 'Declares a personal-data concept together with the reason it is personal data.' },
    { label: 'type', insertText: 'type ${1:Name}\n    ${2:property} ${3:Type}', documentation: 'Declares a composite value type — a named shape built from several properties.' },
    { label: 'policy', insertText: 'policy ${1:Name}\n    require ${2:authenticated}', documentation: 'Declares a named authorization rule for commands and queries.' },
    { label: 'role', insertText: 'role ${1:Name}\n    description "${2:what holding this role means}"', documentation: 'Declares a role the application owns: what it means, the roles it `carries` and `operator only` when only the operator may assign it. Once any role is declared, a policy that requires an undeclared role is a warning.' },
    { label: 'module', insertText: 'module ${1:Name}\n    ', documentation: 'Declares the top-level namespace — maps to a bounded context.' },
    { label: 'domain', insertText: 'domain ${1:Name}', documentation: 'The domain the file belongs to — optional, at most one per file, before everything else.' },
    { label: 'sticky', insertText: 'sticky note on ${4|personas,eventsources,givencontexts,seeddata|}\n    description "${1:what the note says}"\n    position ${2:0} ${3:0}', documentation: 'A sticky note on a domain canvas: personas, eventsources, givencontexts or seeddata.' },
    { label: 'persona', insertText: 'persona ${1:Name}\n    description "${2:who they are}"', documentation: 'A named role interacting with the application, with the policies it holds.' },
    { label: 'sink', insertText: 'sink ${1:Name} for ${2|readmodels,graphs|}', documentation: 'A named store for read models or graphs.' },
    { label: 'user', insertText: 'user ${1:name} "${2:Display Name}" as ${3:Persona}', documentation: 'A person a development or test session can act as, playing one or more personas. Never part of the executable model.' },
    { label: 'shape', insertText: 'shape ${1:Name}\n    ${2:field} ${3:String}', documentation: 'The typed contract of the data a screen needs. A slice that adopts the screen provides it from one of its queries.' },
    { label: 'storyline', insertText: 'storyline ${1:Name} "${2:title}"\n    ${3|module,feature,slice,command,event,readmodel,query,screen,reaction|} ${4:Name} "${5:what happens}"', documentation: 'A named, ordered path through the model, such as a user journey. Each step names an element by kind. Never part of the executable model.' },
    { label: 'authentication', insertText: 'authentication\n    provider ${1:Name}', documentation: 'Declares the identity providers of the application — at most one block per file.' },
    { label: 'onboarding', insertText: 'onboarding\n    signup open creates tenant\n    invite member\n        by ${1:Persona}\n        grant ${2:Persona}', documentation: 'Declares how people get into the application: self-signup, invitations, legal terms, an offering and emails. Needs authentication; at most one block per application.' },
    { label: 'seed', insertText: 'seed\n    for ${1:EventSourceId}\n        ${2:EventType}', documentation: 'Declares events to seed into the event store per event source id.' },
    { label: 'layout', insertText: 'layout ${1:Name}\n    ${2:slot}', documentation: 'Declares the application shell with named slots.' },
    { label: 'design system', insertText: 'design system ${1:Name}\n    modes light, dark\n    default theme ${2:Theme}\n    tokens\n        color\n            ${3:surface} "${4:The page background}"\n    components\n        ${5:Button}\n            parts text, background\n            variant ${6:primary}\n                text = color.${3:surface}', documentation: 'Declares the design system of the application: its modes, tokens, components, words and rules. An application has exactly one.' },
    { label: 'theme', insertText: 'theme ${1:Name}\n    implements ${2:DesignSystem}\n    palette\n        ${3:ink} = "${4:#111827}"\n    values\n        color.${5:surface} = palette.${3:ink}', documentation: 'Declares a theme: the design system it implements, its palette, and a value for each token (per mode where the token differs).' },
    { label: 'sample data', insertText: 'sample data ${1:Name}\n    title "${2:Title}"\n    locale ${3:en-GB}\n    shape ${4:ReadModel}\n        row\n            ${5:field} = ${6:"value"}', documentation: 'Declares a pack of demo rows a design surface or preview shows instead of a backend. Design and preview time only.' },
    { label: 'ui profile', insertText: 'ui profile ${1:Name}\n    target platform ${2:web}\n    layout ${3:Layout}\n    theme ${4:Theme}', documentation: 'Binds a target platform and size to a layout, theme and component packages.' },
    { label: 'behavior', insertText: 'behavior ${1:Name}\n    on ${2:click}\n        ${3:execute command}', documentation: 'A named interaction wiring, attached to a screen, form or dialog with `uses`.' },
    { label: 'trigger', insertText: 'trigger ${1:Name}\n    ${2:property} ${3:Type}', documentation: 'Declares an integration signal a reaction can run on.' },
];

export const stateMachineItems: CompletionEntry[] = [
    { label: 'description', insertText: 'description "${1:what it tracks}"', documentation: 'Describes the state machine.' },
    { label: 'follows', insertText: 'follows ${1:ReadModel}', documentation: 'The read model the state machine follows; its key identifies one instance.' },
    { label: 'state', insertText: 'state ${1:Name}\n    on ${2:Event} -> ${3:State}', documentation: 'A state. Add `initial` (exactly one) or `final` (no transitions out).' },
    { label: 'specification', insertText: 'specification ${1:Name}\n    given ${2:Event}\n        for "${3:key}"\n    when append ${4:Event}\n        for "${3:key}"\n    then is ${5:State}', documentation: 'Pins the state machine with Given/When/Then.' },
];

export const stateItems: CompletionEntry[] = [
    { label: 'on', insertText: 'on ${1:Event} -> ${2:State}', documentation: 'The first transition on the event whose condition holds and whose target the current state allows is taken; anything else is ignored.' },
    { label: 'on … when', insertText: 'on ${1:Event} when ${2:property} == ${3:"value"} -> ${4:State}', documentation: 'A guarded transition; the condition is over the followed read model after the event.' },
    { label: 'entering invokes', insertText: 'entering invokes ${1:Command}', documentation: 'Invokes a command when the state is entered. It may run again on redelivery.' },
    { label: 'entering starts', insertText: 'entering starts ${1:Workflow}', documentation: 'Starts a workflow when the state is entered. It may run again on redelivery.' },
];

export const workflowItems: CompletionEntry[] = [
    { label: 'description', insertText: 'description "${1:what the process does}"', documentation: 'Describes the workflow.' },
    { label: 'for', insertText: 'for ${1:ReadModel}', documentation: 'The read model whose key is the subject; a workflow runs one at a time per subject.' },
    { label: 'trigger on', insertText: 'trigger on ${1:Event}\n    -> ${2:Node}', documentation: 'Starts a run when the event happens.' },
    { label: 'trigger when … enters', insertText: 'trigger when ${1:StateMachine} enters ${2:State}\n    -> ${3:Node}', documentation: 'Starts a run when the state machine enters the state.' },
    { label: 'trigger every', insertText: 'trigger every ${1:1} ${2|minutes,hours,days|}\n    -> ${3:Node}', documentation: 'Starts a run on a schedule.' },
    { label: 'trigger manual', insertText: 'trigger manual\n    -> ${1:Node}', documentation: 'Starts a run by hand.' },
    { label: 'action ability', insertText: 'action ${1:Name} invokes ${2:System}.${3:Ability}\n    ${4:input} = ${5:value}\n    next -> ${6:Node}\n    failed -> ${7:Node}', documentation: 'Calls a system ability. Inputs come from literals, the trigger, the subject or an earlier node\'s result (`Node.field`); one edge per declared outcome, plus `next` and `failed`.' },
    { label: 'compute', insertText: 'compute ${1:Name}\n    returns\n        ${2:field} ${3:Type}\n    ```csharp\n    return new { ${2:field} = 1 };\n    ```\n    next -> ${4:Node}', documentation: 'A workflow node that computes values in C# for later nodes to read as `Node.field`.' },
    { label: 'action', insertText: 'action ${1:Name} invokes ${2:Command}\n    next -> ${3:Node}\n    failed -> ${4:Node}\n    refused -> ${5:Node}', documentation: 'Invokes a command. Optional `attempts n`, `timeout n unit`, `retry after n unit`. Outlets next, failed and refused.' },
    { label: 'decide', insertText: 'decide ${1:Name} when ${2:property} == ${3:true}\n    "${4:yes}" -> ${5:Node}\n    "${6:no}" -> ${7:Node}', documentation: 'Chooses between two outlets of your own: the first when the condition holds.' },
    { label: 'wait for', insertText: 'wait ${1:Name} for ${2:Event} expires after ${3:1} ${4|days,hours,minutes|}\n    resumed -> ${5:Node}\n    expired -> ${6:Node}', documentation: 'Waits for an event about the subject. Outlets resumed and expired.' },
    { label: 'approval', insertText: 'approval ${1:Name} by ${2:Persona} expires after ${3:1} ${4|days,hours,minutes|}\n    approved -> ${5:Node}\n    rejected -> ${6:Node}\n    expired -> ${7:Node}', documentation: 'Asks a persona or policy to approve.' },
    { label: 'foreach', insertText: 'foreach ${1:Name} over ${2:items} parallel ${3:2}\n    each -> ${4:Node}\n    completed -> ${5:Node}', documentation: 'Runs the each branch once per item of a collection property of the subject.' },
    { label: 'join', insertText: 'join ${1:Name} ${2|all,any,at least 2|}', documentation: 'Joins parallel branches back together.' },
    { label: 'specification', insertText: 'specification ${1:Name}\n    given ${2:Event}\n        for "${3:key}"\n    when append ${4:Event}\n        for "${3:key}"\n    then completes', documentation: 'Pins a run with Given/When/Then.' },
];

export const operationItems: CompletionEntry[] = [
    { label: 'uses', insertText: 'uses ${1:System}', documentation: 'Exactly one application-scoped external system.' },
    { label: 'description', insertText: 'description "${1:intent}"', documentation: 'Describes operation intent, without requiring code.' },
    { label: 'input', insertText: '${1:input} ${2:Type}', documentation: 'Typed operation input; no identifier or generated modifier.' },
    { label: 'execute', insertText: 'execute\n    description "${1:effect}"', documentation: 'Optional execution intent; not admitted by any supported executable model (ESM) version yet.' },
    { label: 'compensate', insertText: 'compensate\n    description "${1:undo intent}"', documentation: 'Optional compensation intent; not admitted by any supported executable model (ESM) version yet.' },
];

export const operationImplementationItems: CompletionEntry[] = [
    { label: 'hint', insertText: 'hint "${1:implementation guidance}"', documentation: 'Ordered authoring guidance; not an executable implementation role.' },
    { label: 'file', insertText: 'file ${1:Path}', documentation: 'Selects the phase’s sole source attachment.' },
    ...['csharp', 'java', 'typescript', 'react', 'html', 'sql'].map(language => ({ label: language, insertText: fenced(language), documentation: 'Selects the phase’s sole inline source; not admitted by any supported executable model (ESM) version yet.' })),
];

export const systemItems: CompletionEntry[] = [
    { label: 'description', insertText: 'description "${1:the external system}"', documentation: 'Describes the system.' },
    { label: 'extension', insertText: 'extension "${1:ghcr.io/org/extension}" version ${2:1}', documentation: 'The extension that realizes the system. Realization metadata; it changes no executable-model bytes.' },
    { label: 'setting from secret', insertText: 'setting ${1:name} from secret ${2:SecretName}', documentation: 'Maps an extension setting to a named secret. The deployment binds the secret name to its store.' },
    { label: 'setting', insertText: 'setting ${1:name} = ${2:"value"}', documentation: 'A literal value for a non-secret extension setting. A setting not mentioned is read from systems.<System>.<setting>.' },
    { label: 'setting in rehearsal', insertText: 'setting ${1:name} in ${2:Rehearsal} = ${3:"value"}', documentation: 'The value the setting has in one rehearsal. Without one, the rehearsal uses the production value, or rehearsals.<Rehearsal>.systems.<System>.<setting> from configuration.' },
    { label: 'setting in rehearsal from secret', insertText: 'setting ${1:name} in ${2:Rehearsal} from secret ${3:SecretName}', documentation: 'Maps the setting to a named secret in one rehearsal. Without one, the rehearsal uses the production value.' },
    { label: 'activation', insertText: 'activation ${1|always,on demand|}', documentation: 'Overrides how the extension is activated: always, or on demand with an optional idle after <n> <unit>.' },
    { label: 'ability', insertText: 'ability ${1:Name} ${2|safe,idempotent,once|}\n    ${3:input} ${4:Type}\n    outcome ${5:Refusal}', documentation: 'One typed thing the system can be asked to do, with an effect class (default once).' },
];

export const abilityItems: CompletionEntry[] = [
    { label: 'description', insertText: 'description "${1:what it does}"', documentation: 'Describes the ability.' },
    { label: 'input', insertText: '${1:input} ${2:Type}', documentation: 'Typed ability input; no identifier or generated modifier.' },
    { label: 'returns', insertText: 'returns\n    ${1:field} ${2:Type}', documentation: 'The typed values the ability returns.' },
    { label: 'outcome', insertText: 'outcome ${1:Name}\n    description "${2:business result}"', documentation: 'A named business result other than success; it carries no payload and cannot be named next, refused, failed, returned or expired.' },
    { label: 'answers later', insertText: 'answers later', documentation: 'The answer arrives after the invocation returns.' },
    { label: 'implementation', insertText: 'implementation\n    hint "${1:how it is carried out}"', documentation: 'The AbilityEffect attachment: hints, a file or a tagged fence.' },
];

export const operationPhaseItems: CompletionEntry[] = [
    { label: 'description', insertText: 'description "${1:phase intent}"', documentation: 'A description-only phase is valid, pending intent.' },
    { label: 'implementation', insertText: 'implementation\n    hint "${1:guidance}"', documentation: 'Hints with optional source; phase owns File/Code, wrapper owns hints only.' },
    ...operationImplementationItems.filter(item => item.label !== 'hint'),
];

export const conceptItems: CompletionEntry[] = [
    { label: 'generate uuid', insertText: 'generate uuid', documentation: 'Random UUID v4; 122 random bits. Implicit on Uuid concepts; String UUIDs are lowercase by default.' },
    { label: 'generate uuidv7', insertText: 'generate uuidv7', documentation: 'Time-ordered UUID v7; 74 random bits. Exposes time, not monotonic within a millisecond.' },
    { label: 'generate ulid', insertText: 'generate ulid', documentation: '26 uppercase Crockford base32 characters; 80 random bits. String concepts only.' },
    { label: 'generate typeid', insertText: 'generate typeid "${1:user}"', documentation: 'TypeID 0.3, lowercase UUIDv7 base32; 74 random bits. Empty prefix has no separator.' },
    { label: 'generate nanoid', insertText: 'generate nanoid ${1:21}', documentation: 'String from a distinct printable ASCII alphabet; size × log2(alphabet size) random bits. Default: 21 × 6 = 126 bits.' },
    { label: 'generate bytes', insertText: 'generate bytes ${1:32} ${2|base64url,hex,base32|}', documentation: 'Cryptographic random bytes, RFC 4648 without padding; 8 × count bits. Case applies only to hex/base32.' },
    { label: 'generate pattern', insertText: 'generate pattern "${1:INV-{yyyy}{MM}-#{7}}"', documentation: 'ESM v21 finite ASCII pattern with bounded repeats and UTC date segments. Distinct-support entropy excludes dates and check digits; generated fixtures use given clock when present.' },
    { label: 'generate random', insertText: 'generate random ${1:1}..${2:9}', documentation: 'ESM v21 inclusive signed Int64 range; exact integral fixtures, not strings. A generated value, never an Int identifier.' },
    { label: 'generate rule', insertText: 'generate rule ${1:Name}\n    file ${2:Generator.cs}', documentation: 'ESM v21 ValueGeneration attachment: exactly one direct file or tagged fence. Closed context Now and Tenant; entropy is unknown. The reference runner requires a fixture and never executes the body.' },
    { label: 'validate checksum', insertText: 'validate checksum ${1|luhn,mod11,mod97|}', documentation: 'String concepts only: validates the exact trailing check digits over preceding ASCII digits, including supplied and stored values. Generation alone does not add this rule.' },
    { label: 'description', insertText: 'description "${1:what this value represents}"', documentation: 'Report-only authoring description; not a validation or compliance note.' },
    { label: 'file', insertText: 'file ${1:Path}', documentation: 'Names the repository relative file this declaration is realized by, so the document can be navigated back to the code.' },
    { label: 'pii reason', insertText: 'pii reason "${1:why this value is personal data}"', documentation: 'A free-text concept note, not a lawful basis.' },
    { label: 'secret reason', insertText: 'secret reason "${1:why this value is an operational secret}"', documentation: 'Records why the secret marker applies.' },
    { label: 'secret scope', insertText: 'secret scope ${1|subject,namespace,global|}', documentation: 'Explicit encryption scope; omitted scope keeps Chronicle’s Subject default.' },
    { label: 'pii special', insertText: 'pii special ${1|racialOrEthnicOrigin,politicalOpinions,religiousOrPhilosophicalBeliefs,tradeUnionMembership,genetic,biometric,health,sexLifeOrSexualOrientation|}', documentation: 'GDPR Art. 9(1) special category of personal data.' },
    { label: 'pii criminal', insertText: 'pii criminal', documentation: 'Personal data relating to criminal convictions and offenses (GDPR Art. 10).' },
    { label: 'validate', insertText: 'validate\n    ${1:not empty} message "${2:message}"', documentation: 'Validation rules that travel with the value everywhere it appears.' },
];

export const typeItems: CompletionEntry[] = [
    { label: 'file', insertText: 'file ${1:Path}', documentation: 'Names the repository relative file this declaration is realized by, so the document can be navigated back to the code.' },
    { label: 'description', insertText: 'description "${1:what this shape represents}"', documentation: 'A human-readable description of the type.' },
    { label: 'property', insertText: '${1:property} ${2:Type}', documentation: 'A property of the type — a name and a type reference.' },
];

export const sliceItems: CompletionEntry[] = [
    purposeReferenceItem,
    ...availableItems,
    ...provideItems,
    documentationItem,
    { label: 'shows event', insertText: 'shows event ${1:EventName}', documentation: 'A linked copy of an event declared in another slice.' },
    { label: 'shows readmodel', insertText: 'shows readmodel ${1:ReadModelName}', documentation: 'A linked copy of a read model declared in another slice.' },
    ...exampleDeclarationItems,
    { label: 'operation', insertText: 'operation ${1:Name}\n    uses ${2:System}\n    ${3:input} ${4:Type}', documentation: 'Reusable slice-owned operation intent; not admitted by any supported executable model (ESM) version yet.' },
    { label: 'file', insertText: 'file ${1:Path}', documentation: 'Names the repository relative file this declaration is realized by, so the document can be navigated back to the code.' },
    { label: 'public event', insertText: 'public event ${1:Name}\n    ${2:property} ${3:Type}', documentation: 'Declares a public event: a contract this application publishes. Admitted by ESM v9; an outbound Translate slice produces it through a projection that targets it.' },
    { label: 'event from', insertText: 'event ${1:Name} from "${2:origin}"\n    ${3:property} ${4:Type}', documentation: 'An event with an opaque origin naming the application that owns it, not a path or declaration reference. It is a public event admitted by ESM v9; consume it with a capture over source events.' },
    { label: 'direction', insertText: 'direction ${1|inbound,outbound|}', documentation: 'Translate direction, inbound or outbound, admitted by ESM v9. No transport or delivery guarantee is implied.' },
    { label: 'event', insertText: 'event ${1:Name}\n    ${2:property} ${3:Type}', documentation: 'Declares an event type — an immutable, past-tense fact.' },
    { label: 'event generation', insertText: 'event ${1:Name} generation ${2:2}\n    ${3:property} ${4:Type}', documentation: 'Declares a complete numbered event generation; start at 1 and do not skip a number.' },
    { label: 'command', insertText: 'command ${1:Name}\n    ${2:property} ${3:Type}', documentation: 'Declares a command — an imperative intent that produces events.' },
    { label: 'query', insertText: 'query ${1:Name} => ${2:ReadModel}', documentation: 'Declares a read-side entry point mapping to a return type.' },
    { label: 'query observable', insertText: 'query ${1:Name} => observable ${2:ReadModel}', documentation: 'Declares a live read — the query keeps pushing as the read model changes, instead of answering once.' },
    { label: 'readmodel', insertText: 'readmodel ${1:Name}\n    ${2:property} ${3:Type}', documentation: 'Declares the shape of a read model — its properties — that a projection, reducer or query fills and returns.' },
    { label: 'graph', insertText: 'graph ${1:Name}\n    node ${2:Label}\n        ${3:id} ${4:Uuid} key\n    edge ${5:TYPE} source ${2:Label} target ${2:Label}', documentation: 'Declares the shape of a property graph — node labels with typed properties and the edge types between them — that a graph projection builds from events.' },
    { label: 'projection graph', insertText: 'projection ${1:Name} => graph ${2:Graph}\n    node ${3:Label}\n        from ${4:EventType} key ${5:\\$eventSourceId}', documentation: 'Declares how events project onto a property graph.' },
    { label: 'reducer', insertText: 'reducer ${1:Name} => ${2:ReadModel}\n    on ${3:EventType}\n        ```csharp\n        ${4}\n        ```', documentation: 'Declares a reducer building a read model from events with imperative code, for what a projection cannot express.' },
    { label: 'specification', insertText: 'specification ${1:Name}\n    given ${2:EventType}\n    when ${3:Command}\n    then ${4:EventType}', documentation: 'Given/when/then acceptance criteria for the slice.' },
    { label: 'projection', insertText: 'projection ${1:Name} => ${2:ReadModel}\n    from ${3:EventType}', documentation: 'Declares how events project into a read model (PDL).' },
    { label: 'capture', insertText: 'capture ${1:Name}\n    source ${2:api}', documentation: 'Declares a change data capture converting external data into events (CDL).' },
    { label: 'reaction', insertText: 'reaction ${1:Name}\n    when ${2:Trigger}', documentation: 'Declares behavior that runs when something happens.' },
    { label: 'screen', insertText: 'screen ${1:Name}\n    data ${2:ReadModel} via query ${3:QueryName}', documentation: 'Declares a UI screen.' },
    { label: 'constraint', insertText: 'constraint ${1:Name}\n    unique ${2:property} on ${3:EventType}', documentation: 'Declares a server-side rule enforced before events are committed.' },
];

export const commandItems: CompletionEntry[] = [
    ...availableItems,
    { label: 'calendar', insertText: 'calendar "${1:Europe/Oslo}"', documentation: 'ESM v37 command calendar using an IANA zone; takes precedence over scenario zone, execution-context zone and application default.' },
    { label: 'calendar from', insertText: 'calendar from \\$context.timeZone', documentation: 'ESM v37 admits $context.timeZone or a member declared in the context block; other context paths remain refused.' },
    documentationItem,
    { label: 'property', insertText: '${1:property} ${2:Type}', documentation: 'An input of the command — a name and a type reference.' },
    { label: 'produces operation', insertText: 'produces operation ${1:Name}\n    uses ${2:System}\n    ${3:input} ${4:Type} = ${5:source}', documentation: 'Declares ordered operation intent; not admitted by any supported executable model (ESM) version yet (PLAY0268).' },
    { label: 'returns property', insertText: 'returns @${1:property}', documentation: 'Scalar response from a direct command property, only on acceptance. Executable as ESM v7.' },
    { label: 'returns block', insertText: 'returns\n    ${1:field} = ${2:property}', documentation: 'Unnamed record response with inferred or explicit field types, only on acceptance. Executable as ESM v7.' },
    { label: 'produces event', insertText: 'produces event ${1:Name}\n    ${2:property} ${3:Type} = ${4:source}', documentation: 'Declares a slice-owned generation-1 event and maps its properties. An omitted for uses the command identifier.' },
    { label: 'identifier property', insertText: '${1:property} ${2:Type} identifier', documentation: 'Marks the property a runtime resolves the event source id from. At most one per command.' },
    { label: 'authorize', insertText: 'authorize ${1:PolicyName}', documentation: 'References the policies that must pass for the command to execute.' },
    { label: 'reads', insertText: 'reads ${1:View} by ${2:property}', documentation: 'Declares a view the command consults. Executable binding is not yet supported.' },
    { label: 'reads message', insertText: 'reads ${1:View} message "${2:message}"', documentation: 'Names the refusal a protected command read returns when no instance exists (ESM v64). Use `$strings.<key>` for a localized message.' },
    { label: 'reads as', insertText: 'reads ${1:View} as ${2:alias} by ${3:property}', documentation: 'Names one instance of a view; every instance needs a unique alias when reading the same view more than once.' },
    { label: 'validate', insertText: 'validate\n    ${1:property} not empty message "${2:message}"', documentation: 'Declarative validation rules with messages.' },
    { label: 'validate csharp', insertText: `validate\n    ${fenced('csharp')}`, documentation: 'Imperative validation in C#, yielding the message of every rule the artifact breaks.' },
    { label: 'produces', insertText: 'produces ${1:EventType}\n    ${2:property} = ${3:source}', documentation: 'Declares the event the command emits, with property mappings.' },
    { label: 'produces when', insertText: 'produces when ${1:condition}\n    ${2:EventType}\n        ${3:property} = ${4:source}', documentation: 'Conditionally emits an event when the condition holds.' },
    { label: 'description', insertText: 'description "${1:what the command asks for}"', documentation: 'A human-readable description.' },
    { label: 'concurrency', insertText: 'concurrency\n    ${1|eventSource,sourceType,streamType,streamId,events|}', documentation: 'The scope of the concurrency check made when the command appends events.' },
    { label: 'handler', insertText: 'handler\n    ', documentation: 'Fully imperative command implementation — file reference or inline C#, instead of produces.' },
];

export const eventItems: CompletionEntry[] = [
    { label: 'property', insertText: '${1:property} ${2:Type}', documentation: 'A property of the event — a name and a type reference.' },
    { label: 'description', insertText: 'description "${1:what happened}"', documentation: 'Authoring metadata, as one line or a text/markdown fence.' },
    { label: 'documentation', insertText: 'documentation\n    ```markdown\n    ${1:Details}\n    ```', documentation: 'Authoring-only Markdown documentation.' },
    { label: 'id', insertText: 'id "${1:OldName}"', documentation: 'Preserves a previous persisted event name after a rename. Leave absent for new events.' },
    { label: 'tag', insertText: 'tag ${1:audit}', documentation: 'An event-type tag stamped on every occurrence.' },
];

export const inlineEventItems: CompletionEntry[] = [
    ...eventItems,
    { label: 'for', insertText: 'for ${1:identifier}', documentation: 'Explicitly names the command identifier used as the event source.' },
    { label: 'property mapping', insertText: '${1:property} ${2:Type} = ${3:source}', documentation: 'Declares and maps an event property on one line.' },
];

export const producesItems: CompletionEntry[] = [
    { label: 'when', insertText: 'when ${1:condition}', documentation: 'Guards the produced event with a condition.' },
];

export const implementationItems: CompletionEntry[] = [
    { label: 'hint', insertText: 'hint "${1:implementation guidance}"', documentation: 'Ordered nonblank guidance for a handler implementation. Not an execution guarantee.' },
    { label: 'file', insertText: 'file ${1:Path}', documentation: 'Selects one existing model-relative attachment.' },
    ...['csharp', 'java', 'typescript', 'react', 'html', 'sql'].map(language => ({ label: language, insertText: fenced(language), documentation: 'Selects one inline payload. Handler execution remains unsupported.' })),
];

export const handlerItems: CompletionEntry[] = [
    { label: 'implementation', insertText: 'implementation\n    hint "${1:implementation guidance}"', documentation: 'Handler-only implementation intent with optional file or tagged fence. With no payload it is pending.' },
    { label: 'file', insertText: 'file ${1:Path}', documentation: 'Delegates the command implementation to an external C# file.' },
    { label: 'csharp', insertText: fenced('csharp'), documentation: 'Inline C# returning the events to append.' },
];

export const queryItems: CompletionEntry[] = [
    { label: 'calendar', insertText: 'calendar "${1:Europe/Oslo}"', documentation: 'Evaluate clock-based tones and fixed row filters in this IANA zone (ESM v72).' },
    { label: 'calendar from', insertText: 'calendar from \\$context.timeZone', documentation: 'Evaluate the query clock in a trusted context zone (ESM v72). A missing member rejects the query.' },
    { label: 'tone', insertText: 'tone ${1:dueState}\n    danger "${2:Overdue}" when ${3:dueDate} < today\n    otherwise success "${4:Not due}"', documentation: 'Compute status words and a companion Tone field on the server. Show the words as a table column. ESM v63.' },
    ...availableItems,
    { label: 'description', insertText: 'description "${1:what this query is trying to accomplish}"', documentation: 'What the query is for, in prose — what a generator or reviewer works from.' },
    { label: 'by', insertText: 'by ${1:param} ${2:Type}', documentation: 'Declares the identifying parameter of the query.' },
    { label: 'by parts', insertText: 'by\n  ${1:part} ${2:Type}\n  ${3:part} ${4:Type}', documentation: 'Declares a composite lookup. Supply every key part for a single instance.' },
    { label: 'filter', insertText: 'filter ${1:param} ${2:Type} optional', documentation: 'Declares an optional filter parameter supplied by the caller.' },
    { label: 'filter rows', insertText: 'filter ${1:dueOn} < ${2:today}', documentation: 'Keeps rows matching a fixed predicate (ESM v71); no argument. Use today for Date and now for DateTime.' },
    { label: 'filter membership', insertText: 'filter ${1:label} ${2:String} optional matching ${3:labels.label} contains $1', documentation: 'Uses exact scalar or direct-member equality in a read-model collection (ESM v67). Use the collection name alone for scalar elements.' },
    { label: 'filter matching', insertText: 'filter ${1:search} String optional matching ${2:property} contains $1', documentation: 'Matches scalar read-model text without regard to case; an empty argument leaves the collection unfiltered (ESM v61).' },
    { label: 'filter from context', insertText: 'filter ${1:param} ${2:Type} from $context.${3|tenant,causedBy.subject,occurred|}', documentation: 'Declares a parameter filled from the query context instead of the caller.' },
    { label: 'authorize', insertText: 'authorize ${1:PolicyName}', documentation: 'References the policies that must pass for the query to execute.' },
    { label: 'performer', insertText: 'performer\n    ', documentation: 'The code that performs the query — a file reference or an inline csharp/sql block.' },
];

export const queryToneItems: CompletionEntry[] = [
    { label: 'danger', insertText: 'danger "${1:Overdue}" when ${2:dueDate} < today', documentation: 'Critical status when the row condition matches.' },
    { label: 'warning', insertText: 'warning "${1:Due today}" when ${2:dueDate} == today', documentation: 'Caution status when the row condition matches.' },
    { label: 'success', insertText: 'success "${1:Settled}" when ${2:status} == "settled"', documentation: 'Positive status when the row condition matches.' },
    { label: 'otherwise', insertText: 'otherwise ${1|success,warning,danger|} "${2:Not due}"', documentation: 'Optional last outcome, used when no case matches.' },
];

export const performerItems: CompletionEntry[] = [
    { label: 'file', insertText: 'file ${1:Path}', documentation: 'Delegates the query implementation to an external file.' },
    { label: 'csharp', insertText: fenced('csharp'), documentation: 'Inline C# returning the query result, with the QueryContext in scope as context.' },
    { label: 'sql', insertText: fenced('sql'), documentation: 'Inline SQL returning the query result.' },
];

export const intervalUnitItems: CompletionEntry[] = ['minutes', 'hours', 'days'].map(unit => ({ label: unit, insertText: unit, documentation: 'An interval length or buffer unit; Date intervals use days only.' }));

export const constraintItems: CompletionEntry[] = [
    { label: 'no overlap for', insertText: 'no overlap ${1:startsAt} for ${2:lengthMinutes} ${3|minutes,hours,days|} on ${4:BookingMade} per ${5:resourceId}', documentation: 'Rejects overlapping intervals in the same scope (ESM v73). The booking is the event source.' },
    { label: 'no overlap until', insertText: 'no overlap ${1:startsAt} until ${2:endsAt} on ${3:BookingMade} per ${4:resourceId}', documentation: 'Rejects overlapping intervals with an explicit exclusive end (ESM v73).' },
    { label: 'buffer before', insertText: 'buffer before ${1:10} ${2|minutes,hours,days|}', documentation: 'Keeps other intervals clear before this interval starts.' },
    { label: 'buffer after', insertText: 'buffer after ${1:15} ${2|minutes,hours,days|}', documentation: 'Keeps other intervals clear after this interval ends.' },
    { label: 'description', insertText: 'description "${1:invariant intent}"', documentation: 'Report-only description, distinct from the violation message.' },
    { label: 'unique', insertText: 'unique ${1:property} on ${2:EventType}', documentation: 'Enforces a unique property value across an event type.' },
    { label: 'unique event', insertText: 'unique event ${1:EventType}', documentation: 'Enforces that the event type occurs at most once per event source.' },
    { label: 'file', insertText: 'file ${1:Path}', documentation: 'Delegates the constraint to a custom C# implementation.' },
];

export const reactionItems: CompletionEntry[] = [
    documentationItem,
    { label: 'from', insertText: 'from ${1:Source.Stream}', documentation: 'Observe matching routed facts only, without filtering stream ids. ESM v10.' },
    { label: 'runs as system', insertText: 'runs as system', documentation: 'Authenticated system identity with no roles for returned commands. Admitted by released ESM v10; claims are unknown.' },
    { label: 'runs as system role', insertText: 'runs as system role "${1:Role}"', documentation: 'Exact system roles for every returned or invoked command, not imperative pipeline calls. Admitted by released ESM v10; claims are unknown.' },
    { label: 'description', insertText: 'description "${1:what this reaction does}"', documentation: 'What the reaction does — a complete statement of intent before any code exists.' },
    { label: 'when', insertText: 'when ${1:Trigger}', documentation: 'An event, a declared trigger or a host signal that sets the reaction off. A trigger needs no body.' },
    { label: 'every', insertText: 'every ${1:15} ${2|seconds,minutes,hours,days|}', documentation: 'Runs the reaction on an interval.' },
    { label: 'at', insertText: 'at ${1:08:00}', documentation: 'Runs the reaction at a time of day — every day unless narrowed with `on <Weekday>` or `on day <n>`.' },
    { label: 'where', insertText: 'where ${1:condition}', documentation: 'Narrows which occurrences actually run the reaction.' },
];

export const reactionTriggerItems: CompletionEntry[] = [
    { label: 'reads', insertText: 'reads ${1:View}', documentation: 'The view this trigger consults. Optionally use `as <alias> by <trigger value>`; clock triggers take no values and cannot use `by`.' },
    { label: 'description', insertText: 'description "${1:what this reaction does}"', documentation: 'What this particular reaction does — enough on its own, with no file to point at.' },
    { label: 'produces', insertText: 'produces ${1:EventType}', documentation: 'An event the reaction appends.' },
    { label: 'invokes', insertText: 'invokes ${1:Command}', documentation: 'A command the reaction hands on. A command is asked for, not produced — it may still be rejected.' },
    { label: 'invokes ability', insertText: 'invokes ${1:System}.${2:Ability}\n    ${3:input} = ${4:value}\n    on returned\n        produces ${5:EventType}\n    on failed\n        produces ${6:EventType}', documentation: 'Calls a system ability. Inputs are mapped from the event; `on returned`, `on failed` and `on <Outcome>` branches say what to append for each answer, reading `$result.<field>`, `$outcome.<field>` or `$failure.reason`.' },
    { label: 'file', insertText: 'file ${1:Path}', documentation: 'Delegates the reaction to an external C# file.' },
    { label: 'csharp', insertText: fenced('csharp'), documentation: 'Inline C# returning event side effects.' },
];

const refusalAvailability = 'Executable from ESM v19. The first matching branch handles the refusal and stops remaining invocations of this trigger; other reactions and cascades continue.';

export const invocationItems: CompletionEntry[] = [
    { label: 'on refused', insertText: 'on refused\n    acknowledge', documentation: `Handles validation and constraint refusals, not authorization. ${refusalAvailability}` },
    { label: 'on refused by validation', insertText: 'on refused by validation\n    acknowledge', documentation: `Handles error-severity property, concept and require refusals. ${refusalAvailability}` },
    { label: 'on refused by constraint', insertText: 'on refused by constraint ${1:Name}\n    acknowledge', documentation: `Handles a named constraint refusal; omit the name for any constraint. ${refusalAvailability}` },
    { label: 'on refused by authorization', insertText: 'on refused by authorization\n    acknowledge', documentation: `Explicitly handles unauthorized results, never Unsupported. ${refusalAvailability}` },
];

export const refusalItems: CompletionEntry[] = [
    { label: 'acknowledge', insertText: 'acknowledge', documentation: `Acknowledges alone, without productions. ${refusalAvailability}` },
    { label: 'produces', insertText: 'produces ${1:Event}\n    ${2:reason} = \\$refusal.reason', documentation: `Records the refusal with ordinary event productions. ${refusalAvailability}` },
];

export const triggerItems: CompletionEntry[] = [
    { label: 'file', insertText: 'file ${1:Path}', documentation: 'Names the repository relative file this declaration is realized by, so the document can be navigated back to the code.' },
    { label: 'description', insertText: 'description "${1:when this occurs}"', documentation: 'What makes an occurrence of this trigger happen.' },
    { label: 'value', insertText: '${1:name} ${2:Type}', documentation: 'A value an occurrence hands the reaction. The type is optional.' },
];

export const specificationItems: CompletionEntry[] = [
    { label: 'given time zone', insertText: 'given time zone "${1:Europe/Oslo}"', documentation: 'ESM v37 deterministic scenario zone. Pair with given clock; overrides execution-context zone and application default, not a command calendar.' },
    { label: 'given clock', insertText: 'given clock "${1:2026-10-02T09:00:00Z}"', documentation: 'Explicit UTC instant required for a clock-using specification. Pair with given time zone (ESM v37).' },
    { label: 'parameter', insertText: 'parameter ${1:name} ${2:Type}', documentation: 'One typed value, supplied exactly once by every case.' },
    { label: 'case', insertText: 'case ${1:Name}\n    ${2:parameter} = ${3:value}', documentation: 'One named complete set of concrete parameter values.' },
    { label: 'given caller as', insertText: 'given caller as ${1:Persona}', documentation: 'An authenticated deterministic witness of a top-level persona; no body. Use explicit callers for negation, ownership claims and implementations.' },
    { label: 'description', insertText: 'description "${1:rule or case witnessed}"', documentation: 'Authoring-only description of what this scenario demonstrates.' },
    { label: 'when redelivered', insertText: 'when redelivered ${1:Event} to ${2:Reaction}\n    for ${3:value}', documentation: 'Selects exactly one given event occurrence and delivers it again to one named event-trigger reaction; the event is not appended again. Executable from ESM v17.' },
    { label: 'given operation fails', insertText: 'given operation ${1:Name} fails', documentation: 'Failure fixture leaf; not admitted by any supported executable model (ESM) version yet (PLAY0268).' },
    { label: 'then operation', insertText: 'then operation ${1:Name}\n    ${2:input} = ${3:value}', documentation: 'Partial requested-operation assertion; not admitted by any supported executable model (ESM) version yet (PLAY0268).' },
    { label: 'then compensated', insertText: 'then compensated ${1:Name}', documentation: 'Compensation assertion leaf; not admitted by any supported executable model (ESM) version yet (PLAY0268).' },
    { label: 'file', insertText: 'file ${1:Path}', documentation: 'Names the repository relative file this declaration is realized by, so the document can be navigated back to the code.' },
    { label: 'given', insertText: 'given ${1:EventType}\n    ${2:property} = ${3:value}', documentation: 'Establishes prior state by replaying an event before the command runs.' },
    { label: 'given readmodel', insertText: 'given readmodel ${1:ReadModelType}\n    ${2:property} = ${3:value}', documentation: 'Establishes prior read model state directly.' },
    { label: 'when', insertText: 'when ${1:CommandType}\n    ${2:property} = ${3:value}', documentation: 'The command being exercised.' },
    { label: 'then', insertText: 'then ${1:EventType}\n    ${2:property} = ${3:value}', documentation: 'An event expected to be produced by the command.' },
    { label: 'given graph', insertText: 'given graph ${1:Graph}\n    has node ${2:Label} ${3:"key"}', documentation: 'Seeds nodes and edges in a graph before the action.' },
    { label: 'then graph', insertText: 'then graph ${1:Graph}\n    has node ${2:Label} ${3:"key"}', documentation: 'Asserts the nodes and edges a graph holds after the action; `no node` and `no edge` assert absence.' },
    { label: 'then readmodel', insertText: 'then readmodel ${1:ReadModelType}\n    ${2:property} = ${3:value}', documentation: 'The read model state expected after the command.' },
    { label: 'then no readmodel', insertText: 'then no readmodel ${1:ReadModelType} for ${2:key}', documentation: 'Asserts that precisely one keyed read-model instance does not exist; another key may still be present.' },
    { label: 'then query', insertText: 'then query ${1:QueryName}\n    arguments\n        ${2:argument} = ${3:value}\n    result\n        ${4:property} = ${5:value}', documentation: 'The ordered query results expected for explicit arguments. Remove the result block to assert an empty result.' },
    { label: 'then query rejected', insertText: 'then query ${1:Query}\n    arguments\n        ${2:argument} = ${3:value}\nthen error', documentation: 'Asserts a Validation rejection of one query, with no action or other outcomes. Executable from ESM v18.' },
    { label: 'then error', insertText: 'then error', documentation: 'A rejection, for a reason this specification does not name. After one actionless query, asserts exactly Validation (ESM v18), not a shape error or denial.' },
    { label: 'then error "..."', insertText: 'then error "${1:reason}"', documentation: 'A rejection, for the named reason. After one actionless query, asserts exactly Validation (ESM v18); cannot accompany results, no result, denial or another outcome.' },
    { label: 'given clock', insertText: 'given clock "${1:2026-10-05T08:00:00Z}"', documentation: 'The instant the scenario happens at - the occurrence time of everything it does. At most once.' },
    { label: 'given capture', insertText: 'given capture ${1:Capture}\n    ${2:field} = ${3:value}', documentation: 'A record the capture\'s source held before.' },
    { label: 'when clock', insertText: 'when clock "${1:2026-10-05T09:00:00Z}"', documentation: 'The clock reaches an instant, as the action.' },
    { label: 'when trigger', insertText: 'when trigger ${1:Trigger}\n    ${2:value} = ${3:value}', documentation: 'An application trigger fires, as the action.' },
    { label: 'when capture', insertText: 'when capture ${1:Capture}\n    ${2:field} = ${3:value}', documentation: 'The record a capture\'s source holds now, as the action.' },
    { label: 'when query', insertText: 'when query ${1:Query}\n    ${2:argument} = ${3:value}', documentation: 'Performs a query. Assert results or genuine absence; a concept-rule violation is rejected and can be asserted with then error from ESM v18.' },
    { label: 'then result', insertText: 'then result\n    ${1:property} = ${2:value}', documentation: 'One result the query performed by `when query` returns, in order.' },
    { label: 'then no result', insertText: 'then no result', documentation: 'The query performed by `when query` returns nothing.' },
    { label: 'then no events', insertText: 'then no events', documentation: 'Asserts the action appended no events, including after when append, where no reaction appended anything. Executable from ESM v17; cannot accompany event, error or denial expectations.' },
    { label: 'given ability returns', insertText: 'given ${1:System}.${2:Ability} returns\n    ${3:field} = ${4:value}', documentation: 'Scripts what a system ability answers with in a reaction specification: the returned fields.' },
    { label: 'given ability answers', insertText: 'given ${1:System}.${2:Ability} answers ${3:Outcome}', documentation: 'Scripts a declared outcome of a system ability for a reaction specification.' },
    { label: 'given ability fails', insertText: 'given ${1:System}.${2:Ability} fails "${3:reason}"', documentation: 'Scripts a failed ability call for a reaction specification.' },
    { label: 'then invokes', insertText: 'then invokes ${1:Command}\n    ${2:property} = ${3:value}', documentation: 'An invocation the slice\'s own reactions make, with the values it passes; unstated values are not compared. Once stated, every invocation must match in count and order. Executable from ESM v34.' },
];

// What follows a 'given', 'when' or 'then' already typed in a specification.
export const specificationStepItems: Record<'given' | 'when' | 'then', CompletionEntry[]> = {
    given: [
        { label: 'operation', insertText: 'operation ${1:Name} fails', documentation: 'Syntax-only failure fixture; no children.' },
        { label: 'clock', insertText: 'clock "${1:2026-10-05T08:00:00Z}"', documentation: 'The instant the scenario happens at - the occurrence time of everything it does.' },
        { label: 'capture', insertText: 'capture ${1:Capture}\n    ${2:field} = ${3:value}', documentation: 'A record the capture\'s source held before. Repeat it for several records.' },
        { label: 'readmodel', insertText: 'readmodel ${1:ReadModelType}\n    ${2:property} = ${3:value}', documentation: 'Establishes prior read model state directly.' },
        { label: 'caller', insertText: 'caller\n    ${1:authenticated}', documentation: 'The identity the scenario runs as.' },
    ],
    when: [
        { label: 'redelivered', insertText: 'redelivered ${1:Event} to ${2:Reaction}\n    for ${3:value}', documentation: 'Selects exactly one given event occurrence and delivers it again to one named reaction; the event is not appended again. Executable from ESM v17.' },
        { label: 'clock', insertText: 'clock "${1:2026-10-05T09:00:00Z}"', documentation: 'The clock reaches an instant - what a scheduled reaction responds to.' },
        { label: 'trigger', insertText: 'trigger ${1:Trigger}\n    ${2:value} = ${3:value}', documentation: 'An application trigger fires, with the values it carries.' },
        { label: 'capture', insertText: 'capture ${1:Capture}\n    ${2:field} = ${3:value}', documentation: 'The record a capture\'s source holds now.' },
        { label: 'query', insertText: 'query ${1:Query}\n    ${2:argument} = ${3:value}', documentation: 'Performs a query; assert returned rows with `then result`, genuine absence with `then no result`, or a Validation rejection with `then error` (ESM v18).' },
        { label: 'append', insertText: 'append ${1:EventType}\n    ${2:property} = ${3:value}', documentation: 'An event occurs, instead of a command being executed.' },
    ],
    then: [
        { label: 'operation', insertText: 'operation ${1:Name}\n    ${2:input} = ${3:value}', documentation: 'Syntax-only partial operation assertion; not admitted by any supported executable model (ESM) version yet.' },
        { label: 'compensated', insertText: 'compensated ${1:Name}', documentation: 'Syntax-only compensation assertion; no children.' },
        { label: 'returns value', insertText: 'returns ${1:value}', documentation: 'Scalar response expectation, compared by semantic value equality. Executable as ESM v7.' },
        { label: 'returns block', insertText: 'returns\n    ${1:field} = ${2:value}', documentation: 'Nonempty subset of response fields asserted by name. Executable as ESM v7.' },
        { label: 'result', insertText: 'result\n    ${1:property} = ${2:value}', documentation: 'One result the query performed by `when query` returns, in order.' },
        { label: 'result exactly', insertText: 'result exactly\n    ${1:property} = ${2:value}', documentation: 'One result, with every property asserted.' },
        { label: 'no result', insertText: 'no result', documentation: 'The query performed by `when query` returns nothing.' },
        { label: 'no events', insertText: 'no events', documentation: 'Asserts the action appended no events, including after when append. Executable from ESM v17.' },
        { label: 'readmodel', insertText: 'readmodel ${1:ReadModelType}\n    ${2:property} = ${3:value}', documentation: 'The read model state expected afterwards.' },
        { label: 'error', insertText: 'error "${1:reason}"', documentation: 'A rejection, for the named reason.' },
        { label: 'denied', insertText: 'denied', documentation: 'The action is denied to the caller.' },
        { label: 'invokes', insertText: 'invokes ${1:Command}\n    ${2:property} = ${3:value}', documentation: 'An invocation the slice\'s own reactions make, with the values it passes. Executable from ESM v34.' },
    ],
};

export const namedRuleImplementationItems: CompletionEntry[] = [
    { label: 'hint', insertText: 'hint "${1:predicate guidance}"', documentation: 'Ordered nonblank authoring guidance. Does not execute or confirm the predicate.' },
    { label: 'file', insertText: 'file ${1:Path}', documentation: 'The sole named-rule predicate attachment.' },
    { label: 'csharp', insertText: fenced('csharp'), documentation: 'Opaque named-rule predicate returning a bool. Requires an admitting target.' },
];

export const commandRuleItems: CompletionEntry[] = [
    { label: 'implementation', insertText: 'implementation\n    hint "${1:predicate guidance}"', documentation: 'Command named-rule intent with optional file or tagged fence. Pending intent cannot bind.' },
    ...namedRuleImplementationItems.filter(item => item.label !== 'hint'),
];

export const ruleItems: CompletionEntry[] = [
    { label: 'file', insertText: 'file ${1:Path}', documentation: 'Gives the named predicate its implementation in an external C# file.' },
    { label: 'csharp', insertText: fenced('csharp'), documentation: 'Gives the named predicate its implementation as inline C# returning a bool.' },
];

export const policyItems: CompletionEntry[] = [
    { label: 'description', insertText: 'description "${1:authorization intent}"', documentation: 'Report-only description; does not supply an implementation.' },
    { label: 'require authenticated', insertText: 'require authenticated', documentation: 'Requires an authenticated caller.' },
    { label: 'require anonymous', insertText: 'require anonymous', documentation: 'Admits every caller, including one without an identity. Stands alone, and must be the only gate on the commands and queries it authorizes.' },
    { label: 'require role', insertText: 'require role "${1:role}"', documentation: 'Requires the caller to have a role.' },
    { label: 'require not role', insertText: 'require not role "${1:role}"', documentation: 'Excludes callers with a role. Add authenticated to require a signed-in caller.' },
    { label: 'require not claim', insertText: 'require not claim "${1:claim}" matches ${2:subject}', documentation: 'Requires that no claim value matches the subject or a value.' },
    { label: 'require claim', insertText: 'require claim "${1:claim}" matches ${2:subject}', documentation: 'Requires a claim to match the subject or a value.' },
    { label: 'csharp', insertText: fenced('csharp'), documentation: 'Fully custom policy logic in C#, returning a bool.' },
];

export const validateItems: CompletionEntry[] = [
    { label: 'file', insertText: 'file ${1:Validations/Check.cs}', documentation: 'An imperative validation body from a file relative to the model root, as an alternative to a code fence.' },
    { label: 'not empty', insertText: '${1:property} not empty message "${2:message}"', documentation: 'Text needs a non-whitespace character; null, empty and whitespace-only text fail. Uses Unicode White_Space (.NET char.IsWhiteSpace), including U+0085 but not U+FEFF, not JavaScript trim(). Collections need at least one element. Applies to concept and command rules in every ESM version; no trimming. Identity text is unchanged.' },
    { label: 'max', insertText: '${1:property} max ${2:500} message "${3:message}"', documentation: 'Maximum length or value.' },
    { label: 'min', insertText: '${1:property} min ${2:1} message "${3:message}"', documentation: 'Minimum length or value.' },
    { label: 'contains', insertText: '${1:property} contains "${2:text}"', documentation: 'Literal ordinal UTF-16 substring comparison on scalar text.' },
    { label: 'not contains', insertText: '${1:property} not contains "${2:text}"', documentation: 'Rejects text containing the literal operand, compared ordinally.' },
    { label: 'decimals <=', insertText: '${1:property} decimals <= ${2:2} message "${3:message}"', documentation: 'At most this many decimal places (0 to 28) on a Decimal value; trailing zeros do not count.' },
    { label: 'starts with', insertText: '${1:property} starts with "${2:text}"', documentation: 'Literal ordinal UTF-16 prefix comparison on scalar text.' },
    { label: 'ends with', insertText: '${1:property} ends with "${2:text}"', documentation: 'Literal ordinal UTF-16 suffix comparison on scalar text.' },
    { label: 'matches', insertText: '${1:property} matches "${2:pattern}" message "${3:message}"', documentation: 'Searches text using the portable flagless JavaScript match dialect. Use ^ and $ for the whole input. Exact legacy Studio text-rule lookarounds warn with PLAY0787 and lower to ordinal rules; other lookarounds and backreferences report PLAY0699. Named email rejects JavaScript whitespace, including U+00A0.' },
    { label: 'rule', insertText: '${1:property} rule ${2:PredicateName} message "${3:message}"', documentation: 'Names a predicate — optionally followed by an indented `file` reference or inline `csharp` block giving it a body; bare, it just states that a constraint exists.' },
    { label: '==', insertText: '${1:property} == ${2:value} message "${3:message}"', documentation: 'The property must equal the value.' },
    { label: '!=', insertText: '${1:property} != ${2:value} message "${3:message}"', documentation: 'The property must not equal the value.' },
    { label: 'length ==', insertText: '${1:property} length == ${2:3} message "${3:message}"', documentation: 'The property must have an exact length.' },
    { label: 'all >', insertText: '${1:collection}.${2:property} all > ${3:0} message "${4:message}"', documentation: 'Every element of a collection must satisfy the comparison.' },
];

export const screenItems: CompletionEntry[] = [
    ...availableItems,
    { label: 'description', insertText: 'description "${1:screen intent}"', documentation: 'Report-only description, not a localizable screen title.' },
    { label: 'data', insertText: 'data ${1:ReadModel} via query ${2:QueryName}', documentation: 'Binds a read model to the screen through a query.' },
    { label: 'action', insertText: 'action ${1:CommandName} for ${2|item,screen|}', documentation: 'Makes a command available for the selected item or for the screen as a whole.' },
    { label: 'action "…"', insertText: 'action "${1:Label}" for item\n    when item.${2:status} == "${3:open}" execute ${4:CommandName}\n    otherwise hidden', documentation: 'One labeled button selecting the first matching command; hidden without a subject or match.' },
    { label: 'layout', insertText: 'layout ${1:LayoutName}', documentation: 'Uses a layout template and fills its slots.' },
    { label: 'section', insertText: 'section ${1:name}', documentation: 'A named structural section of the screen.' },
    { label: 'table', insertText: 'table ${1:name}\n    column ${2:property} label "${3:text}"', documentation: 'A table widget over a read model or collection.' },
    { label: 'summary', insertText: 'summary ${1:ReadModel}\n    field ${2:property} label "${3:text}"', documentation: 'A summary widget showing labeled fields.' },
    { label: 'title', insertText: 'title "${1:text}"', documentation: 'The title of the screen or section.' },
    { label: 'title … from data', insertText: 'title "${1:fallback}" from data ${2:ReadModel}.${3:property}', documentation: 'Uses a property of the screen’s own single-item data for its heading and breadcrumb.' },
    { label: 'sketch', insertText: 'sketch ${1:Screens/name.sketch.json}', documentation: 'A sketch file beside the model.' },
    { label: 'mockup', insertText: 'mockup ${1:Screens/name.html}', documentation: 'An HTML mockup page beside the model.' },
    { label: 'image', insertText: 'image ${1:Screens/name.png}', documentation: 'An image beside the model.' },
    { label: 'fits', insertText: 'fits ${1|dialog,drawer,pane,panel,page|}', documentation: 'Where the slice\'s screen fits, in order of preference — `fits dialog, drawer, pane`.' },
    { label: 'show', insertText: 'show ${1:Screen} by ${2:param} from ${3:table}.selection', documentation: 'In a template slot: shows another screen for the row a table or component has selected.' },
    { label: 'file', insertText: 'file ${1:Path}', documentation: 'Full external implementation — Stage uses the referenced file.' },
    { label: 'react', insertText: fenced('react'), documentation: 'Inline React/TSX component receiving the data contract as Props.' },
    { label: 'typescript', insertText: fenced('typescript'), documentation: 'Inline plain TypeScript.' },
    { label: 'html', insertText: fenced('html'), documentation: 'Inline static HTML.' },
];

export const actionSubjectItems: CompletionEntry[] = [
    { label: 'for item', insertText: 'for item', documentation: 'Requires one nearest data subject (a record or selected collection item). Binds compatible same-name inputs, then a unique nominal identifier/key match.' },
    { label: 'for screen', insertText: 'for screen', documentation: 'The action is screen-scoped; plain and toolbar actions do not fill inputs from selected rows.' },
];

export const actionSubjectValueItems: CompletionEntry[] = actionSubjectItems.map(item => ({ ...item, label: item.label.slice(4), insertText: item.insertText.slice(4) }));

export const actionItems: CompletionEntry[] = [
    { label: 'with … from', insertText: 'with ${1:property} from item.${2:property}', documentation: 'Explicit input binding, before compatible same-name and declared identifier/key bindings.' },
    { label: 'navigate to', insertText: 'navigate to ${1:ScreenName}', documentation: 'Navigates to a screen after the action completes.' },
    { label: 'label', insertText: 'label "${1:text}"', documentation: 'The display label of the action.' },
];

export function plainActionItemsFor(header: string | undefined): CompletionEntry[] {
    return /^action\s+[\w.]+\s+for\s+item(?:\s+label\b.*)?$/.test(header ?? '')
        ? [...actionItems, ...availableItems, { label: 'presentation placement', insertText: 'presentation placement "${1:row-menu}"', documentation: 'Advisory row-menu grouping for this explicit item action. Omit to keep the flat action bar; it never changes selection, inputs or execution.' }]
        : [...actionItems, ...availableItems];
}

export const guardedActionItems: CompletionEntry[] = [
    { label: 'when … execute', insertText: 'when item.${1:status} == "${2:open}" execute ${3:CommandName}', documentation: 'First matching alternative selects the command; authorization never falls through.' },
    { label: 'otherwise hidden', insertText: 'otherwise hidden', documentation: 'Hides the action when no alternative matches; also the default.' },
    { label: 'otherwise execute', insertText: 'otherwise execute ${1:CommandName}', documentation: 'Selects a fallback command when no alternative matches and a subject exists.' },
    ...actionItems.filter(item => item.label !== 'label' && item.label !== 'with … from'),
];

export const interactionActionItems: CompletionEntry[] = [
    { label: 'execute', insertText: 'execute ${1:CommandName}', documentation: 'Executes a command; denial never selects another alternative.' },
    { label: 'navigate to', insertText: 'navigate to ${1:ScreenName}', documentation: 'Navigates to the named screen.' },
    { label: 'open dialog', insertText: 'open dialog ${1:DialogTemplate}', documentation: 'Opens a dialog.' },
    { label: 'notify', insertText: 'notify info "${1:Message}"', documentation: 'Displays a message.' },
    { label: 'confirm', insertText: 'confirm "${1:Message}"\n    on success\n        execute ${2:CommandName}', documentation: 'Asks before continuing.' },
    { label: 'refresh', insertText: 'refresh ${1:QueryName}', documentation: 'Refreshes a query-backed element.' },
];

export const interactionChoiceItems: CompletionEntry[] = [
    { label: 'when …', insertText: 'when item.${1:status} == "${2:open}"\n    execute ${3:CommandName}', documentation: 'Selects a whole action list once against the rendered subject at gesture time.' },
    { label: 'otherwise', insertText: 'otherwise\n    notify info "${1:Message}"', documentation: 'Final fallback list; without a subject nothing runs, including fallback.' },
    ...interactionActionItems,
];

export const actionArgumentItems: CompletionEntry[] = [
    { label: 'with … from', insertText: 'with ${1:property} from item.${2:property}', documentation: 'Explicit input binding for this command alternative, before compatible same-name fields, a unique nominal identifier/key match, or its form.' },
];

export const screenDataItems: CompletionEntry[] = [
    { label: 'filter', insertText: 'filter ${1:argument} = ${2:value}', documentation: 'Passes a fixed literal to a caller-supplied filter of the data query.' },
];

export const tableItems: CompletionEntry[] = [
    { label: 'search sets', insertText: 'search sets ${1:Query}.${2:filter} label "${3:Search}"', documentation: 'Binds a table search box to a text matching filter of the query supplying the rows. An optional label accepts quoted text or `$strings.<key>`.' },
    { label: 'column', insertText: 'column ${1:property} label "${2:text}"', documentation: 'A column bound to a property.' },
    { label: 'on row-click', insertText: 'on row-click navigate to ${1:ScreenName} by ${2:param}', documentation: 'Navigates when a row is clicked.' },
];

export const clockOperandItems: CompletionEntry[] = [
    { label: 'today', insertText: 'today', documentation: 'ESM v37 calendar date; only integral day offsets. Command conditions, property rules, query tones and fixed query filters.' },
    { label: 'now', insertText: 'now', documentation: 'ESM v37 instant; integral day/hour/minute offsets. Command conditions, property rules and fixed query filters (ESM v71).' },
    { label: 'today - days', insertText: 'today - ${1:7} days', documentation: 'Subtract integral calendar days, not hours or minutes (ESM v37).' },
    { label: 'now + hours', insertText: 'now + ${1:2} hours', documentation: 'Add an integral duration to the instant (ESM v37).' },
    { label: 'date of now', insertText: 'date of now', documentation: 'Convert the instant to the selected calendar date (ESM v37).' },
    { label: 'date of now + hours', insertText: 'date of now + ${1:2} hours', documentation: 'Apply the duration before calendar date conversion (ESM v37).' },
];

export const clockValueOffsetItem: CompletionEntry = { label: 'now + property minutes', insertText: 'now + ${1:minimumNotice} ${2|minutes,hours,days|}', documentation: 'Use a required scalar Int or Decimal command property as the amount (ESM v69).' };
export const clockReadOffsetItem: CompletionEntry = { label: 'now + read.property minutes', insertText: 'now + ${1:Terms}.${2:notice} ${3|minutes,hours,days|}', documentation: 'Use a protected read value as the amount in require only (ESM v69).' };

export const clockMappingItems: CompletionEntry[] = clockOperandItems.map(item => ({
    ...item,
    documentation: `ESM v62 command produces mapping source. Requires a scalar ${item.label.startsWith('now') ? 'DateTime' : 'Date'} target. Reads the command occurrence and calendar, not a command input.`,
}));

export const contextVariableItems: CompletionEntry[] = [
    ...identityProperties.map(property => ({
        label: `$identity.${property}${property === 'claims' ? '.' : ''}`,
        insertText: `$identity.${property}${property === 'claims' ? '.${1:name}' : ''}`,
        documentation: `The caller's ${property}, equivalent to $context.identity.${property}.`,
    })),
    { label: '$context.occurred', insertText: '$context.occurred', documentation: 'When the command or query was received.' },
    { label: '$context.tenant', insertText: '$context.tenant', documentation: 'The tenant the command or query is executing for.' },
    { label: '$context.audiences', insertText: '$context.audiences', documentation: 'The audiences the caller belongs to, supplied by the host.' },
    { label: '$context.command.', insertText: '$context.command.${1:property}', documentation: 'A property of the command being handled.' },
    { label: '$context.arguments.', insertText: '$context.arguments.${1:name}', documentation: 'An argument of the query being performed.' },
    { label: '$context.causedBy.subject', insertText: '$context.causedBy.subject', documentation: 'Subject of the identity that caused the command or query.' },
    { label: '$context.causedBy.name', insertText: '$context.causedBy.name', documentation: 'Display name of the identity that caused the command or query.' },
    { label: '$context.causedBy.userName', insertText: '$context.causedBy.userName', documentation: 'User name of the identity that caused the command or query.' },
    { label: '$context.causation.type', insertText: '$context.causation.type', documentation: 'What caused this — a command, a reactor, a schedule.' },
    { label: '$context.identity.id', insertText: '$context.identity.id', documentation: 'The identifier of the caller from the auth token.' },
    { label: '$context.identity.name', insertText: '$context.identity.name', documentation: 'The display name of the caller.' },
    { label: '$context.identity.userName', insertText: '$context.identity.userName', documentation: 'The user name of the caller.' },
    { label: '$context.identity.isAuthenticated', insertText: '$context.identity.isAuthenticated', documentation: 'Whether the caller is authenticated.' },
    { label: '$context.identity.roles', insertText: '$context.identity.roles', documentation: 'The roles the caller holds.' },
    { label: '$context.identity.claims.', insertText: '$context.identity.claims.${1:name}', documentation: 'The value of a claim the caller carries.' },
    { label: '$env.', insertText: '$env.${1:VAR_NAME}', documentation: 'An environment variable.' },
    // Every $eventContext path the event-context catalog lists, for projections - the underlying value of a concept
    // is left out, it reads the same as the member it belongs to.
    ...eventContextPaths
        .filter((path) => path.name !== 'value')
        .map((path) => ({ label: `$eventContext.${path.path}`, insertText: `$eventContext.${path.path}`, documentation: `${path.description} (PDL)` })),
];

export { moduleScopeItems as moduleItems, featureScopeItems as featureItems } from './scope-items';

// What a slice of each type can hold. A slice of an unknown type keeps everything.
const sliceMembers: Record<string, readonly string[]> = {
    StateChange: ['operation', 'file', 'description', 'event', 'event generation', 'command', 'constraint', 'screen', 'specification'],
    StateView: ['file', 'description', 'readmodel', 'graph', 'projection graph', 'query', 'query observable', 'projection', 'reducer', 'screen', 'specification', 'event', 'event generation'],
    Automation: ['operation', 'file', 'description', 'reaction', 'reducer', 'command', 'event', 'event generation', 'readmodel', 'specification'],
    Translate: ['file', 'description', 'capture', 'event', 'event generation', 'specification'],
};

export function sliceItemsFor(sliceType: string | undefined): CompletionEntry[] {
    const members = sliceType ? sliceMembers[sliceType] : undefined;
    return members ? sliceItems.filter(item => item.label === 'purpose' || item.label.startsWith('provide ') || item.label.startsWith('available ') || item.label.startsWith('shows ') || item.label === 'example' || item.label === 'documentation' || item.label === 'public event' || item.label === 'event from' || (item.label === 'direction' && sliceType === 'Translate') || members.includes(item.label)) : sliceItems;
}
