// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { parse } from '@cratis/screenplay-compiler';
import type { DocumentSymbols } from './symbols';
import { completionEntry } from './completion-entry';
import { streamIdPrefixDoc } from './keyword-docs';
import { documentationItem } from './documentation-item';
import { abilityBranchAt } from './ability-branch-context';
import { provideItems } from './provide-items';
import { providedValuesAt } from './provided-values';
import { purposeReferenceItem } from './purpose-items';
import { availabilityDeclarationItems, availableItems } from './availability-items';

import { eventContextPaths } from './event-context';
import { identityProperties } from './language';
import { exampleDeclarationItems } from './example-declaration-items';

export const streamIdPrefixItem = completionEntry('prefix', streamIdPrefixDoc, 'prefix "${1:text}"');

export const updateOnlyFromItems: CompletionEntry[] = [
    completionEntry('update only', 'Update only an existing row by payload key; never create or backfill. ESM v82.'),
];

export const optionalTypeItems: CompletionEntry[] = [
    completionEntry('optional', 'Allows the complete value, including a collection, to be absent.'),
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
    completionEntry('tokens personal', 'Only caller-owned personal tokens are supported; existing authorization still applies.'),
    completionEntry('query', 'Expose an explicit, keyed single-result query. Global and collection queries are refused.', 'query ${1:Qualified.Query}\n    scope read\n    description "${2:Read one item}"'),
    completionEntry('command', 'Expose an explicit command with write scope; no approval directive is supported.', 'command ${1:Qualified.Command}\n    scope write\n    description "${2:Change one item}"'),
];

export const agentOperationItems = (command: boolean): CompletionEntry[] => [
    { label: command ? 'scope write' : 'scope read', insertText: command ? 'scope write' : 'scope read', documentation: 'Commands require write scope. A query can require read or write scope.' },
    ...(!command ? [completionEntry('scope write', 'Require write scope for this query.')] : []),
    completionEntry('description', 'A non-empty description is required for every exposed operation.', 'description "${1:Purpose of this operation}"'),
];

export const identityItems: CompletionEntry[] = [
    completionEntry('description', 'Describes the caller metadata.', 'description "${1:caller details}"'),
    completionEntry('detail from claim', 'One typed detail sourced from a token claim.', '${1:detail} ${2:Type} from claim "${3:claim}"'),
    completionEntry('detail from query', 'A keyed, single-result query authorized without additional caller details.', '${1:detail} ${2:Type} from query ${3:Query} by \\$identity.id'),
    completionEntry('detail from code', 'An opaque inline source; authoring metadata, not executable.', '${1:detail} ${2:Type}\n    ```csharp\n    ${3:return value;}\n    ```'),
    completionEntry('detail from file', 'One file source; no refresh or cache directives.', '${1:detail} ${2:Type}\n    file ${3:Path}'),
];

export function identityMembers(symbols: DocumentSymbols, detail: NonNullable<DocumentSymbols['identityDetails']>[number]): NonNullable<DocumentSymbols['identityRowMembers']> {
    // The binder refuses a member with a composite type, so neither completion nor hover offers one.
    const composites = new Set((symbols.types ?? []).map(type => type.name));
    const named = (symbols.identityRowMembers ?? []).filter(member => member.rowType === detail.rowType && !composites.has(member.type));
    const own = named.filter(member => detail.query !== undefined && member.queries.includes(detail.query));
    return [...new Map((own.length ? own : named).map(member => [member.name, member])).values()];
}

export function contextVariableEntries(symbols: DocumentSymbols, lines: string[] = [], lineIndex = 0): CompletionEntry[] {
    const details = [...new Map((symbols.identityDetails ?? []).map(detail => [detail.name, detail])).values()];
    const provided = providedValuesAt(lines, lineIndex).map(value => ({ label: `$context.${value.name}`, insertText: `\\$context.${value.name}`, detail: value.type, documentation: `Provided at the ${value.level} level${value.isOpaque ? '; opaque, the model never evaluates it' : ''}.` }));
    const branch = abilityBranchAt(lines, lineIndex);
    const branchItems = branch === 'returned'
        ? [completionEntry('$result.', 'A field of the invoked ability\'s returns, readable in this branch.', '\\$result.${1:field}')]
        : branch === 'failed' ? [completionEntry('$failure.reason', 'Why the invoked ability failed, readable in this branch.', '\\$failure.reason')] : [];
    const declared = details.filter(detail => !identityProperties.includes(detail.name));
    const members = declared.flatMap(detail => identityMembers(symbols, detail).map(member => ({ label: `$identity.${detail.name}.${member.name}`, insertText: `\\$identity.${detail.name}.${member.name}`, detail: `${member.type}${member.isOptional ? ' optional' : ''}`, documentation: 'Member of a query-sourced caller detail (ESM v90). Can be recorded in command event mappings, not used to decide access.' })));
    return [...branchItems, ...contextVariableItems, ...provided, ...declared.map(detail => ({ label: `$identity.${detail.name}`, insertText: `\\$identity.${detail.name}`, detail: detail.type, documentation: 'Declared caller detail (ESM v81). Scalar details, or one member of a query-sourced detail (ESM v90), can be recorded in command event mappings, not used to decide access.' })), ...members];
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
    completionEntry('time zone member', 'A typed application time-zone input. ESM v37 admits calendar from $context.timeZone or a member declared in the context block; other context paths remain refused.', '${1:bookingZone} time zone'),
    completionEntry('description', 'Describes the application context; does not supply a runtime value.', 'description "${1:context intent}"'),
];

