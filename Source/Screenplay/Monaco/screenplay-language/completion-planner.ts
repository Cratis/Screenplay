// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { propertyChoiceCompletions } from './property-choice-authoring';
import { enclosingChain, enclosingHeaders, fenceMap, indentOf, nearestEnclosingLine, withoutComment } from './document-context';
import { refusalContext } from './refusal-context';
import { generationCompletions } from './generation-completions';
import { namedRuleContext } from './named-rule-context';
import { continuationResponseCompletions } from './continuation-responses';
import { responseCompletions } from './response-completions';
import { dependencyTargetCompletions } from './dependency-completions';
import { exampleCompletions } from './example-authoring';
import { DocumentSymbols, scanDocument } from './symbols';
import { structureCompletion } from './structure-completions';
import { getSubLanguage } from './sub-language-registry';
import * as items from './completion-items';
import * as scope from './scope-items';
import { CompletionEntry } from './completion-items';
import { purposeItems } from './purpose-items';
import { groupItems, rehearsalItems, rehearsalOverridesItems, roleItems } from './availability-items';
import { readModelKeyCompletions } from './read-model-key-completions';
import { admitsDayDifference, queryComputedFieldCompletions } from './query-computed-field-completions';
import { commandReadCompletions } from './command-read-completions';
import { designCompletions } from './design-completions';
import { unmatchedJoinCompletion } from './sub-languages/projection/unmatched-joins';

// Matches a validation rule line ending in "rule <Name>" (optionally followed by a
// message clause) - both the command form ("<property> rule <Name>") and the
// concept implied-subject form ("rule <Name>"). Its first word is the property
// name, not "rule", so it can't be recognized through the chain[0] keyword switch
// the way "on <EventType>" or "handler" are - hence the dedicated regex check.
const productionRouteItem = { label: 'stream', insertText: 'stream ${1:Source.Stream}', documentation: 'Replace the whole command route for this event production. ESM v10.' };

const RULE_LINE_PATTERN = /(?:^|\s)rule\s+[A-Za-z_]\w*(?:\s+severity\s+(?:information|warning|error))?(?:\s+message\s+.*)?$/;

export type CompletionPlan =
    | { kind: 'none' }
    | { kind: 'entries'; entries: CompletionEntry[]; replaceLength?: number; replaceAfterLength?: number }
    | { kind: 'contextVariables'; replaceLength: number }
    | { kind: 'playFiles'; replaceLength: number }
    | { kind: 'policies' }
    | { kind: 'audiences' }
    | { kind: 'availabilities' }
    | { kind: 'rehearsals' }
    | { kind: 'roles' }
    | { kind: 'events' }
    | { kind: 'triggers' }
    | { kind: 'commands' }
    | { kind: 'producesTargets' }
    | { kind: 'screens' }
    | { kind: 'queries' }
    | { kind: 'types' };

// What the position sits inside, beyond the keyword chain: the whole header of each enclosing block, so a
// slice's type and a template's kind are known, and the document's own lines, so a declaration that may
// appear once is not offered again.
export interface CompletionScope {
    headers: readonly string[];
    document: readonly string[];
}

const declaredIn = (document: readonly string[], keyword: string) => document.some(line => new RegExp(`^${keyword}\\b`).test(line));

function topLevelEntries(document: readonly string[]): CompletionEntry[] {
    const singularDeclarations = ['domain', 'authentication', 'onboarding', 'identity', 'context', 'agents', 'platform'];
    return items.topLevelItems.filter(item => {
        const declaration = item.label === 'platform standard' ? 'platform' : item.label;
        return !singularDeclarations.includes(declaration) || !declaredIn(document, declaration);
    });
}

const isTemplate = (header: string | undefined) => /^(?:screen|dialog)\s+template\b/.test(header ?? '');

// A whole block as one completion entry. Continuation lines are indented relative to the line it is inserted on,
// which is how the editors indent a multi-line snippet.
function expansionEntry(text: string, indent: number): CompletionEntry {
    const relative = text.split('\n').map((line, index) => (index === 0 ? line : line.slice(Math.min(indent, indentOf(line))))).join('\n');
    const label = text.split('\n')[0].trim();
    return { label, insertText: relative.replace(/[$}\\]/g, '\\$&'), documentation: 'Expands the whole block from what the command and its events declare.' };
}

