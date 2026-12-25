// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { propertyChoiceClause } from '@cratis/screenplay-compiler';
import { actionSubjectHover } from './action-subject-authoring';
import { identityMembers } from './completion-items';
import { continuationResponseHover } from './continuation-responses';
import { reactionReferenceAt } from './reaction-authoring';
import { providedValueHover } from './provided-values';
import { refusalContext } from './refusal-context';
import { namedRuleContext } from './named-rule-context';
import { eventSourceHover } from './event-source-authoring';
import { exampleHover } from './example-authoring';
import { operationHover } from './operation-authoring';
import { DocumentSymbols, symbolsForBuffer } from './symbols';
import { responseAnalysis, responseAvailability } from './response-analysis';
import { enclosingChain, enclosingHeaders, fenceMap, indentOf, withoutComment } from './document-context';
import { directBody, propertyTypeReference, scanDocument } from './symbols';
import { typeReferenceText } from './TypeReferenceSymbol';
import { eventAnalysisSource } from './event-analysis-source';
import { getSubLanguage } from './sub-language-registry';
import { attributeDocs, contextVariableDocs, handlerIntentDocs, keywordDocs, specialCategoryDocs, specificationKeywordDocs } from './keyword-docs';
import { unmatchedJoinHover } from './sub-languages/projection/unmatched-joins';

function contextualKeywordDoc(word: string, line: string, before: string, owner: string, startColumn: number): string | undefined {
    if (owner === 'query' && /^\s*compute\s+[a-z_]\w*\s*=\s*days\s+from\s/.test(line) && ['compute', 'days', 'today'].includes(word)) {
        return 'Return the number of calendar days from a scalar Date field or `today` to another. At least one operand is a row field. `today` uses the query calendar. Authoring only (#1600).';
    }
    if (owner === 'projection' && isUpdateOnlyWord(word, line, startColumn)) return keywordDocs['update only'];
    if (word === 'platform' && !/^platform(?:\s|:|$)/.test(line)) return undefined;
    const clockWord = ['today', 'now', 'date', 'of', 'clock', 'calendar', 'zone'].includes(word);
    const property = before === '.' || /^\s*@?[a-z_]\w*\s+(?:String|Date|DateTime|Time|Int|Bool)\b/.test(line);
    return clockWord && property ? undefined : keywordDocs[word];
}

function isUpdateOnlyWord(word: string, line: string, startColumn: number): boolean {
    if (word !== 'update' && word !== 'only') return false;
    const header = /^\s*from\s+@?\w+(?:\.@?\w+)*\s+key\s+@?\w+(?:\.@?\w+)*(\s+update\s+only\s*)$/.exec(withoutComment(line));
    return header !== null && startColumn > header[0].length - header[1].length;
}

function commandApprovalHover(
    lines: string[],
    { lineIndex, word, startColumn }: { lineIndex: number; word: string; startColumn: number },
    { authoringDocuments, authoringSources, authoringPlacement, authoringPath, authoringPlacementResolved }: Partial<DocumentSymbols> = {},
): string | undefined {
    if (!/^\s*approve\p{White_Space}+by\p{White_Space}+/u.test(lines[lineIndex])) return undefined;
    const analysis = responseAnalysis(lines, authoringDocuments ?? authoringSources, authoringPlacement, authoringPath, authoringPlacementResolved);
    const commands = [...analysis.commands.values()];
    if (word === 'optional') {
        const approval = commands.some(command => command.approve?.location.line === lineIndex + 1);
        return approval ? `**optional** — ${keywordDocs.approve}` : undefined;
    }
    const property = commands.flatMap(command => command.properties).find(({ location }) => location.line === lineIndex + 1 && location.column === startColumn);
    return property?.name === word ? `**${property.name}** — ${typeReferenceText(property.type)}.` : undefined;
}