export const topLevelItems: CompletionEntry[] = [
    ...availabilityDeclarationItems,
    ...provideItems,
    completionEntry('secret', 'A named secret, declared once. The model never holds its value; a system setting maps to it with from secret.', 'secret ${1:Name}\n    description "${2:what the secret is for}"'),
    completionEntry('context', 'Typed application time-zone inputs. ESM v37 admits calendar from $context.timeZone or a member declared in the context block; other context paths remain refused. At most one block per application.', 'context\n    ${1:bookingZone} time zone'),
    completionEntry('time zone', 'ESM v37 application calendar using an IANA zone. Never falls back to the machine zone.', 'time zone "${1:Europe/Oslo}"'),
    completionEntry('time zone configurable default', 'ESM v37 application calendar default. Command calendar, scenario zone and execution-context zone take precedence.', 'time zone configurable default "${1:Europe/Oslo}"'),
    completionEntry('default locale', 'The locale the application uses when a user has not chosen one, as a BCP 47 tag that one of the model\'s .strings files carries. English stays the source catalog. Omit it to leave the default to the host.', 'default locale ${1:nb}'),
    completionEntry('command reads protected', 'Opts the application into protected command reads (ESM v25). Required absence rejects with Validation; matching intervening facts conflict. Each view and input key must pass admission; targets require separate version support.'),
    completionEntry('reaction batches atomic', 'Opts the composed application into atomic direct and refusal-branch reaction batches (ESM v22). Omit only to retain legacy per-fact behavior.'),
    completionEntry('platform standard', 'Records the standard profile. Requires an explicit agents block with tokens personal and adds no agent exposure.', 'platform standard'),
    completionEntry('agents', 'Explicit application allowlist for personal tokens. Ungated, global and unsupported query shapes are refused; ESM authoring-only (PLAY0268).', 'agents\n    tokens personal\n    query ${1:Qualified.Query}\n        scope read\n        description "${2:Read one item}"'),
    completionEntry('identity', 'Typed caller details (ESM v81); at most one block per application.', 'identity\n    ${1:detail} ${2:Type} from claim "${3:claim}"'),
    completionEntry('purpose', 'Report-only processing metadata. Not legal advice; referenced by module, feature and slice.', 'purpose ${1:Name}\n    description "${2:processing intent}"\n    basis ${3|consent,contract,legalObligation,vitalInterests,publicTask,legitimateInterests|}'),
    ...exampleDeclarationItems,
    completionEntry('eventsource', 'Application-owned source with nested streams, admitted by ESM v8. Pin the stored name before renaming a source with stored events; Default is reserved.', 'eventsource ${1:Name}\n    identifier ${2:Type}\n    stream ${3:Name}'),
    completionEntry('system', 'Application-scoped external system. Declare abilities on it (ESM v50); a system without abilities is not admitted by any supported executable model (ESM) version.', 'system ${1:Name}\n    description "${2:external system}"'),
    completionEntry('statemachine', 'Where a thing is in its lifecycle, derived from the read model it follows (ESM v36). Exactly one initial state; a transition is `on <Event> [when <condition>] -> <State>`; `entering send <Command>` or `entering start <Workflow>` says what entering a state does.', 'statemachine ${1:Name}\n    follows ${2:ReadModel}\n    state ${3:Placed} initial\n        on ${4:Event} -> ${5:Paid}\n    state ${5:Paid} final'),
    completionEntry('workflow', 'A durable process that runs one at a time per subject (ESM v36): trigger, action, decide, wait, approval, foreach and join nodes connected by outlets. An unconnected failed, rejected or expired outlet fails the run.', 'workflow ${1:Name}\n    for ${2:ReadModel}\n    trigger on ${3:Event}\n        -> ${4:Step}\n    action ${4:Step} invokes ${5:Command}'),
    completionEntry('import', 'Imports a type from another module by its qualified name.', 'import ${1:Module}.${2:Type}'),
    completionEntry('import from', 'Imports a public event contract with a nonblank opaque origin, not a file path. An import has no local shape, so executable binding still refuses it with PLAY0268.', 'import ${1:Module}.${2:Event} from "${3:origin}"'),
    completionEntry('import "…"', 'Imports other `.play` files by path or glob, relative to this file\'s folder, as whole documents of the application.', 'import "${1:**/*.play}"'),
    completionEntry('concept', 'Declares a formalized value type wrapping a primitive.', 'concept ${1:Name} : ${2|Uuid,String,Int,Decimal,Bool,Date,DateTime,Time|}'),
    completionEntry('concept (enum)', 'Declares a positional enumeration. Reordering or inserting members changes their stored numbers.', 'concept ${1:Name} : Enum\n    ${2:value}'),
    completionEntry('concept (pii with reason)', 'Declares a personal-data concept together with the reason it is personal data.', 'concept ${1:Name} : ${2|String,Uuid,Int,Decimal,Bool,Date,DateTime,Time|} pii\n    pii reason "${3:why this value is personal data}"'),
    completionEntry('type', 'Declares a composite value type — a named shape built from several properties.', 'type ${1:Name}\n    ${2:property} ${3:Type}'),
    completionEntry('policy', 'Declares a named authorization rule for commands and queries.', 'policy ${1:Name}\n    require ${2:authenticated}'),
    completionEntry('role', 'Declares a role the application owns: what it means, the roles it `carries` and `operator only` when only the operator may assign it. Once any role is declared, a policy that requires an undeclared role is a warning.', 'role ${1:Name}\n    description "${2:what holding this role means}"'),
    completionEntry('group', 'Declares a group whose membership is decided at runtime.', 'group ${1:Name}\n    description "${2:who belongs to this group}"'),
    completionEntry('module', 'Declares the top-level namespace — maps to a bounded context.', 'module ${1:Name}\n    '),
    completionEntry('domain', 'The domain the file belongs to — optional, at most one per file, before everything else.', 'domain ${1:Name}'),
    completionEntry('sticky', 'A sticky note on a domain canvas: personas, eventsources, givencontexts or seeddata.', 'sticky note on ${4|personas,eventsources,givencontexts,seeddata|}\n    description "${1:what the note says}"\n    position ${2:0} ${3:0}'),
    completionEntry('persona', 'A named role interacting with the application, with the policies it holds.', 'persona ${1:Name}\n    description "${2:who they are}"'),
    completionEntry('sink', 'A named store for read models or graphs.', 'sink ${1:Name} for ${2|readmodels,graphs|}'),
    completionEntry('user', 'A person a development or test session can act as, playing one or more personas. Never part of the executable model.', 'user ${1:name} "${2:Display Name}" as ${3:Persona}'),
    completionEntry('shape', 'The typed contract of the data a screen needs. A slice that adopts the screen provides it from one of its queries.', 'shape ${1:Name}\n    ${2:field} ${3:String}'),
    completionEntry('storyline', 'A named, ordered path through the model, such as a user journey. Each step names an element by kind. Never part of the executable model.', 'storyline ${1:Name} "${2:title}"\n    ${3|module,feature,slice,command,event,readmodel,query,screen,reaction|} ${4:Name} "${5:what happens}"'),
    completionEntry('authentication', 'Declares the identity providers of the application — at most one block per file.', 'authentication\n    provider ${1:Name}'),
    completionEntry('onboarding', 'Declares how people get into the application: self-signup, invitations, legal terms, an offering and emails. Needs authentication; at most one block per application.', 'onboarding\n    signup open creates tenant\n    invite member\n        by ${1:Persona}\n        grant ${2:Persona}'),
    completionEntry('seed', 'Declares events to seed into the event store per event source id.', 'seed\n    for ${1:EventSourceId}\n        ${2:EventType}'),
    completionEntry('layout', 'Declares the application shell with named slots.', 'layout ${1:Name}\n    ${2:slot}'),
    completionEntry('design system', 'Declares the design system of the application: its modes, tokens, components, words and rules. An application has exactly one.', 'design system ${1:Name}\n    modes light, dark\n    default theme ${2:Theme}\n    tokens\n        color\n            ${3:surface} "${4:The page background}"\n    components\n        ${5:Button}\n            parts text, background\n            variant ${6:primary}\n                text = color.${3:surface}'),
    completionEntry('theme', 'Declares a theme: the design system it implements, its palette, and a value for each token (per mode where the token differs).', 'theme ${1:Name}\n    implements ${2:DesignSystem}\n    palette\n        ${3:ink} = "${4:#111827}"\n    values\n        color.${5:surface} = palette.${3:ink}'),
    completionEntry('sample data', 'Declares a pack of demo rows a design surface or preview shows instead of a backend. Design and preview time only.', 'sample data ${1:Name}\n    title "${2:Title}"\n    locale ${3:en-GB}\n    shape ${4:ReadModel}\n        row\n            ${5:field} = ${6:"value"}'),
    completionEntry('ui profile', 'Binds a target platform and size to a layout, theme and component packages.', 'ui profile ${1:Name}\n    target platform ${2:web}\n    layout ${3:Layout}\n    theme ${4:Theme}'),
    completionEntry('behavior', 'A named interaction wiring, attached to a screen, form or dialog with `uses`.', 'behavior ${1:Name}\n    on ${2:click}\n        ${3:execute command}'),
    completionEntry('trigger', 'Declares an integration signal a reaction can run on.', 'trigger ${1:Name}\n    ${2:property} ${3:Type}'),
];

export const stateMachineItems: CompletionEntry[] = [
    completionEntry('description', 'Describes the state machine.', 'description "${1:what it tracks}"'),
    completionEntry('follows', 'The read model the state machine follows; its key identifies one instance.', 'follows ${1:ReadModel}'),
    completionEntry('state', 'A state. Add `initial` (exactly one) or `final` (no transitions out).', 'state ${1:Name}\n    on ${2:Event} -> ${3:State}'),
    completionEntry('specification', 'Pins the state machine with Given/When/Then.', 'specification ${1:Name}\n    given ${2:Event}\n        for "${3:key}"\n    when append ${4:Event}\n        for "${3:key}"\n    then is ${5:State}'),
];

export const stateItems: CompletionEntry[] = [
    completionEntry('on', 'The first transition on the event whose condition holds and whose target the current state allows is taken; anything else is ignored.', 'on ${1:Event} -> ${2:State}'),
    completionEntry('on … when', 'A guarded transition; the condition is over the followed read model after the event.', 'on ${1:Event} when ${2:property} == ${3:"value"} -> ${4:State}'),
    completionEntry('entering invokes', 'Invokes a command when the state is entered. It may run again on redelivery.', 'entering invokes ${1:Command}'),
    completionEntry('entering starts', 'Starts a workflow when the state is entered. It may run again on redelivery.', 'entering starts ${1:Workflow}'),
];

export const workflowItems: CompletionEntry[] = [
    completionEntry('description', 'Describes the workflow.', 'description "${1:what the process does}"'),
    completionEntry('for', 'The read model whose key is the subject; a workflow runs one at a time per subject.', 'for ${1:ReadModel}'),
    completionEntry('trigger on', 'Starts a run when the event happens.', 'trigger on ${1:Event}\n    -> ${2:Node}'),
    completionEntry('trigger when … enters', 'Starts a run when the state machine enters the state.', 'trigger when ${1:StateMachine} enters ${2:State}\n    -> ${3:Node}'),
    completionEntry('trigger every', 'Starts a run on a schedule.', 'trigger every ${1:1} ${2|minutes,hours,days|}\n    -> ${3:Node}'),
    completionEntry('trigger manual', 'Starts a run by hand.', 'trigger manual\n    -> ${1:Node}'),
    completionEntry('action ability', 'Calls a system ability. Inputs come from literals, the trigger, the subject or an earlier node\'s result (`Node.field`); one edge per declared outcome, plus `next` and `failed`.', 'action ${1:Name} invokes ${2:System}.${3:Ability}\n    ${4:input} = ${5:value}\n    next -> ${6:Node}\n    failed -> ${7:Node}'),
    completionEntry('compute', 'A workflow node that computes values in C# for later nodes to read as `Node.field`.', 'compute ${1:Name}\n    returns\n        ${2:field} ${3:Type}\n    ```csharp\n    return new { ${2:field} = 1 };\n    ```\n    next -> ${4:Node}'),
    completionEntry('action', 'Invokes a command. Optional `attempts n`, `timeout n unit`, `retry after n unit`. Outlets next, failed and refused.', 'action ${1:Name} invokes ${2:Command}\n    next -> ${3:Node}\n    failed -> ${4:Node}\n    refused -> ${5:Node}'),
    completionEntry('decide', 'Chooses between two outlets of your own: the first when the condition holds.', 'decide ${1:Name} when ${2:property} == ${3:true}\n    "${4:yes}" -> ${5:Node}\n    "${6:no}" -> ${7:Node}'),
    completionEntry('wait for', 'Waits for an event about the subject. Outlets resumed and expired.', 'wait ${1:Name} for ${2:Event} expires after ${3:1} ${4|days,hours,minutes|}\n    resumed -> ${5:Node}\n    expired -> ${6:Node}'),
    completionEntry('approval', 'Asks a persona or policy to approve.', 'approval ${1:Name} by ${2:Persona} expires after ${3:1} ${4|days,hours,minutes|}\n    approved -> ${5:Node}\n    rejected -> ${6:Node}\n    expired -> ${7:Node}'),
    completionEntry('foreach', 'Runs the each branch once per item of a collection property of the subject.', 'foreach ${1:Name} over ${2:items} parallel ${3:2}\n    each -> ${4:Node}\n    completed -> ${5:Node}'),
    completionEntry('join', 'Joins parallel branches back together.', 'join ${1:Name} ${2|all,any,at least 2|}'),
    completionEntry('specification', 'Pins a run with Given/When/Then.', 'specification ${1:Name}\n    given ${2:Event}\n        for "${3:key}"\n    when append ${4:Event}\n        for "${3:key}"\n    then completes'),
];