export function completionEntriesFor(chain: string[], where: CompletionScope = { headers: [], document: [] }): CompletionEntry[] {
    const construct = chain[0];
    if (construct === undefined) return topLevelEntries(where.document);
    if (construct === 'domain') return topLevelEntries(where.document).filter(entry => entry.label !== 'agents' && entry.label !== 'group' && entry.label !== 'platform standard');
    if (chain.includes('agents')) return construct === 'agents' ? items.agentItems : items.agentOperationItems(construct === 'command');
    if (chain.includes('sample') && !chain.includes('ui')) {
        if (construct === 'row') return scope.sampleRowItems;
        if (chain[1] === 'row' && /^[A-Za-z_]\w*$/.test(where.headers[0] ?? construct)) return scope.sampleShapeItems;
    }
    const subLanguage = getSubLanguage(construct);
    if (subLanguage) return subLanguage.completions ?? [];
    const header = where.headers[0];
    const protectedReads = where.document.some(line => /^\s*command\s+reads\s+protected\s*(?:\/\/.*)?$/.test(line));
    switch (construct) {
        case 'purpose':
            return purposeItems;
        case 'module':
            return items.moduleItems;
        case 'feature':
            return items.featureItems;
        case 'slice':
            return items.sliceItemsFor(header?.split(/\s+/)[1]);
        case 'concept':
            return /:\s*Enum\b/.test(header ?? '') ? [...items.conceptItems.filter(item => item.label !== 'validate checksum'), { label: 'enum member (numbered)', insertText: '${1:value} = ${2:0}', documentation: 'Every member must declare a unique int32 number. Keep published numbers unchanged; specifications name members, not numbers.' }] : items.conceptItems.filter(item => item.label !== 'validate checksum' || /:\s*String\b/.test(header ?? ''));
        case 'type':
            return items.typeItems;
        case 'command':
            return items.commandItems;
        case 'public':
        case 'event':
            return items.eventItems;
        case 'readmodel':
            return protectedReads ? [...scope.readModelItems, { label: 'stream', insertText: 'stream ${1:Source.Stream}', documentation: 'Fold a passive read model from one stream kind. Only a matching protected read can look it up. ESM v75.' }] : scope.readModelItems;
        case 'reducer':
            return scope.reducerItems;
        case 'form':
            return scope.formItems;
        case 'contribute':
            return scope.contributeItems;
        case 'behavior':
            return scope.behaviorItems;
        case 'persona':
            return scope.personaItems;
        case 'context':
            return items.applicationContextItems;
        case 'identity':
            return chain.includes('ui') ? scope.profileIdentityItems : items.identityItems;
        case 'authentication':
            return scope.authenticationItems;
        case 'onboarding':
            return scope.onboardingItems;
        case 'invite':
            return scope.inviteMemberItems;
        case 'legal':
            return scope.legalTermsItems;
        case 'emails':
            return scope.emailItems;
        case 'seed':
            return scope.seedItems;
        case 'theme':
            return scope.themeItems;
        case 'ui':
            return scope.uiProfileItems;
        case 'root':
            return chain.includes('ui') ? scope.profileRootTemplateItems : [];
        case 'appearance':
            return chain.includes('ui') ? scope.profileAppearanceItems : [];
        case 'sample':
            return chain.includes('ui') ? scope.profileSampleDataItems : scope.sampleDataItems;
        case 'shape':
            return chain[1] === 'sample' ? scope.sampleShapeItems : [];
        case 'on':
        case 'success':
        case 'failure':
        case 'confirm':
            return scope.outcomeItems;
        case 'layout':
            return scope.layoutItems;
        case 'navigation':
            return scope.navigationItems;
        case 'outlet':
            return /^outlet\s+\S+\s+of\b/.test(header ?? '') ? scope.outletDeclarationItems : scope.outletChangeItems;
        case 'toolbar':
            return scope.toolbarItems;
        case 'statemachine':
            return items.stateMachineItems;
        case 'state':
            return items.stateItems;
        case 'workflow':
            return items.workflowItems;
        case 'system':
            return items.systemItems;
        case 'rehearsal':
            return rehearsalItems;
        case 'role':
            return roleItems;
        case 'group':
            return chain.length === 1 ? groupItems : [];
        case 'overrides':
            return chain[1] === 'rehearsal' ? rehearsalOverridesItems : [];
        case 'ability':
            return items.abilityItems;
        case 'operation':
            return items.operationItems;
        case 'execute':
        case 'compensate':
            return items.operationPhaseItems;
        case 'produces':
            return chain.includes('command') ? [...items.producesItems, productionRouteItem] : items.producesItems;
        case 'handler':
            return items.handlerItems;
        case 'implementation':
            return chain[1] === 'handler' ? items.implementationItems : ['execute', 'compensate'].includes(chain[1]) ? items.operationImplementationItems : [];
        case 'reads':
            return [
                { label: 'by parts', insertText: 'by\n  ${1:part} = ${2:source}\n  ${3:part} = ${4:source}', documentation: 'Supply every composite read-model key part by name.' },
                ...(protectedReads && chain.includes('command') ? [
                    { label: 'stream', insertText: 'stream ${1:Source.Stream}', documentation: 'Read just one stream. Add a scalar or named streamId mapping if the stream declares one. ESM v75.' },
                ] : []),
            ];
        case 'stream':
            if (chain[1] === 'reads' && chain.includes('command')) return [
                { label: 'streamId', insertText: 'streamId = ${1:property}', documentation: 'Map the scalar stream id from a command property or literal.' },
                { label: 'streamId parts', insertText: 'streamId\n  ${1:part} = ${2:property}\n  ${3:part} = ${4:property}', documentation: 'Map every declared part of a composite stream id.' },
            ];
            if (chain.includes('produces')) return chain.includes('command') ? [...items.producesItems, productionRouteItem] : items.producesItems;
            if (isTemplate(where.headers.find(candidate => isTemplate(candidate)))) return scope.templateItems;
            return chain.includes('screen') ? items.screenItems : [];
        case 'query':
            return /\bgraph\s+/.test(header ?? '') ? items.queryItems : [
                ...items.queryItems, items.callerSourcedQueryKey, ...(admitsDayDifference(header) ? [items.queryComputedFieldItem] : []),
            ];
        case 'given':
            if (/^given identity$/.test(header ?? '')) return [
                { label: 'subject', insertText: 'subject "${1:clerk-1}"', documentation: 'Set the subject in this synthetic audit identity.' },
                { label: 'name', insertText: 'name "${1:Ada Clerk}"', documentation: 'Set the display name in this synthetic audit identity.' },
                { label: 'userName', insertText: 'userName "${1:ada}"', documentation: 'Set the user name in this synthetic audit identity.' },
            ];
            return /^given caller$/.test(header ?? '') ? [{ label: 'userName', insertText: 'userName "${1:alice}"', documentation: 'Set the authenticated caller’s user name for this specification (ESM v83).' }] : [];
        case 'tone':
            return chain[1] === 'query' ? items.queryToneItems : [];
        case 'performer':
            return items.performerItems;
        case 'constraint':
            return items.constraintItems;
        case 'reaction':
            return items.reactionItems;
        case 'invokes':
            return chain.includes('reaction') ? items.invocationItems : [];
        case 'trigger':
            return items.triggerItems;
        case 'when':
        case 'every':
        case 'at':
            return chain.includes('reaction') ? items.reactionTriggerItems : [];
        case 'scenario':
            return chain[1] === 'feature' ? items.scenarioItems : [];
        case 'step':
            return chain[1] === 'scenario' && chain[2] === 'feature' ? items.scenarioStepItems : [];
        case 'specification':
            return items.specificationItems;
        case 'policy':
            return items.policyItems;
        case 'validate':
            return chain.includes('concept') && /:\s*String\b/.test(where.headers.find(header => /^concept\s/.test(header)) ?? '')
                ? [...items.validateItems, { label: 'checksum', insertText: 'checksum ${1|luhn,mod11,mod97|}', documentation: 'Exact trailing check digits over preceding ASCII digits. String concepts only; also validates inputs and stored values.' }]
                : items.validateItems;
        case 'action':
            return items.plainActionItemsFor(header);
        case 'data':
            return chain.includes('screen') && /\bvia\s+query\b/.test(header ?? '') ? items.screenDataItems : [];
        case 'table':
        case 'summary':
            return items.tableItems;
        case 'screen':
            return isTemplate(header) ? scope.templateItems : items.screenItems;
        case 'dialog':
            return scope.templateItems;
        default:
            if (isTemplate(where.headers.find(candidate => isTemplate(candidate)))) return scope.templateItems;
            // Sections inside a screen expose the screen vocabulary.
            if (chain.includes('screen') || construct === 'section') return items.screenItems;
            if (chain[1] === 'may' && chain[2] === 'handler') return [productionRouteItem, { label: 'tag', insertText: 'tag ${1:value}', documentation: 'A tag resolved for each emitted event of this entry.' }];
            if (chain.includes('produces')) return chain.includes('command') ? [...items.producesItems, productionRouteItem] : items.producesItems;
            return [];
    }
}