// Produces the hover markdown for a word at a position, without any editor
// dependency — the Monaco service and the VSCode extension share this content.
// Columns are 1-based, matching both editors' word-at-position APIs.
export function hoverContent(
    lines: string[],
    lineIndex: number,
    word: string,
    startColumn: number,
    endColumn: number,
    application?: DocumentSymbols,
): string | null {
    const fences = fenceMap(lines);
    if (fences[lineIndex]) return null;

    const line = lines[lineIndex] ?? '';
    if (endColumn - 1 > withoutComment(line).length) return null;
    let inString = false;
    let inTemplate = false;
    for (let index = 0; index < startColumn - 1; index++) {
        if (line[index] === '\\' && inString) index++;
        else if (line[index] === '"' && !inTemplate) inString = !inString;
        else if (line[index] === '`' && !inString) inTemplate = !inTemplate;
    }
    if (inString || inTemplate) return null;
    if (['open', 'dialog', 'screen'].includes(word) && /^\s*(?:open|item\s+\w+)\s+dialog\s+screen\s+\w/.test(line)) {
        return `**Screen dialog** — ${keywordDocs['dialog screen']}`;
    }
    if (['standard', 'oauth'].includes(word) && /^platform\s+standard(?:-oauth)?\b/.test(line)) return keywordDocs.platform;
    const inAgents = enclosingHeaders(lines, fences, lineIndex, indentOf(line)).includes('agents');
    if (inAgents && ['command', 'query', 'tokens', 'personal', 'scope', 'read', 'write', 'description'].includes(word)) return keywordDocs.agents;
    if (['choose', 'from', 'query', 'show'].includes(word) && /^\s*choose\s+\w+\s+from\s+query\s+/.test(line)) {
        return `**Toolbar choice** — \`${propertyChoiceClause}\` asks for a command input on this button or action item. Displays the named field and supplies the selected row key (keys for a collection input).`;
    }
    const headers = enclosingHeaders(lines, fences, lineIndex, indentOf(line));
    if (word === 'userName' && /^\s*userName\s+"/.test(line) && headers.includes('given caller')) {
        return 'Sets the specification caller’s user name, distinct from `id` and claims (ESM v83).';
    }
    if (['from', 'identity', 'id', 'userName'].includes(word) && /^\s*(?:by\s+)?[a-z_]\w*\s+[\w.]+\s+from\s+\$(?:context\.)?identity\.(?:id|userName)\b/.test(line) &&
        headers.some(header => /^query\s+/.test(header))) {
        return 'The authenticated caller supplies this String key part, not the request. Missing identity is denied. Graph query parts do not support `from` (ESM v83).';
    }
    const contextual = actionSubjectHover(line, word, startColumn) ?? commandApprovalHover(lines, { lineIndex, word, startColumn }, application);
    if (contextual) return contextual;
    const returned = continuationResponseHover(lines, lineIndex, word, startColumn, endColumn, application);
    if (returned) return returned;
    const reaction = reactionReferenceAt(lines, lineIndex, startColumn, endColumn, application);
    if (reaction) return reaction.content;
    const fixtureHover = exampleHover(lines, lineIndex, startColumn, endColumn, application);
    if (fixtureHover) return fixtureHover;
    const sourceHover = eventSourceHover(lines, lineIndex, startColumn, endColumn, application);
    if (sourceHover) return sourceHover;
    const operation = operationHover(lines, lineIndex, startColumn, endColumn, application);
    if (operation) return operation;
    const tokenAt = (column: number, name: string): boolean => {
        const start = column + (line[column - 1] === '@' ? 1 : 0);
        return word === name && startColumn === start && endColumn === start + name.length && line.slice(start - 1, endColumn - 1) === name;
    };
    const before = line.charAt(startColumn - 2);
    if (word === 'authorization' && enclosingChain(lines, fences, lineIndex, indentOf(line))[0] === 'purpose') return 'A quoted authorization in law for criminal-offence data (Art. 10).';

    if (enclosingChain(lines, fences, lineIndex, indentOf(line))[0] === 'concept' && /^\s*generate\b/.test(line)) {
        const generationDocs: Record<string, string> = {
            generate: 'The concept declares how; a command property declares generated. ESM v15 checks fixture shape and guards generated event sources against existing facts.',
            uuid: 'Random UUID v4, 122 random bits; about 3.27 × 10^17 values at 1% collision probability.',
            uuidv7: 'Time-ordered UUID v7, 74 random bits; about 1.95 × 10^10 values at 1% collision probability. Exposes time; not monotonic within a millisecond.',
            ulid: '26 Crockford base32 characters (uppercase by default), 80 random bits; about 1.56 × 10^11 values at 1% collision probability.',
            typeid: 'TypeID 0.3: lowercase UUIDv7 base32 with a 0..63-character prefix. 74 random bits; empty prefix has no separator.',
            nanoid: 'Default 21 characters over 64 symbols: 126 random bits. Custom entropy = size × log2(alphabet size).',
            bytes: '8 × count random bits; base64url, hex or base32 without padding. RFC 4648 unused trailing bits must be zero.',
            prefix: 'Printable ASCII prefix, at most 32 characters. UUID prefixes require a String concept; TypeID uses its own argument.',
            alphabet: 'NanoID only: 2..256 distinct printable ASCII characters.',
            case: 'lower or upper for String UUIDs, ULID, hex/base32 bytes. Never base64url, NanoID or TypeID.',
            pattern: 'ESM v21 finite ASCII pattern: # digits, ? uppercase letters, * uppercase letters and digits, classes, repeats 1..64 and UTC yyyy/yy/MM/dd segments. Final value including checksum is at most 256 characters. Counts distinct strings, not repeat decompositions; dates and check digits add no entropy.',
            random: 'ESM v21 inclusive signed Int64 range for an Int value. Fixtures must be integral numbers within the exact bounds. Int cannot be a generated identifier.',
            rule: 'ESM v21 ValueGeneration requirement with exactly one direct file or tagged fence. Returns String; the closed GenerationContext descriptor (Now, Tenant) is bound by each provider to its own type; Cratis C# binds the Fundamentals GenerationContext. Entropy is unknown. The reference runner uses a fixture and never executes the body.',
            checksum: 'Appends luhn/mod11/mod97 check digits, adding no entropy. mod11 excludes check digit 10. Generated fixtures check only suffix digit shape unless validate checksum is authored.',
            sequence: 'Reserved; binding refuses it until #619 is admitted.',
        };
        if (generationDocs[word]) return generationDocs[word];
    }

    const complianceHeader = /^\s*concept\s+[^\s:]+\s*:\s*\w+\s+/.exec(line);
    const complianceBody = enclosingChain(lines, fences, lineIndex, indentOf(line))[0] === 'concept' && /^\s*(?:@?pii|personal|@?sensitive|secret)\s+(?:reason|scope|special|criminal)\b/.test(line);
    if ((complianceHeader !== null && startColumn - 1 >= complianceHeader[0].length - 1) || complianceBody) {
        const doc = attributeDocs[word];
        if (doc) return doc;
        if (Object.hasOwn(specialCategoryDocs, word) && /^\s*(?:@?pii|personal)\s+special\s+/.test(line)) return `**${word}** — ${specialCategoryDocs[word]}`;
        if (word === 'special') return 'GDPR Art. 9(1) special category; requires pii. At most one category per concept.';
        if (word === 'criminal') return 'Personal data relating to criminal convictions and offenses (GDPR Art. 10); requires pii.';
        if (/^\s*(?:secret|sensitive|@sensitive)\s+scope\s+/.test(line) && ['subject', 'namespace', 'global'].includes(word)) return `**${word}** — Secret encryption scope${word === 'subject' ? ' per data subject' : word === 'namespace' ? ' per tenant namespace' : ' shared globally'}. Not an event-property subject role.`;
        if (word === 'scope') return 'Secret encryption scope: subject, namespace or global. Omitted scope keeps Chronicle’s Subject default; pii secret renders only [PII].';
    }
    if (before === '$' || before === '.') {
        const variable = line.substring(0, endColumn - 1).match(/\$[\w.]*$/)?.[0];
        if (variable) {
            if (variable.startsWith('$refusal')) {
                const branch = refusalContext(lines, lineIndex, indentOf(line));
                const member = variable.substring('$refusal.'.length);
                const descriptions: Record<string, string> = { reason: 'Refusal kind as a String: validation, constraint or authorization.', message: 'Messages of the classified kind joined with a newline in result order, verbatim including unresolved $strings keys; authorization uses its denial reason.', constraint: 'First violated constraint name in result order as a String, only in a by constraint branch.' };
                return branch !== undefined && descriptions[member] !== undefined ? `**${variable}** — ${descriptions[member]} Executable from ESM v19 in branch event mappings.` : null;
            }
            if (variable.startsWith('$identity.')) {
                const [name, memberName] = variable.substring('$identity.'.length).split('.');
                const symbols = symbolsForBuffer(lines, application);
                const detail = symbols.identityDetails?.find(detail => detail.name === name);
                const member = detail && identityMembers(symbols, detail).find(member => member.name === memberName);
                if (detail && member) return `**$identity.${detail.name}.${member.name}** — ${member.type}. Member of a query-sourced caller detail (ESM v90). Readable in command event mappings, not in authorization.`;
                if (detail) return `**$identity.${detail.name}** — ${detail.type}. Declared caller detail (ESM v81). Scalar details, or one member of a query-sourced detail (ESM v90), are readable in command event mappings, not in authorization.`;
            }
            const provided = providedValueHover(lines, lineIndex, variable);
            if (provided) return provided;
            const doc =
                contextVariableDocs[variable] ??
                (variable.startsWith('$env') ? contextVariableDocs['$env'] : undefined);
            if (doc) return doc;
        }
    }

    // Do not mistake a property/type named optional for the contextual modifier.
    const prefix = line.slice(0, startColumn - 1);
    // Commit to query-parameter context before matching the name and type.
    const followsPropertyType = /^\s*(?:by|filter)\s+/.test(prefix)
        ? /^\s*(?:by|filter)\s+[a-z_]\w*\s+[\w.]+(?:\[\])?\s+$/.test(prefix)
        : /^\s*@?[a-z_]\w*\s+[\w.]+(?:\[\])?\s+$/.test(prefix);
    const followsQueryType = /^\s*query\s+\w+\s*=>\s*(?:observable\s+)?[\w.]+(?:\[\])?\s+$/.test(prefix) &&
        !/^\s*query\s+\w+\s*=>\s*observable\s+$/.test(prefix);
    if (word === 'subject') {
        const source = eventAnalysisSource(lines);
        const subjectPrefix = /^\s*@?[a-z_]\w*\s+[\w.]+(?:\[\])?(?:\?|\s+optional)?(?:\s+generated)?(?:\s+identifier)?\s+$/.test(prefix);
        const ownerChain = enclosingChain(source, fences, lineIndex, indentOf(line));
        if (subjectPrefix && (ownerChain[0] === 'event' || /^produces\s+event\s+/.test(enclosingHeaders(source, fences, lineIndex, indentOf(line))[0] ?? ''))) {
            return '**subject** — This event property identifies its one data subject instead of the event source (decision 0008). Required scalar String, Uuid or their concepts, or an Int-backed concept; never pii or secret. Report-only lineage metadata (PLAY0270); no ESM bytes or provider output yet.';
        }
        if (/\bclaim\s+"(?:[^"\\]|\\.)*"\s+matches\s+$/.test(prefix) && ownerChain.includes('policy')) return `**subject** — ${keywordDocs.subject}`;
        return null;
    }
    if (word === 'optional' && (followsPropertyType || followsQueryType)) {
        return `**optional** — ${keywordDocs.optional}`;
    }

    if (word === 'implementation' || word === 'hint' || word === 'may' || word === 'produce') {
        const chain = enclosingChain(lines, fences, lineIndex, indentOf(line));
        const ruleContext = namedRuleContext(lines, lineIndex, indentOf(line));
        if ((word === 'implementation' && ruleContext === 'rule' && /^\s*implementation\s*$/.test(withoutComment(line))) ||
            (word === 'hint' && ruleContext === 'implementation' && /^\s*hint\s+"/.test(line))) {
            return `**${word}** — Command named-rule guidance with at most one file or tagged fence. No payload means pending and fails binding (PLAY0268). Attached predicates keep their existing pure RuleContext contract; reference execution is unsupported, never confirmation.`;
        }
        if (word === 'implementation' && chain[0] === 'handler' && /^\s*implementation\s*$/.test(withoutComment(line))) {
            return `**implementation** — ${handlerIntentDocs.implementation}`;
        }
        if ((word === 'may' || word === 'produce') && chain[0] === 'handler' && /^\s*may\s+produce\s*$/.test(withoutComment(line))) {
            return `**may produce** — ${handlerIntentDocs.mayProduce}`;
        }
        if (word === 'hint' && chain[0] === 'implementation' && chain[1] === 'handler' && /^\s*hint\s+"/.test(line)) {
            return `**hint** — ${handlerIntentDocs.hint}`;
        }
    }

    const symbols = scanDocument(lines);
    const owner = symbols.commands.filter(command => command.line < lineIndex).at(-1);
    const property = owner?.properties.find(property => property.name === word && property.line === lineIndex);
    if (property?.isGenerated || (word === 'generated' && owner?.properties.some(property => property.isGenerated && property.line === lineIndex) && followsPropertyType)) {
        return `**${property?.name ?? 'generated'}** — ${property ? typeReferenceText(propertyTypeReference(property)) + '. ' : ''}Generated value, not a request or form input. ${responseAvailability}`;
    }
    const response = owner?.response;
    if (response?.location.line === lineIndex + 1 && (tokenAt(response.location.column, 'returns') || (response.kind === 'ScalarCommandResponseSyntax' && tokenAt(response.source.location.column, response.source.property)))) {
        const source = response.kind === 'ScalarCommandResponseSyntax' ? owner?.properties.find(property => property.name === response.source.property) : undefined;
        return `**returns**${source ? ` — ${typeReferenceText(propertyTypeReference(source))}` : ' — unnamed record response'}. ${responseAvailability}`;
    }
    if (response?.kind === 'RecordCommandResponseSyntax') {
        const field = response.fields.find(field => field.location.line === lineIndex + 1 && (tokenAt(field.location.column, field.name) || tokenAt(field.source.location.column, field.source.property)));
        if (field) {
            const source = owner?.properties.find(property => property.name === field.source.property);
            const type = field.type ? typeReferenceText(field.type) : source ? typeReferenceText(propertyTypeReference(source)) : 'Unresolved type';
            return `**${field.name}** — ${type}${field.type ? ' (explicit)' : ' (inferred)'} = ${field.source.property}. ${source?.isGenerated ? 'Generated source, not request input. ' : ''}${responseAvailability}`;
        }
    }
    for (const specification of responseAnalysis(lines).specifications.values()) {
        if ((word === 'returns' && specification.thenReturns?.location.line === lineIndex + 1) || (word === 'generated' && specification.when?.generatedValues?.some(value => value.location.line === lineIndex + 1))) return responseAvailability;
    }

    const concept = symbols.concepts.find((candidate) => candidate.name === word);
    if (concept) {
        const attributes = concept.attributes.length ? ` ${concept.attributes.join(' ')}` : '';
        const values = concept.enumValues.length
            ? `\n\nValues: ${concept.enumValues.map((value, index) => concept.enumNumbers === undefined ? value : `${value} = ${concept.enumNumbers[index]}`).join(', ')}`
            : '';
        const reasons = Object.entries(concept.attributeReasons)
            .map(([attribute, reason]) => `\n\n**@${attribute}** — ${reason}`)
            .join('');
        return `\`\`\`screenplay\nconcept ${concept.name} : ${concept.primitive}${attributes}\n\`\`\`${reasons}${values}`;
    }

    const type = symbols.types.find((candidate) => candidate.name === word);
    if (type) {
        const properties = type.properties
            .map((property) => `${property.name} ${typeReferenceText(propertyTypeReference(property))}`)
            .join('\n');
        return `\`\`\`screenplay\ntype ${type.name}\n${properties}\n\`\`\``;
    }

    const policy = symbols.policies.find((candidate) => candidate.name === word);
    if (policy) {
        const body = policy.requires.length ? policy.requires.join('\n') : '(custom C#)';
        return `\`\`\`screenplay\npolicy ${policy.name}\n${body}\n\`\`\``;
    }

    const event = symbols.events.find((candidate) => candidate.name === word && candidate.line === lineIndex) ??
        symbols.events.filter((candidate) => candidate.name === word)
            .sort((left, right) => (right.generation ?? 1) - (left.generation ?? 1))[0];
    if (event) {
        const properties = event.properties
            .map((property) => `${property.name} ${typeReferenceText(propertyTypeReference(property))}${property.isSubject ? ' subject' : ''}`)
            .join('\n');
        return `\`\`\`screenplay\n${event.visibility === 'Public' ? 'public ' : ''}event ${event.name}${event.generation !== undefined ? ` generation ${event.generation}` : ''}${event.origin !== undefined ? ` from ${JSON.stringify(event.origin)}` : ''}\n${properties}\n\`\`\``;
    }

    const command = symbols.commands.find((candidate) => candidate.name === word);
    if (command && command.properties.length > 0) {
        const properties = command.properties
            .map(
                (property) =>
                    `${property.name} ${typeReferenceText(propertyTypeReference(property))}${property.isGenerated ? ' generated' : ''}${property.isIdentifier ? ' identifier' : ''}`,
            )
            .join('\n');
        return `\`\`\`screenplay\ncommand ${command.name}\n${properties}\n\`\`\`${command.response || command.properties.some(property => property.isGenerated) ? `\n\n${responseAvailability}` : ''}`;
    }

    // Sub-language keywords take precedence inside their construct.
    const chain = enclosingChain(lines, fences, lineIndex, indentOf(line));
    if (startColumn === indentOf(line) + 1) {
        if (word === 'scenario' && chain[0] === 'feature' && /^scenario\s+[A-Za-z_]\w*$/.test(withoutComment(line).trim())) {
            return '**scenario** — An ordered sequence across slices. Authoring preview; not executable yet.';
        }
        if (word === 'step' && chain[0] === 'scenario' && chain[1] === 'feature' && /^step\s+[A-Za-z_]\w*$/.test(withoutComment(line).trim())) {
            return '**step** — An optional caller, one action and its checkpoints.';
        }
    }
    for (const construct of [line.trim().split(/\s+/)[0], ...chain]) {
        const subLanguage = getSubLanguage(construct ?? '');
        const doc = subLanguage?.hovers?.[word];
        if (doc) return doc;
    }

    if (word === 'reads' && (chain[0] === 'every' || chain[0] === 'at') && chain.includes('reaction')) {
        return '**reads** — Declares a whole view this clock trigger consults: `reads <View>`. Clock triggers take no values, so `by` is unavailable.';
    }

    const step = line.trim().match(/^(given|when|then)\s+(?:no\s+)?(\w+)/);
    const scenarioClause = (chain[0] === 'scenario' && chain[1] === 'feature') || (chain[0] === 'step' && chain[1] === 'scenario' && chain[2] === 'feature');
    if (step && step[2] === word && (chain[0] === 'specification' || scenarioClause) && specificationKeywordDocs[word]) {
        return `**${word}** — ${specificationKeywordDocs[word]}`;
    }

    if (word === 'id' || word === 'documentation') {
        const source = eventAnalysisSource(lines);
        const inEvent = symbols.events.some(event => directBody(source, fences, event.line, indentOf(source[event.line])).includes(lineIndex));
        const directive = word === 'id' ? /^\s*id\s+"/.test(source[lineIndex]) : /^\s*documentation\s*$/.test(source[lineIndex]);
        const supportedOwner = inEvent || (word === 'documentation' && ['module', 'feature', 'slice', 'command', 'readmodel', 'reaction'].includes(chain[0]));
        if (!supportedOwner || !directive || startColumn !== indentOf(line) + 1) return null;
    }

    if (word === 'optional' || word === 'generated' || word === 'returns') return null;
    const fallbackDoc = chain[0] === 'all' && chain.includes('projection') ? unmatchedJoinHover(word, line, startColumn) : undefined;
    if (fallbackDoc) return fallbackDoc;
    const keywordDoc = contextualKeywordDoc(word, line, before, chain[0], startColumn);
    if (keywordDoc) return `**${word}** — ${keywordDoc}`;

    return null;
}