export const operationItems: CompletionEntry[] = [
    completionEntry('uses', 'Exactly one application-scoped external system.', 'uses ${1:System}'),
    completionEntry('description', 'Describes operation intent, without requiring code.', 'description "${1:intent}"'),
    completionEntry('input', 'Typed operation input; no identifier or generated modifier.', '${1:input} ${2:Type}'),
    completionEntry('execute', 'Optional execution intent; not admitted by any supported executable model (ESM) version yet.', 'execute\n    description "${1:effect}"'),
    completionEntry('compensate', 'Optional compensation intent; not admitted by any supported executable model (ESM) version yet.', 'compensate\n    description "${1:undo intent}"'),
];

export const operationImplementationItems: CompletionEntry[] = [
    completionEntry('hint', 'Ordered authoring guidance; not an executable implementation role.', 'hint "${1:implementation guidance}"'),
    completionEntry('file', 'Selects the phase’s sole source attachment.', 'file ${1:Path}'),
    ...['csharp', 'java', 'typescript', 'react', 'html', 'sql'].map(language => ({ label: language, insertText: fenced(language), documentation: 'Selects the phase’s sole inline source; not admitted by any supported executable model (ESM) version yet.' })),
];

export const systemItems: CompletionEntry[] = [
    completionEntry('description', 'Describes the system.', 'description "${1:the external system}"'),
    completionEntry('extension', 'The extension that realizes the system. Realization metadata; it changes no executable-model bytes.', 'extension "${1:ghcr.io/org/extension}" version ${2:1}'),
    completionEntry('setting from secret', 'Maps an extension setting to a named secret. The deployment binds the secret name to its store.', 'setting ${1:name} from secret ${2:SecretName}'),
    completionEntry('setting', 'A literal value for a non-secret extension setting. A setting not mentioned is read from systems.<System>.<setting>.', 'setting ${1:name} = ${2:"value"}'),
    completionEntry('setting in rehearsal', 'The value the setting has in one rehearsal. Without one, the rehearsal uses the production value, or rehearsals.<Rehearsal>.systems.<System>.<setting> from configuration.', 'setting ${1:name} in ${2:Rehearsal} = ${3:"value"}'),
    completionEntry('setting in rehearsal from secret', 'Maps the setting to a named secret in one rehearsal. Without one, the rehearsal uses the production value.', 'setting ${1:name} in ${2:Rehearsal} from secret ${3:SecretName}'),
    completionEntry('activation', 'Overrides how the extension is activated: always, or on demand with an optional idle after <n> <unit>.', 'activation ${1|always,on demand|}'),
    completionEntry('ability', 'One typed thing the system can be asked to do, with an effect class (default once).', 'ability ${1:Name} ${2|safe,idempotent,once|}\n    ${3:input} ${4:Type}\n    outcome ${5:Refusal}'),
];

export const abilityItems: CompletionEntry[] = [
    completionEntry('description', 'Describes the ability.', 'description "${1:what it does}"'),
    completionEntry('input', 'Typed ability input; no identifier or generated modifier.', '${1:input} ${2:Type}'),
    completionEntry('returns', 'The typed values the ability returns.', 'returns\n    ${1:field} ${2:Type}'),
    completionEntry('outcome', 'A named business result other than success; it carries no payload and cannot be named next, refused, failed, returned or expired.', 'outcome ${1:Name}\n    description "${2:business result}"'),
    completionEntry('answers later', 'The answer arrives after the invocation returns.'),
    completionEntry('implementation', 'The AbilityEffect attachment: hints, a file or a tagged fence.', 'implementation\n    hint "${1:how it is carried out}"'),
];

export const operationPhaseItems: CompletionEntry[] = [
    completionEntry('description', 'A description-only phase is valid, pending intent.', 'description "${1:phase intent}"'),
    completionEntry('implementation', 'Hints with optional source; phase owns File/Code, wrapper owns hints only.', 'implementation\n    hint "${1:guidance}"'),
    ...operationImplementationItems.filter(item => item.label !== 'hint'),
];

export const conceptItems: CompletionEntry[] = [
    completionEntry('generate uuid', 'Random UUID v4; 122 random bits. Implicit on Uuid concepts; String UUIDs are lowercase by default.'),
    completionEntry('generate uuidv7', 'Time-ordered UUID v7; 74 random bits. Exposes time, not monotonic within a millisecond.'),
    completionEntry('generate ulid', '26 uppercase Crockford base32 characters; 80 random bits. String concepts only.'),
    completionEntry('generate typeid', 'TypeID 0.3, lowercase UUIDv7 base32; 74 random bits. Empty prefix has no separator.', 'generate typeid "${1:user}"'),
    completionEntry('generate nanoid', 'String from a distinct printable ASCII alphabet; size × log2(alphabet size) random bits. Default: 21 × 6 = 126 bits.', 'generate nanoid ${1:21}'),
    completionEntry('generate bytes', 'Cryptographic random bytes, RFC 4648 without padding; 8 × count bits. Case applies only to hex/base32.', 'generate bytes ${1:32} ${2|base64url,hex,base32|}'),
    completionEntry('generate pattern', 'ESM v21 finite ASCII pattern with bounded repeats and UTC date segments. Distinct-support entropy excludes dates and check digits; generated fixtures use given clock when present.', 'generate pattern "${1:INV-{yyyy}{MM}-#{7}}"'),
    completionEntry('generate random', 'ESM v21 inclusive signed Int64 range; exact integral fixtures, not strings. A generated value, never an Int identifier.', 'generate random ${1:1}..${2:9}'),
    completionEntry('generate rule', 'ESM v21 ValueGeneration attachment: exactly one direct file or tagged fence. Closed context Now and Tenant; entropy is unknown. The reference runner requires a fixture and never executes the body.', 'generate rule ${1:Name}\n    file ${2:Generator.cs}'),
    completionEntry('validate checksum', 'String concepts only: validates the exact trailing check digits over preceding ASCII digits, including supplied and stored values. Generation alone does not add this rule.', 'validate checksum ${1|luhn,mod11,mod97|}'),
    completionEntry('description', 'Report-only authoring description; not a validation or compliance note.', 'description "${1:what this value represents}"'),
    completionEntry('file', 'Names the repository relative file this declaration is realized by, so the document can be navigated back to the code.', 'file ${1:Path}'),
    completionEntry('pii reason', 'A free-text concept note, not a lawful basis.', 'pii reason "${1:why this value is personal data}"'),
    completionEntry('secret reason', 'Records why the secret marker applies.', 'secret reason "${1:why this value is an operational secret}"'),
    completionEntry('secret scope', 'Explicit encryption scope; omitted scope keeps Chronicle’s Subject default.', 'secret scope ${1|subject,namespace,global|}'),
    completionEntry('pii special', 'GDPR Art. 9(1) special category of personal data.', 'pii special ${1|racialOrEthnicOrigin,politicalOpinions,religiousOrPhilosophicalBeliefs,tradeUnionMembership,genetic,biometric,health,sexLifeOrSexualOrientation|}'),
    completionEntry('pii criminal', 'Personal data relating to criminal convictions and offenses (GDPR Art. 10).'),
    completionEntry('validate', 'Validation rules that travel with the value everywhere it appears.', 'validate\n    ${1:not empty} message "${2:message}"'),
];

export const typeItems: CompletionEntry[] = [
    completionEntry('file', 'Names the repository relative file this declaration is realized by, so the document can be navigated back to the code.', 'file ${1:Path}'),
    completionEntry('description', 'A human-readable description of the type.', 'description "${1:what this shape represents}"'),
    completionEntry('property', 'A property of the type — a name and a type reference.', '${1:property} ${2:Type}'),
];