function clockMappingEntries(chain: readonly string[], text: string): CompletionEntry[] | undefined {
    if (chain[0] !== 'produces' || !chain.includes('command') || !/^\s*[a-z_]\w*(?:\s+[\w.[\]?]+)?\s+=\s+[a-z ]*$/.test(text)) return undefined;
    return /\bdate\s+of\s+\w*$/.test(text) ? items.clockMappingItems.filter(item => item.label === 'now') : items.clockMappingItems;
}

// Decides what to complete at a position, without any editor dependency — the
// Monaco service and the VSCode extension both materialize the plan into items.
function callerKeyCompletion(lines: string[], fences: boolean[], lineIndex: number, before: string): CompletionPlan | undefined {
    const [parent, grandparent] = enclosingHeaders(lines, fences, lineIndex, indentOf(before));
    const query = parent === 'by' ? grandparent : /^\s*by\s+/.test(before) ? parent : undefined;
    if (!query || !/^query\s+/.test(query) || /\bgraph\s+/.test(query)) return undefined;

    if (/^\s*(?:by\s+)?[a-z_]\w*\s+[\w.]+\s+(?:f|fr|fro)?$/.test(before)) {
        return { kind: 'entries', entries: [{ label: 'from caller', insertText: 'from \\$identity.${1|id,userName|}', documentation: 'Use the authenticated caller for this key part (ESM v83).' }] };
    }
    if (!/^\s*(?:by\s+)?[a-z_]\w*\s+[\w.]+\s+from\s+(?:\$[\w.]*)?$/.test(before)) return undefined;

    const prefix = before.match(/\$[\w.]*$/)?.[0] ?? '';
    return {
        kind: 'entries', replaceLength: prefix.length,
        entries: ['$identity.id', '$identity.userName'].filter(source => source.startsWith(prefix)).map(source => ({
            label: source, insertText: '\\' + source, documentation: 'The authenticated caller supplies this String query key part (ESM v83).'
        }))
    };
}