export const sliceItems: CompletionEntry[] = [
    purposeReferenceItem,
    ...availableItems,
    ...provideItems,
    documentationItem,
    completionEntry('shows event', 'A linked copy of an event declared in another slice.', 'shows event ${1:EventName}'),
    completionEntry('shows readmodel', 'A linked copy of a read model declared in another slice.', 'shows readmodel ${1:ReadModelName}'),
    ...exampleDeclarationItems,
    completionEntry('operation', 'Reusable slice-owned operation intent; not admitted by any supported executable model (ESM) version yet.', 'operation ${1:Name}\n    uses ${2:System}\n    ${3:input} ${4:Type}'),
    completionEntry('file', 'Names the repository relative file this declaration is realized by, so the document can be navigated back to the code.', 'file ${1:Path}'),
    completionEntry('public event', 'Declares a public event: a contract this application publishes. Admitted by ESM v9; an outbound Translate slice produces it through a projection that targets it.', 'public event ${1:Name}\n    ${2:property} ${3:Type}'),
    completionEntry('event from', 'An event with an opaque origin naming the application that owns it, not a path or declaration reference. It is a public event admitted by ESM v9; consume it with a capture over source events.', 'event ${1:Name} from "${2:origin}"\n    ${3:property} ${4:Type}'),
    completionEntry('direction', 'Translate direction, inbound or outbound, admitted by ESM v9. No transport or delivery guarantee is implied.', 'direction ${1|inbound,outbound|}'),
    completionEntry('event', 'Declares an event type — an immutable, past-tense fact.', 'event ${1:Name}\n    ${2:property} ${3:Type}'),
    completionEntry('event generation', 'Declares a complete numbered event generation; start at 1 and do not skip a number.', 'event ${1:Name} generation ${2:2}\n    ${3:property} ${4:Type}'),
    completionEntry('command', 'Declares a command — an imperative intent that produces events.', 'command ${1:Name}\n    ${2:property} ${3:Type}'),
    completionEntry('query', 'Declares a read-side entry point mapping to a return type.', 'query ${1:Name} => ${2:ReadModel}'),
    completionEntry('query observable', 'Declares a live read — the query keeps pushing as the read model changes, instead of answering once.', 'query ${1:Name} => observable ${2:ReadModel}'),
    completionEntry('readmodel', 'Declares the shape of a read model — its properties — that a projection, reducer or query fills and returns.', 'readmodel ${1:Name}\n    ${2:property} ${3:Type}'),
    completionEntry('graph', 'Declares the shape of a property graph — node labels with typed properties and the edge types between them — that a graph projection builds from events.', 'graph ${1:Name}\n    node ${2:Label}\n        ${3:id} ${4:Uuid} key\n    edge ${5:TYPE} source ${2:Label} target ${2:Label}'),
    completionEntry('projection graph', 'Declares how events project onto a property graph.', 'projection ${1:Name} => graph ${2:Graph}\n    node ${3:Label}\n        from ${4:EventType} key ${5:\\$eventSourceId}'),
    completionEntry('reducer', 'Declares a reducer building a read model from events with imperative code, for what a projection cannot express.', 'reducer ${1:Name} => ${2:ReadModel}\n    on ${3:EventType}\n        ```csharp\n        ${4}\n        ```'),
    completionEntry('specification', 'Given/when/then acceptance criteria for the slice.', 'specification ${1:Name}\n    given ${2:EventType}\n    when ${3:Command}\n    then ${4:EventType}'),
    completionEntry('projection', 'Declares how events project into a read model (PDL).', 'projection ${1:Name} => ${2:ReadModel}\n    from ${3:EventType}'),
    completionEntry('capture', 'Declares a change data capture converting external data into events (CDL).', 'capture ${1:Name}\n    source ${2:api}'),
    completionEntry('reaction', 'Declares behavior that runs when something happens.', 'reaction ${1:Name}\n    when ${2:Trigger}'),
    completionEntry('screen', 'Declares a UI screen.', 'screen ${1:Name}\n    data ${2:ReadModel} via query ${3:QueryName}'),
    completionEntry('constraint', 'Declares a server-side rule enforced before events are committed.', 'constraint ${1:Name}\n    unique ${2:property} on ${3:EventType}'),
];

export const commandItems: CompletionEntry[] = [
    ...availableItems,
    completionEntry('calendar', 'ESM v37 command calendar using an IANA zone; takes precedence over scenario zone, execution-context zone and application default.', 'calendar "${1:Europe/Oslo}"'),
    completionEntry('calendar from', 'ESM v37 admits $context.timeZone or a member declared in the context block; other context paths remain refused.', 'calendar from \\$context.timeZone'),
    documentationItem,
    completionEntry('property', 'An input of the command — a name and a type reference.', '${1:property} ${2:Type}'),
    completionEntry('produces operation', 'Declares ordered operation intent; not admitted by any supported executable model (ESM) version yet (PLAY0268).', 'produces operation ${1:Name}\n    uses ${2:System}\n    ${3:input} ${4:Type} = ${5:source}'),
    completionEntry('returns property', 'Scalar response from a direct command property, only on acceptance. Executable as ESM v7.', 'returns @${1:property}'),
    completionEntry('returns block', 'Unnamed record response with inferred or explicit field types, only on acceptance. Executable as ESM v7.', 'returns\n    ${1:field} = ${2:property}'),
    completionEntry('produces event', 'Declares a slice-owned generation-1 event and maps its properties. An omitted for uses the command identifier.', 'produces event ${1:Name}\n    ${2:property} ${3:Type} = ${4:source}'),
    completionEntry('identifier property', 'Marks the property a runtime resolves the event source id from. At most one per command.', '${1:property} ${2:Type} identifier'),
    completionEntry('authorize', 'References the policies that must pass for the command to execute.', 'authorize ${1:PolicyName}'),
    completionEntry('approve by', 'Names a role-based approver on the command (syntax preview; executable binding refuses it).', 'approve by ${1:Approver}'),
    completionEntry('reads', 'Declares a view the command consults. Executable binding is not yet supported.', 'reads ${1:View} by ${2:property}'),
    completionEntry('reads message', 'Names the refusal a protected command read returns when no instance exists (ESM v64). Use `$strings.<key>` for a localized message.', 'reads ${1:View} message "${2:message}"'),
    completionEntry('reads as', 'Names one instance of a view; every instance needs a unique alias when reading the same view more than once.', 'reads ${1:View} as ${2:alias} by ${3:property}'),
    completionEntry('validate', 'Declarative validation rules with messages.', 'validate\n    ${1:property} not empty message "${2:message}"'),
    { label: 'validate csharp', insertText: `validate\n    ${fenced('csharp')}`, documentation: 'Imperative validation in C#, yielding the message of every rule the artifact breaks.' },
    completionEntry('produces', 'Declares the event the command emits, with property mappings.', 'produces ${1:EventType}\n    ${2:property} = ${3:source}'),
    completionEntry('produces when', 'Conditionally emits an event when the condition holds.', 'produces when ${1:condition}\n    ${2:EventType}\n        ${3:property} = ${4:source}'),
    completionEntry('description', 'A human-readable description.', 'description "${1:what the command asks for}"'),
    completionEntry('concurrency', 'The scope of the concurrency check made when the command appends events.', 'concurrency\n    ${1|eventSource,sourceType,streamType,streamId,events|}'),
    completionEntry('handler', 'Fully imperative command implementation — file reference or inline C#, instead of produces.', 'handler\n    '),
];

export const eventItems: CompletionEntry[] = [
    completionEntry('property', 'A property of the event — a name and a type reference.', '${1:property} ${2:Type}'),
    completionEntry('description', 'Authoring metadata, as one line or a text/markdown fence.', 'description "${1:what happened}"'),
    completionEntry('documentation', 'Authoring-only Markdown documentation.', 'documentation\n    ```markdown\n    ${1:Details}\n    ```'),
    completionEntry('id', 'Preserves a previous persisted event name after a rename. Leave absent for new events.', 'id "${1:OldName}"'),
    completionEntry('tag', 'An event-type tag stamped on every occurrence.', 'tag ${1:audit}'),
];

export const inlineEventItems: CompletionEntry[] = [
    ...eventItems,
    completionEntry('for', 'Explicitly names the command identifier used as the event source.', 'for ${1:identifier}'),
    completionEntry('property mapping', 'Declares and maps an event property on one line.', '${1:property} ${2:Type} = ${3:source}'),
];

export const producesItems: CompletionEntry[] = [
    completionEntry('when', 'Guards the produced event with a condition.', 'when ${1:condition}'),
];

export const implementationItems: CompletionEntry[] = [
    completionEntry('hint', 'Ordered nonblank guidance for a handler implementation. Not an execution guarantee.', 'hint "${1:implementation guidance}"'),
    completionEntry('file', 'Selects one existing model-relative attachment.', 'file ${1:Path}'),
    ...['csharp', 'java', 'typescript', 'react', 'html', 'sql'].map(language => ({ label: language, insertText: fenced(language), documentation: 'Selects one inline payload. Handler execution remains unsupported.' })),
];

export const handlerItems: CompletionEntry[] = [
    completionEntry('may produce', 'Declares the events the handler body may produce, in any order or count (ESM v35, handler result contract v2). Cannot be combined with produces.', 'may produce\n    ${1:Event}'),
    completionEntry('implementation', 'Handler-only implementation intent with optional file or tagged fence. With no payload it is pending.', 'implementation\n    hint "${1:implementation guidance}"'),
    completionEntry('file', 'Delegates the command implementation to an external C# file.', 'file ${1:Path}'),
    { label: 'csharp', insertText: fenced('csharp'), documentation: 'Inline C# returning the events to append.' },
];

export const callerSourcedQueryKey: CompletionEntry = { label: 'by from caller', insertText: 'by ${1:reader} ${2:String} from \\$identity.${3|id,userName|}', documentation: 'Use an authenticated caller value for a String query key part (ESM v83).' };

export const queryComputedFieldItem = completionEntry('compute', 'Return the number of calendar days from one Date to another. Use a row Date field or today (ESM v91).', 'compute ${1:daysLate} = days from ${2:due} to ${3:today}');

export const queryItems: CompletionEntry[] = [
    completionEntry('calendar', 'Evaluate clock-based tones, fixed row filters and computed fields in this IANA zone (ESM v72).', 'calendar "${1:Europe/Oslo}"'),
    completionEntry('calendar from', 'Evaluate the query clock in a trusted context zone (ESM v72). A missing member rejects the query.', 'calendar from \\$context.timeZone'),
    completionEntry('tone', 'Compute status words and a companion Tone field on the server. Show the words as a table column. ESM v63.', 'tone ${1:dueState}\n    danger "${2:Overdue}" when ${3:dueDate} < today\n    otherwise success "${4:Not due}"'),
    ...availableItems,
    completionEntry('description', 'What the query is for, in prose — what a generator or reviewer works from.', 'description "${1:what this query is trying to accomplish}"'),
    completionEntry('by', 'Declares the identifying parameter of the query.', 'by ${1:param} ${2:Type}'),
    completionEntry('by parts', 'Declares a composite lookup. Supply every key part for a single instance.', 'by\n  ${1:part} ${2:Type}\n  ${3:part} ${4:Type}'),
    completionEntry('filter', 'Declares an optional filter parameter supplied by the caller.', 'filter ${1:param} ${2:Type} optional'),
    completionEntry('filter rows', 'Keeps rows matching a fixed predicate (ESM v71); no argument. Use today for Date and now for DateTime.', 'filter ${1:dueOn} < ${2:today}'),
    completionEntry('filter membership', 'Uses exact scalar or direct-member equality in a read-model collection (ESM v67). Use the collection name alone for scalar elements.', 'filter ${1:label} ${2:String} optional matching ${3:labels.label} contains $1'),
    completionEntry('filter matching', 'Matches scalar read-model text without regard to case; an empty argument leaves the collection unfiltered (ESM v61).', 'filter ${1:search} String optional matching ${2:property} contains $1'),
    completionEntry('filter from context', 'Declares a parameter filled from the query context instead of the caller.', 'filter ${1:param} ${2:Type} from \\$context.${3|tenant,causedBy.subject,occurred|}'),
    completionEntry('authorize', 'References the policies that must pass for the query to execute.', 'authorize ${1:PolicyName}'),
    completionEntry('performer', 'The code that performs the query — a file reference or an inline csharp/sql block.', 'performer\n    '),
];

export const queryToneItems: CompletionEntry[] = [
    completionEntry('danger', 'Critical status when the row condition matches.', 'danger "${1:Overdue}" when ${2:dueDate} < today'),
    completionEntry('warning', 'Caution status when the row condition matches.', 'warning "${1:Due today}" when ${2:dueDate} == today'),
    completionEntry('success', 'Positive status when the row condition matches.', 'success "${1:Settled}" when ${2:status} == "settled"'),
    completionEntry('otherwise', 'Optional last outcome, used when no case matches.', 'otherwise ${1|success,warning,danger|} "${2:Not due}"'),
];

export const performerItems: CompletionEntry[] = [
    completionEntry('file', 'Delegates the query implementation to an external file.', 'file ${1:Path}'),
    { label: 'csharp', insertText: fenced('csharp'), documentation: 'Inline C# returning the query result, with the QueryContext in scope as context.' },
    { label: 'sql', insertText: fenced('sql'), documentation: 'Inline SQL returning the query result.' },
];

export const intervalUnitItems: CompletionEntry[] = ['minutes', 'hours', 'days'].map(unit => ({ label: unit, insertText: unit, documentation: 'An interval length or buffer unit; Date intervals use days only.' }));

export const constraintItems: CompletionEntry[] = [
    completionEntry('no overlap for', 'Rejects overlapping intervals in the same scope (ESM v73). The booking is the event source.', 'no overlap ${1:startsAt} for ${2:lengthMinutes} ${3|minutes,hours,days|} on ${4:BookingMade} per ${5:resourceId}'),
    completionEntry('no overlap until', 'Rejects overlapping intervals with an explicit exclusive end (ESM v73).', 'no overlap ${1:startsAt} until ${2:endsAt} on ${3:BookingMade} per ${4:resourceId}'),
    completionEntry('buffer before', 'Keeps other intervals clear before this interval starts.', 'buffer before ${1:10} ${2|minutes,hours,days|}'),
    completionEntry('buffer after', 'Keeps other intervals clear after this interval ends.', 'buffer after ${1:15} ${2|minutes,hours,days|}'),
    completionEntry('description', 'Report-only description, distinct from the violation message.', 'description "${1:invariant intent}"'),
    completionEntry('unique', 'Enforces a unique property value across an event type.', 'unique ${1:property} on ${2:EventType}'),
    completionEntry('unique event', 'Enforces that the event type occurs at most once per event source.', 'unique event ${1:EventType}'),
    completionEntry('file', 'Delegates the constraint to a custom C# implementation.', 'file ${1:Path}'),
];

export const reactionItems: CompletionEntry[] = [
    documentationItem,
    completionEntry('from', 'Observe matching routed facts only, without filtering stream ids. ESM v10.', 'from ${1:Source.Stream}'),
    completionEntry('runs as system', 'Authenticated system identity with no roles for returned commands. Admitted by released ESM v10; claims are unknown.'),
    completionEntry('runs as system role', 'Exact system roles for every returned or invoked command, not imperative pipeline calls. Admitted by released ESM v10; claims are unknown.', 'runs as system role "${1:Role}"'),
    completionEntry('description', 'What the reaction does — a complete statement of intent before any code exists.', 'description "${1:what this reaction does}"'),
    completionEntry('when', 'An event, a declared trigger or a host signal that sets the reaction off. A trigger needs no body.', 'when ${1:Trigger}'),
    completionEntry('every', 'Runs the reaction on an interval.', 'every ${1:15} ${2|seconds,minutes,hours,days|}'),
    completionEntry('at', 'Runs the reaction at a time of day — every day unless narrowed with `on <Weekday>` or `on day <n>`.', 'at ${1:08:00}'),
    completionEntry('where', 'Narrows which occurrences actually run the reaction.', 'where ${1:condition}'),
];

export const reactionTriggerItems: CompletionEntry[] = [
    completionEntry('reads', 'The view this trigger consults. Optionally use `as <alias> by <trigger value>`; clock triggers take no values and cannot use `by`.', 'reads ${1:View}'),
    completionEntry('description', 'What this particular reaction does — enough on its own, with no file to point at.', 'description "${1:what this reaction does}"'),
    completionEntry('produces', 'An event the reaction appends.', 'produces ${1:EventType}'),
    completionEntry('invokes', 'A command the reaction hands on. A command is asked for, not produced — it may still be rejected.', 'invokes ${1:Command}'),
    completionEntry('invokes ability', 'Calls a system ability. Inputs are mapped from the event; `on returned`, `on failed` and `on <Outcome>` branches say what to append for each answer, reading `$result.<field>`, `$outcome.<field>` or `$failure.reason`.', 'invokes ${1:System}.${2:Ability}\n    ${3:input} = ${4:value}\n    on returned\n        produces ${5:EventType}\n    on failed\n        produces ${6:EventType}'),
    completionEntry('file', 'Delegates the reaction to an external C# file.', 'file ${1:Path}'),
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
    completionEntry('file', 'Names the repository relative file this declaration is realized by, so the document can be navigated back to the code.', 'file ${1:Path}'),
    completionEntry('description', 'What makes an occurrence of this trigger happen.', 'description "${1:when this occurs}"'),
    completionEntry('value', 'A value an occurrence hands the reaction. The type is optional.', '${1:name} ${2:Type}'),
];