const screenDialogPrefix = /^\s*(?:open|item\s+[A-Za-z_]\w*)\s+dialog\s+/;
const screenDialogTarget = /^screen\s+[\w.]*$/;
const dialogScreen = /^screen\s+[A-Za-z_]\w*(?:\.\w+)*$/;

function screenDialogCompletion(textBefore: string, parent: string | undefined): CompletionPlan | undefined {
    if (screenDialogPrefix.test(textBefore)) {
        const target = textBefore.replace(screenDialogPrefix, '');
        if (screenDialogTarget.test(target)) return { kind: 'screens' };
        if ('screen'.startsWith(target)) return { kind: 'entries', entries: items.screenDialogTargetItems };
    }
    if (parent && screenDialogPrefix.test(parent) && dialogScreen.test(parent.replace(screenDialogPrefix, ''))) {
        return { kind: 'entries', entries: parent.startsWith('open') ? items.screenDialogArgumentItems : items.toolbarScreenDialogParameterItems };
    }
    return undefined;
}

export function planCompletions(
    lines: string[],
    lineIndex: number,
    textBefore: string,
    symbols: DocumentSymbols = scanDocument(lines),
): CompletionPlan {
    const fences = fenceMap(lines);
    if (fences[lineIndex] || withoutComment(textBefore).length < textBefore.length) return { kind: 'none' };
    const computation = queryComputedFieldCompletions(lines, fences, lineIndex, textBefore, symbols);
    if (computation !== undefined) return computation;
    const screenDialog = screenDialogCompletion(textBefore, nearestEnclosingLine(lines, fences, lineIndex, indentOf(textBefore)));
    if (screenDialog !== undefined) return screenDialog;
    if (/^\s*concept\s+[\p{L}\p{Mn}\p{Nd}\p{Pc}]+\s*:\s*\w+\s+(?:(?:pii|personal|secret)\s+)*\w*$/u.test(textBefore)) {
        return { kind: 'entries', entries: ['pii', 'secret'].filter(marker => !new RegExp(`\\b${marker}\\b`).test(textBefore)).map(marker => ({ label: marker, insertText: marker, documentation: marker === 'pii' ? 'personal data (GDPR Art. 4(1)); renders Chronicle [PII]' : 'Operational secret; renders [Encrypted] + [NotAudited].' })) };
    }
    const generationChain = enclosingChain(lines, fences, lineIndex, indentOf(textBefore));
    if (generationChain[0] === 'projection' && /^\s*from\s+@?\w+(?:\.@?\w+)*\s+key\s+@?\w+(?:\.@?\w+)*\s+(?:u\w*)?$/.test(textBefore)) {
        return { kind: 'entries', entries: items.updateOnlyFromItems };
    }
    const inConcept = generationChain[0] === 'concept';
    if (generationChain[0] === 'generate' && generationChain[1] === 'concept' && /^generate\s+rule\s+/.test((nearestEnclosingLine(lines, fences, lineIndex, indentOf(textBefore)) ?? '').trim())) {
        return { kind: 'entries', entries: [
            { label: 'file', insertText: 'file ${1:Generator.cs}', documentation: 'The sole ValueGeneration source. Receives the provider-bound GenerationContext (Now, Tenant); returns String.' },
            { label: 'csharp', insertText: '```csharp\n${1:return value;}\n```', documentation: 'The sole ValueGeneration body. Reference execution requires fixtures; it never invokes this code.' },
        ] };
    }
    const generationEntries = inConcept || (generationChain[0] === 'validate' && generationChain[1] === 'concept') ? generationCompletions(lines, lineIndex, textBefore) : null;
    if (generationEntries !== null) return { kind: 'entries', entries: generationEntries };
    if (inConcept && /^\s*(?:secret|sensitive|@sensitive)\s+scope\s+\w*$/.test(textBefore)) {
        return { kind: 'entries', entries: ['subject', 'namespace', 'global'].map(scope => ({ label: scope, insertText: scope, documentation: 'Explicit secret encryption scope.' })) };
    }
    if (inConcept && /^\s*(?:pii|personal|@pii)\s+special\s+\w*$/.test(textBefore)) {
        return { kind: 'entries', entries: ['racialOrEthnicOrigin', 'politicalOpinions', 'religiousOrPhilosophicalBeliefs', 'tradeUnionMembership', 'genetic', 'biometric', 'health', 'sexLifeOrSexualOrientation'].map(category => ({ label: category, insertText: category, documentation: 'GDPR Art. 9(1) special category.' })) };
    }
    const continuationEntries = continuationResponseCompletions(lines, lineIndex, textBefore, symbols);
    if (continuationEntries !== null) return { kind: 'entries', entries: continuationEntries };
    const responseEntries = exampleCompletions(lines, lineIndex, textBefore) ?? responseCompletions(lines, lineIndex, textBefore, scanDocument(lines));
    if (responseEntries !== null) return { kind: 'entries', entries: responseEntries };
    const readEntries = commandReadCompletions(lines, lineIndex, textBefore, symbols);
    if (readEntries !== null) return { kind: 'entries', entries: readEntries };
    const callerKey = callerKeyCompletion(lines, fences, lineIndex, textBefore);
    if (callerKey) return callerKey;
    const keyEntries = readModelKeyCompletions(lines, lineIndex, textBefore, symbols);
    if (keyEntries !== null) return { kind: 'entries', entries: keyEntries };
    const dependencyEntries = dependencyTargetCompletions(lines, lineIndex, textBefore, symbols);
    if (dependencyEntries !== null) return { kind: 'entries', entries: dependencyEntries };

    // Inside the quotes of a file import, what is wanted is a path - replacing what has been typed so far.
    const importPath = textBefore.match(/^\s*import\s+"([^"]*)$/);
    if (importPath) {
        return { kind: 'playFiles', replaceLength: importPath[1].length };
    }

    // A quote or a slash only asks for a completion inside an import path.
    if (/["/]$/.test(textBefore)) return { kind: 'none' };

    const refusal = refusalContext(lines, lineIndex, indentOf(lines[lineIndex] ?? textBefore));
    if (/\$refusal\.\w*$/.test(textBefore)) {
        return { kind: 'entries', entries: refusal === undefined ? [] : ['reason', 'message', ...(/^on\s+refused\s+by\s+constraint(?:\s|$)/.test(refusal) ? ['constraint'] : [])].map(member => ({ label: member, insertText: member, documentation: 'String refusal value in branch event mappings; executable from ESM v19. Constraint is available only in a by constraint branch.' })) };
    }
    const clockChain = enclosingChain(lines, fences, lineIndex, indentOf(lines[lineIndex] ?? textBefore));
    if ((clockChain[0] === 'command' || clockChain[0] === 'query') && /^\s*calendar\s+from\s+(?:\$[\w.]*)?$/.test(textBefore)) {
        const prefix = textBefore.match(/\$[\w.]*$/)?.[0];
        return { kind: 'entries', entries: items.calendarContextEntries(lines, prefix) };
    }
    if (clockChain[0] === 'query') {
        if (/^\s*filter\s+\(?\s*[a-z_]\w*\s+$/.test(textBefore)) {
            return { kind: 'entries', entries: ['==', '!=', '<', '<=', '>', '>='].map(operator => ({ label: operator, insertText: operator + ' ', documentation: 'Compare a scalar row field in a fixed query filter.' })) };
        }
        if (/^\s*filter\s+\(?\s*[a-z_]\w*\s*(?:==|!=|<=|>=|<|>)\s+\w*$/.test(textBefore)) {
            return { kind: 'entries', entries: items.clockOperandItems.filter(item => !item.label.startsWith('date of')) };
        }
    }
    const clockMapping = clockMappingEntries(clockChain, textBefore);
    if (clockMapping !== undefined) return { kind: 'entries', entries: clockMapping };
    if (clockChain.includes('command') && (clockChain[0] === 'validate' || (clockChain[0] === 'command' && /^\s*produces\s+when\b/.test(textBefore))) &&
        /^\s*(?:require\s+|produces\s+when\s+)?[a-z_]\w*(?:\.\w+)*\s*(?:==|!=|>=|<=|>|<)\s+(?:[a-z ]*)$/.test(textBefore)) {
        const afterDateOf = /\bdate\s+of\s+\w*$/.test(textBefore);
        if (afterDateOf) return { kind: 'entries', entries: items.clockOperandItems.filter(item => ['today', 'now'].includes(item.label)) };
        const read = /^\s*require\s/.test(textBefore) && lines.some(line => /^command reads protected\s*$/.test(line));
        return { kind: 'entries', entries: [...items.clockOperandItems, items.clockValueOffsetItem, ...(read ? [items.clockReadOffsetItem] : [])] };
    }
    const contextVariableMatch = textBefore.match(/\$[\w.]*$/);
    if (contextVariableMatch) {
        return { kind: 'contextVariables', replaceLength: contextVariableMatch[0].length };
    }

    const currentLine = lines[lineIndex] ?? '';
    const effectiveIndent =
        textBefore.trim().length === 0 ? textBefore.length : indentOf(currentLine);
    const chain = enclosingChain(lines, fences, lineIndex, effectiveIndent);
    const joinFallback = unmatchedJoinCompletion(chain, textBefore, currentLine.slice(textBefore.length));
    if (joinFallback?.replaceLength) return { kind: 'entries', entries: [joinFallback.entry], replaceLength: joinFallback.replaceLength, replaceAfterLength: joinFallback.replaceAfterLength };
    const choiceEntries = propertyChoiceCompletions(lines, lineIndex, textBefore, symbols);
    if (choiceEntries && textBefore.trim()) return { kind: 'entries', entries: choiceEntries };
    const designEntries = designCompletions(lines, textBefore, chain);
    if (designEntries !== null) return { kind: 'entries', entries: [...(choiceEntries ?? []), ...designEntries] };
    if (chain.includes('screen')) {
        const subjectHeader = /^\s*(?:action\s+(?:"(?:[^"\\]|\\.)*"|\$strings\.[\w.]+|[\w.]+)|item\s+\w+\s+action\s+[\w.]+)\s+/;
        if (subjectHeader.test(textBefore)) {
            const suffix = textBefore.replace(subjectHeader, '');
            if (/^for\s+\w*$/.test(suffix)) return { kind: 'entries', entries: items.actionSubjectValueItems };
            if (/^(?:f|fo|for)?$/.test(suffix)) return { kind: 'entries', entries: items.actionSubjectItems };
        }
        let parentIndent = effectiveIndent;
        let guarded = false;
        for (let index = lineIndex - 1; index >= 0; index--) {
            if (fences[index]) continue;
            const parent = withoutComment(lines[index]);
            if (parent.trim().length === 0 || indentOf(parent) >= parentIndent) continue;
            parentIndent = indentOf(parent);
            if (/^\s*action\s+(?:"|\$strings\.)/.test(parent)) { guarded = true; break; }
            if (/^\s*screen\b/.test(parent)) break;
        }
        if (guarded) {
            if (/^\s*(?:when\b.*|otherwise)\s+execute\s+[\w.]*$/.test(textBefore)) return { kind: 'commands' };
            if (chain[0] === 'action') return { kind: 'entries', entries: items.guardedActionItems };
            if (['when', 'otherwise'].includes(chain[0])) {
                const parent = nearestEnclosingLine(lines, fences, lineIndex, effectiveIndent) ?? '';
                return { kind: 'entries', entries: /\bexecute\s+[\w.]+$/.test(parent) ? items.actionArgumentItems : [] };
            }
        }
    }
    if (['on', 'when', 'otherwise'].includes(chain[0])) {
        let parentIndent = effectiveIndent;
        for (let index = lineIndex - 1; index >= 0; index--) {
            if (fences[index]) continue;
            const parent = withoutComment(lines[index]);
            if (parent.trim().length === 0 || indentOf(parent) >= parentIndent) continue;
            parentIndent = indentOf(parent);
            if (/^\s*on\s+(?:click|double click|select|change)\s*$/.test(parent)) {
                return { kind: 'entries', entries: chain[0] === 'on' ? items.interactionChoiceItems : items.interactionActionItems };
            }
            if (/^\s*(?:screen|behavior|specification|reaction)\b/.test(parent)) break;
        }
    }
    if (chain[0] === 'on' && refusal !== undefined) return { kind: 'entries', entries: items.refusalItems };
    const ruleContext = namedRuleContext(lines, lineIndex, effectiveIndent);
    if (ruleContext === 'implementation') return { kind: 'entries', entries: items.namedRuleImplementationItems };
    if (ruleContext === 'rule') return { kind: 'entries', entries: items.commandRuleItems };

    const propertyOwner = ['public', 'event', 'command', 'type', 'readmodel', 'trigger', 'when', 'every', 'at'].includes(chain[0]) ||
        (chain[0] === 'produces' && /^produces\s+event\b/.test(nearestEnclosingLine(lines, fences, lineIndex, effectiveIndent) ?? ''));
    const propertyName = textBefore.trimStart().split(/\s+/)[0];
    const reservedProperty = (chain[0] === 'command' && ['reads', 'authorize', 'produces'].includes(propertyName)) ||
        (chain[0] === 'event' && propertyName === 'tag') ||
        (['trigger', 'when', 'every', 'at'].includes(chain[0]) && ['description', 'file', 'reads', 'produces', 'invokes'].includes(propertyName));
    const optionalPrefix = (match: RegExpMatchArray | null) => match !== null && 'optional'.startsWith(match[1]);
    const afterPropertyType = propertyOwner && !reservedProperty && optionalPrefix(textBefore.match(/^\s*@?[a-z_]\w*\s+[\w.]+(?:\[\])?\s+(\w*)$/));
    const afterQueryType = (chain[0] === 'query' && optionalPrefix(textBefore.match(/^\s*(?:by|filter)\s+[a-z_]\w*\s+[\w.]+(?:\[\])?\s+(\w*)$/))) ||
        optionalPrefix(textBefore.match(/^\s*query\s+[A-Za-z_]\w*\s*=>\s*(?:observable\s+)?[\w.]+(?:\[\])?\s+(\w*)$/));
    const eventPropertyOwner = chain[0] === 'event' || (chain[0] === 'produces' && /^produces\s+event\b/.test(nearestEnclosingLine(lines, fences, lineIndex, effectiveIndent) ?? ''));
    const subjectModifier = eventPropertyOwner && !reservedProperty ? textBefore.match(/^\s*@?[a-z_]\w*\s+([\w.]+)\s+(\w*)$/) : null;
    const subjectConcept = symbols.concepts.find(concept => concept.name === subjectModifier?.[1]);
    const subjectType = subjectConcept?.primitive ?? subjectModifier?.[1];
    const subjectTarget = (subjectType === 'String' || subjectType === 'Uuid' || (subjectType === 'Int' && subjectConcept !== undefined)) &&
        !subjectConcept?.attributes.some(attribute => ['pii', 'personal', 'secret', 'sensitive'].includes(attribute.replace(/^@/, '')));
    const afterSubjectType = subjectModifier !== null && subjectTarget && 'subject'.startsWith(subjectModifier[2]);
    const keyModifier = chain[0] === 'readmodel' ? textBefore.match(/^\s*@?[a-z_]\w*\s+[\w.]+\s+(\w*)$/) : null;
    const modifierEntries = [
        ...(keyModifier && 'key'.startsWith(keyModifier[1]) ? [{ label: 'key', insertText: 'key', documentation: 'Declares a required scalar read-model key part. Explicit keys replace inference. Supply every part by name when looking up one instance.' }] : []),
        ...((afterPropertyType || afterQueryType) && !/=>\s*observable\s+$/.test(textBefore) ? items.optionalTypeItems : []),
        ...(afterSubjectType ? [{ label: 'subject', insertText: 'subject', documentation: 'One required scalar event data-subject identity; not pii or secret. Report-only lineage metadata (PLAY0270), no ESM or provider output yet.' }] : []),
    ];
    if (modifierEntries.length > 0) return { kind: 'entries', entries: modifierEntries };

    // Gates and availabilities name audiences after `for` and availabilities after `with`; a persona lists the audiences it holds.
    if (/^\s*(?:available\s+)?for\b[\w\s()]*$/.test(textBefore) && (/^\s*available\b/.test(textBefore) || chain[0] === 'availability')) {
        return { kind: 'audiences' };
    }
    if (/^\s*(?:available\s+)?with\b[\w\s()]*$/.test(textBefore) && (/^\s*available\b/.test(textBefore) || chain[0] === 'availability')) {
        return { kind: 'availabilities' };
    }
    if (/^\s+audience\s+\w*$/.test(textBefore) && chain[0] === 'persona') {
        return { kind: 'audiences' };
    }
    // A rehearsal grants declared audiences; a system setting names a declared rehearsal after `in`.
    if (/^\s+grants\s+\w*$/.test(textBefore) && chain[0] === 'rehearsal') {
        return { kind: 'audiences' };
    }
    // Who may override availability in a rehearsal is written with the 'available for' grammar.
    if (/^\s+overrides\s+(?:narrow|widen)\s+for\b[\w\s()]*$/.test(textBefore) && chain[0] === 'rehearsal') {
        return { kind: 'audiences' };
    }
    // A role carries a declared role, or one another system owns.
    if (/^\s+carries\s+[\w.:-]*$/.test(textBefore) && chain[0] === 'role') {
        return { kind: 'roles' };
    }
    if (/^\s+setting\s+\w+\s+in\s+[\w-]*$/.test(textBefore) && chain[0] === 'system') {
        return { kind: 'rehearsals' };
    }
    if (/\bauthorize\s+[\w\s]*$/.test(textBefore) || chain[0] === 'authorize') {
        return { kind: 'policies' };
    }
    if (/\bwhen\s+\w*$/.test(textBefore) && chain.includes('reaction')) {
        return { kind: 'triggers' };
    }
    if (chain.includes('constraint') && /^\s*(?:buffer\s+(?:before|after)\s+\d+|no\s+overlap\s+\w+\s+for\s+\w+)\s+\w*$/.test(textBefore)) {
        return { kind: 'entries', entries: items.intervalUnitItems };
    }
    if (/\bon\s+\w*$/.test(textBefore) && chain.includes('constraint')) {
        return { kind: 'events' };
    }
    if (/\binvokes\s+\w*$/.test(textBefore) && chain.includes('reaction')) {
        return { kind: 'commands' };
    }
    if (/\b(?:on|unique\s+event)\s+\w*$/.test(textBefore) && chain[0] === 'constraint') {
        return { kind: 'events' };
    }
    if (/\bproduces\s+\w*$/.test(textBefore)) {
        return { kind: 'producesTargets' };
    }
    if (/\bnavigate\s+to\s+\w*$/.test(textBefore)) {
        return { kind: 'screens' };
    }
    if (chain[0] === 'table' && /^\s*search\s+sets\s+[\w.]*$/.test(textBefore)) {
        const target = textBefore.trimStart().split(/\s+/)[2];
        const qualifier = target.includes('.') ? target.slice(0, target.lastIndexOf('.')).split('.').at(-1) : null;
        const queries = symbols.queries.filter(query => query.matchingFilters?.length && (qualifier === null || query.name === qualifier));
        const names = new Set(qualifier === null ? queries.map(query => query.name) : queries.flatMap(query => query.matchingFilters ?? []));
        const documentation = qualifier === null ? 'Query that declares a matching filter.' : 'Matching filter set by the table search.';
        return { kind: 'entries', entries: [...names].map(name => ({ label: name, insertText: name, detail: qualifier === null ? 'query' : 'matching filter', documentation })) };
    }
    if (chain[0] === 'step' && chain[1] === 'scenario' && chain[2] === 'feature') {
        if (/^\s*when\s+query\s+[\w.]*$/.test(textBefore)) return { kind: 'queries' };
        const clause = textBefore.match(/^\s*(given|when|then)\s+\w*$/)?.[1];
        if (clause === 'given') return { kind: 'entries', entries: items.specificationStepItems.given.filter(entry => entry.label === 'caller') };
        if (clause === 'when') return { kind: 'entries', entries: items.specificationStepItems.when.filter(entry => entry.label !== 'redelivered') };
        if (clause === 'then') return { kind: 'entries', entries: items.specificationStepItems.then };
    }
    if (chain[0] === 'specification') {
        if (/^\s*when\s+query\s+[\w.]*$/.test(textBefore)) return { kind: 'queries' };
        const step = textBefore.match(/^\s*(given|when|then)\s+\w*$/);
        if (step) return { kind: 'entries', entries: items.specificationStepItems[step[1] as 'given' | 'when' | 'then'] };
    }
    if (/\b(?:via|then)\s+query\s+[\w.]*$/.test(textBefore)) {
        return { kind: 'queries' };
    }
    if (
        (chain[0] === 'event' || chain[0] === 'command' || chain[0] === 'type') &&
        /^\s+[a-z_]\w*\s+[\w[\]?]*$/.test(textBefore)
    ) {
        return { kind: 'types' };
    }
    if (chain[0] === 'query' && /^\s+(?:by|filter)\s+[a-z_]\w*\s+[\w[\]?]*$/.test(textBefore)) {
        return { kind: 'types' };
    }

    const enclosingLine = nearestEnclosingLine(lines, fences, lineIndex, effectiveIndent);
    if (enclosingLine && /^produces\s+operation\b/.test(enclosingLine)) return { kind: 'entries', entries: items.operationItems };
    if (enclosingLine && /^produces\s+event\b/.test(enclosingLine)) {
        if (/^\s+@?[a-z_]\w*\s+[\w[\]?]*$/.test(textBefore)) return { kind: 'types' };
        return { kind: 'entries', entries: chain.includes('command') ? [...items.inlineEventItems, productionRouteItem] : items.inlineEventItems };
    }
    if (enclosingLine && RULE_LINE_PATTERN.test(enclosingLine)) {
        return { kind: 'entries', entries: items.ruleItems };
    }

    const headers = enclosingHeaders(lines, fences, lineIndex, effectiveIndent);
    if (chain[0] === 'for' && chain.includes('seed')) return { kind: 'events' };
    if (chain[0] === 'may' && chain[1] === 'handler') {
        if (/^\s*[A-Za-z_]?\w*$/.test(textBefore)) return { kind: 'events' };
        if (/^\s*[A-Z][\w.]*\s+\w*$/.test(textBefore)) {
            return { kind: 'entries', entries: [
                { label: 'for', insertText: 'for ${1:property}', documentation: 'A scalar destination taken from the command.' },
                { label: 'for one of', insertText: 'for one of ${1:collection}', documentation: 'The body names one element of this command collection as each item\'s destination.' },
            ] };
        }
    }
    const entries = completionEntriesFor(chain, { headers, document: [...lines, ...(symbols?.authoringSources ?? []).flatMap(source => source.split('\n'))] });
    const expansion = chain[0] === 'command' ? structureCompletion(lines, lineIndex, ' '.repeat(effectiveIndent), '', symbols) : null;
    return { kind: 'entries', entries: expansion ? [expansionEntry(expansion.text, effectiveIndent), ...entries] : [...(choiceEntries ?? []), ...(joinFallback ? [joinFallback.entry] : []), ...entries] };
}