export const specificationItems: CompletionEntry[] = [
    completionEntry('given identity', 'Synthetic audit identity for this action, separate from the authorization caller (ESM v85).', 'given identity\n    name "${1:Ada Clerk}"'),
    completionEntry('given time zone', 'ESM v37 deterministic scenario zone. Pair with given clock; overrides execution-context zone and application default, not a command calendar.', 'given time zone "${1:Europe/Oslo}"'),
    completionEntry('given clock', 'Explicit UTC instant required for a clock-using specification. Pair with given time zone (ESM v37).', 'given clock "${1:2026-10-02T09:00:00Z}"'),
    completionEntry('parameter', 'One typed value, supplied exactly once by every case.', 'parameter ${1:name} ${2:Type}'),
    completionEntry('case', 'One named complete set of concrete parameter values.', 'case ${1:Name}\n    ${2:parameter} = ${3:value}'),
    completionEntry('given caller as', 'An authenticated deterministic witness of a top-level persona; no body. Use explicit callers for negation over anything but roles, ownership claims and implementations.', 'given caller as ${1:Persona}'),
    completionEntry('description', 'Authoring-only description of what this scenario demonstrates.', 'description "${1:rule or case witnessed}"'),
    completionEntry('when redelivered', 'Selects exactly one given event occurrence and delivers it again to one named event-trigger reaction; the event is not appended again. Executable from ESM v17.', 'when redelivered ${1:Event} to ${2:Reaction}\n    for ${3:value}'),
    completionEntry('given operation fails', 'Failure fixture leaf; not admitted by any supported executable model (ESM) version yet (PLAY0268).', 'given operation ${1:Name} fails'),
    completionEntry('then operation', 'Partial requested-operation assertion; not admitted by any supported executable model (ESM) version yet (PLAY0268).', 'then operation ${1:Name}\n    ${2:input} = ${3:value}'),
    completionEntry('then compensated', 'Compensation assertion leaf; not admitted by any supported executable model (ESM) version yet (PLAY0268).', 'then compensated ${1:Name}'),
    completionEntry('file', 'Names the repository relative file this declaration is realized by, so the document can be navigated back to the code.', 'file ${1:Path}'),
    completionEntry('given', 'Establishes prior state by replaying an event before the command runs.', 'given ${1:EventType}\n    ${2:property} = ${3:value}'),
    completionEntry('given readmodel', 'Establishes prior read model state directly.', 'given readmodel ${1:ReadModelType}\n    ${2:property} = ${3:value}'),
    completionEntry('when', 'The command being exercised.', 'when ${1:CommandType}\n    ${2:property} = ${3:value}'),
    completionEntry('then', 'An event expected to be produced by the command.', 'then ${1:EventType}\n    ${2:property} = ${3:value}'),
    completionEntry('given graph', 'Seeds nodes and edges in a graph before the action.', 'given graph ${1:Graph}\n    has node ${2:Label} ${3:"key"}'),
    completionEntry('then graph', 'Asserts the nodes and edges a graph holds after the action; `no node` and `no edge` assert absence.', 'then graph ${1:Graph}\n    has node ${2:Label} ${3:"key"}'),
    completionEntry('then readmodel', 'The read model state expected after the command.', 'then readmodel ${1:ReadModelType}\n    ${2:property} = ${3:value}'),
    completionEntry('then no readmodel', 'Asserts that precisely one keyed read-model instance does not exist; another key may still be present.', 'then no readmodel ${1:ReadModelType} for ${2:key}'),
    completionEntry('then query', 'The ordered query results expected for explicit arguments. Remove the result block to assert an empty result.', 'then query ${1:QueryName}\n    arguments\n        ${2:argument} = ${3:value}\n    result\n        ${4:property} = ${5:value}'),
    completionEntry('then query rejected', 'Asserts a Validation rejection of one query, with no action or other outcomes. Executable from ESM v18.', 'then query ${1:Query}\n    arguments\n        ${2:argument} = ${3:value}\nthen error'),
    completionEntry('then error', 'A rejection, for a reason this specification does not name. After one actionless query, asserts exactly Validation (ESM v18), not a shape error or denial.'),
    completionEntry('then error "..."', 'A rejection, for the named reason. After one actionless query, asserts exactly Validation (ESM v18); cannot accompany results, no result, denial or another outcome.', 'then error "${1:reason}"'),
    completionEntry('given clock', 'The instant the scenario happens at - the occurrence time of everything it does. At most once.', 'given clock "${1:2026-10-05T08:00:00Z}"'),
    completionEntry('given capture', 'A record the capture\'s source held before.', 'given capture ${1:Capture}\n    ${2:field} = ${3:value}'),
    completionEntry('when clock', 'The clock reaches an instant, as the action.', 'when clock "${1:2026-10-05T09:00:00Z}"'),
    completionEntry('when trigger', 'An application trigger fires, as the action.', 'when trigger ${1:Trigger}\n    ${2:value} = ${3:value}'),
    completionEntry('when capture', 'The record a capture\'s source holds now, as the action.', 'when capture ${1:Capture}\n    ${2:field} = ${3:value}'),
    completionEntry('when query', 'Performs a query. Assert results or genuine absence; a concept-rule violation is rejected and can be asserted with then error from ESM v18.', 'when query ${1:Query}\n    ${2:argument} = ${3:value}'),
    completionEntry('then result', 'One result the query performed by `when query` returns, in order.', 'then result\n    ${1:property} = ${2:value}'),
    completionEntry('then no result', 'The query performed by `when query` returns nothing.'),
    completionEntry('then no events', 'Asserts the action appended no events, including after when append, where no reaction appended anything. Executable from ESM v17; cannot accompany event, error or denial expectations.'),
    completionEntry('given ability returns', 'Scripts what a system ability answers with in a reaction specification: the returned fields.', 'given ${1:System}.${2:Ability} returns\n    ${3:field} = ${4:value}'),
    completionEntry('given ability answers', 'Scripts a declared outcome of a system ability for a reaction specification.', 'given ${1:System}.${2:Ability} answers ${3:Outcome}'),
    completionEntry('given ability fails', 'Scripts a failed ability call for a reaction specification.', 'given ${1:System}.${2:Ability} fails "${3:reason}"'),
    completionEntry('then invokes', 'An invocation the slice\'s own reactions make, with the values it passes; unstated values are not compared. Once stated, every invocation must match in count and order. Executable from ESM v34.', 'then invokes ${1:Command}\n    ${2:property} = ${3:value}'),
];

const sharedScenarioLabels = new Set(['description', 'given', 'given readmodel', 'given caller as', 'given clock', 'given capture']);

export const scenarioItems = [
    completionEntry('step', 'Adds one action and its checkpoints to the scenario.', 'step ${1:Name}\n    when ${2:Command}'),
    ...specificationItems.filter(item => sharedScenarioLabels.has(item.label)),
];

export const scenarioStepItems = specificationItems.filter(({ label }) =>
    label === 'given caller as' || label === 'when' || (label.startsWith('when ') && label !== 'when redelivered') || label === 'then' || label.startsWith('then '));

// What follows a 'given', 'when' or 'then' already typed in a specification.
export const specificationStepItems: Record<'given' | 'when' | 'then', CompletionEntry[]> = {
    given: [
        completionEntry('operation', 'Syntax-only failure fixture; no children.', 'operation ${1:Name} fails'),
        completionEntry('clock', 'The instant the scenario happens at - the occurrence time of everything it does.', 'clock "${1:2026-10-05T08:00:00Z}"'),
        completionEntry('capture', 'A record the capture\'s source held before. Repeat it for several records.', 'capture ${1:Capture}\n    ${2:field} = ${3:value}'),
        completionEntry('readmodel', 'Establishes prior read model state directly.', 'readmodel ${1:ReadModelType}\n    ${2:property} = ${3:value}'),
        completionEntry('caller', 'The authorization caller the scenario runs as.', 'caller\n    ${1:authenticated}'),
        completionEntry('identity', 'Synthetic audit identity for this action (ESM v85).', 'identity\n    name "${1:Ada Clerk}"'),
    ],
    when: [
        completionEntry('redelivered', 'Selects exactly one given event occurrence and delivers it again to one named reaction; the event is not appended again. Executable from ESM v17.', 'redelivered ${1:Event} to ${2:Reaction}\n    for ${3:value}'),
        completionEntry('clock', 'The clock reaches an instant - what a scheduled reaction responds to.', 'clock "${1:2026-10-05T09:00:00Z}"'),
        completionEntry('trigger', 'An application trigger fires, with the values it carries.', 'trigger ${1:Trigger}\n    ${2:value} = ${3:value}'),
        completionEntry('capture', 'The record a capture\'s source holds now.', 'capture ${1:Capture}\n    ${2:field} = ${3:value}'),
        completionEntry('query', 'Performs a query; assert returned rows with `then result`, genuine absence with `then no result`, or a Validation rejection with `then error` (ESM v18).', 'query ${1:Query}\n    ${2:argument} = ${3:value}'),
        completionEntry('append', 'An event occurs, instead of a command being executed.', 'append ${1:EventType}\n    ${2:property} = ${3:value}'),
    ],
    then: [
        completionEntry('operation', 'Syntax-only partial operation assertion; not admitted by any supported executable model (ESM) version yet.', 'operation ${1:Name}\n    ${2:input} = ${3:value}'),
        completionEntry('compensated', 'Syntax-only compensation assertion; no children.', 'compensated ${1:Name}'),
        completionEntry('returns value', 'Scalar response expectation, compared by semantic value equality. Executable as ESM v7.', 'returns ${1:value}'),
        completionEntry('returns block', 'Nonempty subset of response fields asserted by name. Executable as ESM v7.', 'returns\n    ${1:field} = ${2:value}'),
        completionEntry('result', 'One result the query performed by `when query` returns, in order.', 'result\n    ${1:property} = ${2:value}'),
        completionEntry('result exactly', 'One result, with every property asserted.', 'result exactly\n    ${1:property} = ${2:value}'),
        completionEntry('no result', 'The query performed by `when query` returns nothing.'),
        completionEntry('no events', 'Asserts the action appended no events, including after when append. Executable from ESM v17.'),
        completionEntry('readmodel', 'The read model state expected afterwards.', 'readmodel ${1:ReadModelType}\n    ${2:property} = ${3:value}'),
        completionEntry('error', 'A rejection, for the named reason.', 'error "${1:reason}"'),
        completionEntry('denied', 'The action is denied to the caller.'),
        completionEntry('invokes', 'An invocation the slice\'s own reactions make, with the values it passes. Executable from ESM v34.', 'invokes ${1:Command}\n    ${2:property} = ${3:value}'),
    ],
};

export const namedRuleImplementationItems: CompletionEntry[] = [
    completionEntry('hint', 'Ordered nonblank authoring guidance. Does not execute or confirm the predicate.', 'hint "${1:predicate guidance}"'),
    completionEntry('file', 'The sole named-rule predicate attachment.', 'file ${1:Path}'),
    { label: 'csharp', insertText: fenced('csharp'), documentation: 'Opaque named-rule predicate returning a bool. Requires an admitting target.' },
];

export const commandRuleItems: CompletionEntry[] = [
    completionEntry('implementation', 'Command named-rule intent with optional file or tagged fence. Pending intent cannot bind.', 'implementation\n    hint "${1:predicate guidance}"'),
    ...namedRuleImplementationItems.filter(item => item.label !== 'hint'),
];

export const ruleItems: CompletionEntry[] = [
    completionEntry('file', 'Gives the named predicate its implementation in an external C# file.', 'file ${1:Path}'),
    { label: 'csharp', insertText: fenced('csharp'), documentation: 'Gives the named predicate its implementation as inline C# returning a bool.' },
];

export const policyItems: CompletionEntry[] = [
    completionEntry('description', 'Report-only description; does not supply an implementation.', 'description "${1:authorization intent}"'),
    completionEntry('require authenticated', 'Requires an authenticated caller.'),
    completionEntry('require anonymous', 'Admits every caller, including one without an identity. Stands alone, and must be the only gate on the commands and queries it authorizes.'),
    completionEntry('require role', 'Requires the caller to have a role.', 'require role "${1:role}"'),
    completionEntry('require group', 'Requires the caller to belong to a group.', 'require group "${1:Name}"'),
    completionEntry('require not role', 'Excludes callers with a role. Add authenticated to require a signed-in caller.', 'require not role "${1:role}"'),
    completionEntry('require not claim', 'Requires that no claim value matches the subject or a value.', 'require not claim "${1:claim}" matches ${2:subject}'),
    completionEntry('require claim', 'Requires a claim to match the subject or a value.', 'require claim "${1:claim}" matches ${2:subject}'),
    { label: 'csharp', insertText: fenced('csharp'), documentation: 'Fully custom policy logic in C#, returning a bool.' },
];

export const validateItems: CompletionEntry[] = [
    completionEntry('file', 'An imperative validation body from a file relative to the model root, as an alternative to a code fence.', 'file ${1:Validations/Check.cs}'),
    completionEntry('not empty', 'Text needs a non-whitespace character; null, empty and whitespace-only text fail. Uses Unicode White_Space (.NET char.IsWhiteSpace), including U+0085 but not U+FEFF, not JavaScript trim(). Collections need at least one element. Applies to concept and command rules in every ESM version; no trimming. Identity text is unchanged.', '${1:property} not empty message "${2:message}"'),
    completionEntry('max', 'Maximum length or value.', '${1:property} max ${2:500} message "${3:message}"'),
    completionEntry('min', 'Minimum length or value.', '${1:property} min ${2:1} message "${3:message}"'),
    completionEntry('contains', 'Literal ordinal UTF-16 substring comparison on scalar text.', '${1:property} contains "${2:text}"'),
    completionEntry('not contains', 'Rejects text containing the literal operand, compared ordinally.', '${1:property} not contains "${2:text}"'),
    completionEntry('decimals <=', 'At most this many decimal places (0 to 28) on a Decimal value; trailing zeros do not count.', '${1:property} decimals <= ${2:2} message "${3:message}"'),
    completionEntry('starts with', 'Literal ordinal UTF-16 prefix comparison on scalar text.', '${1:property} starts with "${2:text}"'),
    completionEntry('ends with', 'Literal ordinal UTF-16 suffix comparison on scalar text.', '${1:property} ends with "${2:text}"'),
    completionEntry('matches', 'Searches text using the portable flagless JavaScript match dialect. Use ^ and $ for the whole input. Exact legacy Studio text-rule lookarounds warn with PLAY0787 and lower to ordinal rules; other lookarounds and backreferences report PLAY0699. Named email rejects JavaScript whitespace, including U+00A0.', '${1:property} matches "${2:pattern}" message "${3:message}"'),
    completionEntry('rule', 'Names a predicate — optionally followed by an indented `file` reference or inline `csharp` block giving it a body; bare, it just states that a constraint exists.', '${1:property} rule ${2:PredicateName} message "${3:message}"'),
    completionEntry('==', 'The property must equal the value.', '${1:property} == ${2:value} message "${3:message}"'),
    completionEntry('!=', 'The property must not equal the value.', '${1:property} != ${2:value} message "${3:message}"'),
    completionEntry('length ==', 'The property must have an exact length.', '${1:property} length == ${2:3} message "${3:message}"'),
    completionEntry('all >', 'Every element of a collection must satisfy the comparison.', '${1:collection}.${2:property} all > ${3:0} message "${4:message}"'),
];

export const screenItems: CompletionEntry[] = [
    ...availableItems,
    completionEntry('description', 'Report-only description, not a localizable screen title.', 'description "${1:screen intent}"'),
    completionEntry('data', 'Binds a read model to the screen through a query.', 'data ${1:ReadModel} via query ${2:QueryName}'),
    completionEntry('action', 'Makes a command available for the selected item or for the screen as a whole.', 'action ${1:CommandName} for ${2|item,screen|}'),
    completionEntry('action "…"', 'One labeled button selecting the first matching command; hidden without a subject or match.', 'action "${1:Label}" for item\n    when item.${2:status} == "${3:open}" execute ${4:CommandName}\n    otherwise hidden'),
    completionEntry('layout', 'Uses a layout template and fills its slots.', 'layout ${1:LayoutName}'),
    completionEntry('section', 'A named structural section of the screen.', 'section ${1:name}'),
    completionEntry('table', 'A table widget over a read model or collection.', 'table ${1:name}\n    column ${2:property} label "${3:text}"'),
    completionEntry('summary', 'A summary widget showing labeled fields.', 'summary ${1:ReadModel}\n    field ${2:property} label "${3:text}"'),
    completionEntry('title', 'The title of the screen or section.', 'title "${1:text}"'),
    completionEntry('title … from data', 'Uses a property of the screen’s own single-item data for its heading and breadcrumb.', 'title "${1:fallback}" from data ${2:ReadModel}.${3:property}'),
    completionEntry('sketch', 'A sketch file beside the model.', 'sketch ${1:Screens/name.sketch.json}'),
    completionEntry('mockup', 'An HTML mockup page beside the model.', 'mockup ${1:Screens/name.html}'),
    completionEntry('image', 'An image beside the model.', 'image ${1:Screens/name.png}'),
    completionEntry('fits', 'Where the slice\'s screen fits, in order of preference — `fits dialog, drawer, pane`.', 'fits ${1|dialog,drawer,pane,panel,page|}'),
    completionEntry('show', 'In a template slot: shows another screen for the row a table or component has selected.', 'show ${1:Screen} by ${2:param} from ${3:table}.selection'),
    completionEntry('file', 'Full external implementation — Stage uses the referenced file.', 'file ${1:Path}'),
    { label: 'react', insertText: fenced('react'), documentation: 'Inline React/TSX component receiving the data contract as Props.' },
    { label: 'typescript', insertText: fenced('typescript'), documentation: 'Inline plain TypeScript.' },
    { label: 'html', insertText: fenced('html'), documentation: 'Inline static HTML.' },
];

export const actionSubjectItems: CompletionEntry[] = [
    completionEntry('for item', 'Requires one nearest data subject (a record or selected collection item). Binds compatible same-name inputs, then a unique nominal identifier/key match.'),
    completionEntry('for screen', 'The action is screen-scoped; plain and toolbar actions do not fill inputs from selected rows.'),
];

export const actionSubjectValueItems: CompletionEntry[] = actionSubjectItems.map(item => ({ ...item, label: item.label.slice(4), insertText: item.insertText.slice(4) }));

export const actionItems: CompletionEntry[] = [
    completionEntry('with … from', 'Explicit input binding, before compatible same-name and declared identifier/key bindings.', 'with ${1:property} from item.${2:property}'),
    completionEntry('navigate to', 'Navigates to a screen after the action completes.', 'navigate to ${1:ScreenName}'),
    completionEntry('label', 'The display label of the action.', 'label "${1:text}"'),
];

export function plainActionItemsFor(header: string | undefined): CompletionEntry[] {
    return /^action\s+[\w.]+\s+for\s+item(?:\s+label\b.*)?$/.test(header ?? '')
        ? [...actionItems, ...availableItems, completionEntry('presentation placement', 'Advisory row-menu grouping for this explicit item action. Omit to keep the flat action bar; it never changes selection, inputs or execution.', 'presentation placement "${1:row-menu}"')]
        : [...actionItems, ...availableItems];
}

export const guardedActionItems: CompletionEntry[] = [
    completionEntry('when … execute', 'First matching alternative selects the command; authorization never falls through.', 'when item.${1:status} == "${2:open}" execute ${3:CommandName}'),
    completionEntry('otherwise hidden', 'Hides the action when no alternative matches; also the default.'),
    completionEntry('otherwise execute', 'Selects a fallback command when no alternative matches and a subject exists.', 'otherwise execute ${1:CommandName}'),
    ...actionItems.filter(item => item.label !== 'label' && item.label !== 'with … from'),
];

export const screenDialogTargetItems: CompletionEntry[] = [
    completionEntry('screen', 'Opens a screen over the current screen as a dialog.', 'screen ${1:ScreenName}'),
];

export const screenDialogArgumentItems: CompletionEntry[] = [
    completionEntry('with', 'Binds a target screen key when the dialog opens.', 'with ${1:key} from ${2:item.key}'),
];

export const toolbarScreenDialogParameterItems: CompletionEntry[] = [
    completionEntry('parameter', 'Binds a target screen key when the dialog opens.', 'parameter ${1:key} from ${2:item.key}'),
];

export const interactionActionItems: CompletionEntry[] = [
    completionEntry('execute', 'Executes a command; denial never selects another alternative.', 'execute ${1:CommandName}'),
    completionEntry('navigate to', 'Navigates to the named screen.', 'navigate to ${1:ScreenName}'),
    completionEntry('open dialog', 'Opens a dialog.', 'open dialog ${1:DialogTemplate}'),
    completionEntry('open dialog screen', 'Opens a screen over the current screen as a dialog.', 'open dialog screen ${1:ScreenName}'),
    completionEntry('notify', 'Displays a message.', 'notify info "${1:Message}"'),
    completionEntry('confirm', 'Asks before continuing.', 'confirm "${1:Message}"\n    on success\n        execute ${2:CommandName}'),
    completionEntry('refresh', 'Refreshes a query-backed element.', 'refresh ${1:QueryName}'),
];

export const interactionChoiceItems: CompletionEntry[] = [
    completionEntry('when …', 'Selects a whole action list once against the rendered subject at gesture time.', 'when item.${1:status} == "${2:open}"\n    execute ${3:CommandName}'),
    completionEntry('otherwise', 'Final fallback list; without a subject nothing runs, including fallback.', 'otherwise\n    notify info "${1:Message}"'),
    ...interactionActionItems,
];

export const actionArgumentItems: CompletionEntry[] = [
    completionEntry('with … from', 'Explicit input binding for this command alternative, before compatible same-name fields, a unique nominal identifier/key match, or its form.', 'with ${1:property} from item.${2:property}'),
];

export const screenDataItems: CompletionEntry[] = [
    completionEntry('filter', 'Passes a fixed literal to a caller-supplied filter of the data query.', 'filter ${1:argument} = ${2:value}'),
];

export const tableItems: CompletionEntry[] = [
    completionEntry('search sets', 'Binds a table search box to a text matching filter of the query supplying the rows. An optional label accepts quoted text or `$strings.<key>`.', 'search sets ${1:Query}.${2:filter} label "${3:Search}"'),
    completionEntry('column', 'A column bound to a property.', 'column ${1:property} label "${2:text}"'),
    completionEntry('on row-click', 'Navigates when a row is clicked.', 'on row-click navigate to ${1:ScreenName} by ${2:param}'),
];

export const clockOperandItems: CompletionEntry[] = [
    completionEntry('today', 'ESM v37 calendar date; only integral day offsets. Command conditions, property rules, query tones and fixed query filters.'),
    completionEntry('now', 'ESM v37 instant; integral day/hour/minute offsets. Command conditions, property rules and fixed query filters (ESM v71).'),
    completionEntry('today - days', 'Subtract integral calendar days, not hours or minutes (ESM v37).', 'today - ${1:7} days'),
    completionEntry('now + hours', 'Add an integral duration to the instant (ESM v37).', 'now + ${1:2} hours'),
    completionEntry('date of now', 'Convert the instant to the selected calendar date (ESM v37).'),
    completionEntry('date of now + hours', 'Apply the duration before calendar date conversion (ESM v37).', 'date of now + ${1:2} hours'),
];

export const clockValueOffsetItem: CompletionEntry = completionEntry('now + property minutes', 'Use a required scalar Int or Decimal command property as the amount (ESM v69).', 'now + ${1:minimumNotice} ${2|minutes,hours,days|}');
export const clockReadOffsetItem: CompletionEntry = completionEntry('now + read.property minutes', 'Use a protected read value as the amount in require only (ESM v69).', 'now + ${1:Terms}.${2:notice} ${3|minutes,hours,days|}');

export const clockMappingItems: CompletionEntry[] = clockOperandItems.map(item => ({
    ...item,
    documentation: `ESM v62 command produces mapping source. Requires a scalar ${item.label.startsWith('now') ? 'DateTime' : 'Date'} target. Reads the command occurrence and calendar, not a command input.`,
}));

// A snippet reads an unescaped $name as a variable and inserts it as the bare name, so a literal root is escaped.
const escapeVariableRoots = (entry: CompletionEntry): CompletionEntry => ({ ...entry, insertText: entry.insertText.replace(/(?<!\\)\$(?=[A-Za-z])/g, '\\$') });

export const contextVariableItems: CompletionEntry[] = [
    ...identityProperties.map(property => ({
        label: `$identity.${property}${property === 'claims' ? '.' : ''}`,
        insertText: `$identity.${property}${property === 'claims' ? '.${1:name}' : ''}`,
        documentation: `The caller's ${property}, equivalent to $context.identity.${property}.`,
    })),
    completionEntry('$context.occurred', 'When the command or query was received.'),
    completionEntry('$context.tenant', 'The tenant the command or query is executing for.'),
    completionEntry('$context.audiences', 'The audiences the caller belongs to, supplied by the host.'),
    completionEntry('$context.command.', 'A property of the command being handled.', '$context.command.${1:property}'),
    completionEntry('$context.arguments.', 'An argument of the query being performed.', '$context.arguments.${1:name}'),
    completionEntry('$context.causedBy.subject', 'Subject of the identity that caused the command or query.'),
    completionEntry('$context.causedBy.name', 'Display name of the identity that caused the command or query.'),
    completionEntry('$context.causedBy.userName', 'User name of the identity that caused the command or query.'),
    completionEntry('$context.causation.type', 'What caused this — a command, a reactor, a schedule.'),
    completionEntry('$context.identity.id', 'The identifier of the caller from the auth token.'),
    completionEntry('$context.identity.name', 'The display name of the caller.'),
    completionEntry('$context.identity.userName', 'The user name of the caller.'),
    completionEntry('$context.identity.isAuthenticated', 'Whether the caller is authenticated.'),
    completionEntry('$context.identity.roles', 'The roles the caller holds.'),
    completionEntry('$context.identity.claims.', 'The value of a claim the caller carries.', '$context.identity.claims.${1:name}'),
    completionEntry('$env.', 'An environment variable.', '$env.${1:VAR_NAME}'),
    // Every $eventContext path the event-context catalog lists, for projections - the underlying value of a concept
    // is left out, it reads the same as the member it belongs to.
    ...eventContextPaths
        .filter((path) => path.name !== 'value')
        .map((path) => ({ label: `$eventContext.${path.path}`, insertText: `$eventContext.${path.path}`, documentation: `${path.description} (PDL)` })),
].map(escapeVariableRoots);

export { moduleScopeItems as moduleItems, featureScopeItems as featureItems } from './scope-items';

// What a slice of each type can hold. A slice of an unknown type keeps everything.
const sliceMembers: Record<string, readonly string[]> = {
    StateChange: ['operation', 'file', 'description', 'event', 'event generation', 'command', 'constraint', 'screen', 'specification'],
    StateView: ['file', 'description', 'readmodel', 'graph', 'projection graph', 'query', 'query observable', 'projection', 'reducer', 'screen', 'specification', 'event', 'event generation'],
    Automation: ['operation', 'file', 'description', 'reaction', 'reducer', 'command', 'event', 'event generation', 'readmodel', 'specification'],
    Translate: ['file', 'description', 'capture', 'projection', 'reducer', 'reaction', 'event', 'event generation', 'specification'],
};

export function sliceItemsFor(sliceType: string | undefined): CompletionEntry[] {
    const members = sliceType ? sliceMembers[sliceType] : undefined;
    return members ? sliceItems.filter(item => item.label === 'purpose' || item.label.startsWith('provide ') || item.label.startsWith('available ') || item.label.startsWith('shows ') || item.label === 'example' || item.label === 'documentation' || item.label === 'public event' || item.label === 'event from' || (item.label === 'direction' && sliceType === 'Translate') || members.includes(item.label)) : sliceItems;
}
