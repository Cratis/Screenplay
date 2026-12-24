// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { CompletionEntry } from './completion-items';
import { enclosingChain, fenceMap, indentOf, withoutComment } from './document-context';
import { AuthoredEventSource } from './AuthoredEventSource';
import { AuthoredStream } from './AuthoredStream';
import { isSourceStreamName, isSourceStreamTypeName, sourceStreamPattern } from '@cratis/screenplay-compiler';
import { DocumentSymbols, symbolsForBuffer } from './symbols';
import { responseAnalysis } from './response-analysis';
import { typeReferenceText } from './TypeReferenceSymbol';
import { streamIdPrefixItem } from './completion-items';
import { streamIdPrefixDoc } from './keyword-docs';

export const eventSourceAvailability = 'Event sources, streams and declarative command routes are admitted in executable semantic model (ESM) v8. A route classifies events; it does not supply an identity destination. Property-path mappings remain unadmitted (PLAY0268); command handlers require a constrained implementation attachment (PLAY0800).';

export const specificationRouteAvailability = 'Specification event routes, including example routes, are admitted in executable semantic model (ESM) v8. Redelivery is executable from ESM v17, independently of its locator route.';

const routePrefix = sourceStreamPattern('^\\s*stream\\s+(?:[A-Za-z_]\\w*(?:\\.[A-Za-z_]\\w*)?\\.?)?$');
const keyPrefix = sourceStreamPattern('^\\s*streamId\\s*=\\s*([\\w.]*)$');
const identifierTypePrefix = sourceStreamPattern('^\\s*identifier\\s+[\\w.]*$');
const streamTypePrefix = sourceStreamPattern('^\\s*streamId\\s+[\\w.]*$');

export function analyzeEventSources(lines: string[], symbols?: DocumentSymbols) {
    symbols = symbolsForBuffer(lines, symbols);
    return responseAnalysis(lines, symbols?.authoringDocuments ?? symbols?.authoringSources?.filter(source => source !== lines.join('\n')) ?? [], symbols?.authoringPlacement, symbols?.authoringPath, symbols?.authoringPlacementResolved).eventSources;
}

export function eventSourceDetails(source: AuthoredEventSource, stream?: AuthoredStream): string {
    const hasPrefix = stream ? stream.prefix != null : source.streams.some(candidate => candidate.prefix != null);
    return [`**${stream ? `stream ${source.name}.${stream.name}` : `eventsource ${source.name}`}**`,
        stream?.description ?? source.description ?? '',
        source.identifier ? `Identifier type: ${typeReferenceText(source.identifier)}` : 'No identifier type declared.',
        stream ? stream.streamIdParts.length > 0 ? `Stream id parts: ${stream.streamIdParts.map(part => `${part.name} ${typeReferenceText(part.type)}`).join(', ')}` : stream.streamId ? `Stream id type: ${typeReferenceText(stream.streamId)}` : 'Unkeyed stream.' : source.streams.map(stream => `${stream.name}${stream.streamIdParts.length > 0 ? ` — ${stream.streamIdParts.map(part => `${part.name} ${typeReferenceText(part.type)}`).join(', ')}` : stream.streamId ? ` — ${typeReferenceText(stream.streamId)}` : ' — unkeyed'}`).join('\n'),
        stream?.prefix == null ? '' : `Stream id stored as ${JSON.stringify(stream.prefix)} + key.`,
        (stream?.id ?? (!stream ? source.id : null)) ? 'Stored-name pin (rename-only metadata; not a semantic ID).' : '',
        eventSourceAvailability,
        hasPrefix ? 'Stream id prefixes require ESM v89.' : ''].filter(Boolean).join('\n\n');
}

export function eventSourceReferenceAt(lines: string[], line: number, start: number, end: number, symbols?: DocumentSymbols) {
    const analysis = analyzeEventSources(lines, symbols);
    const at = (route: typeof analysis.routes[number]) => {
        const location = route.referenceLocation;
        const name = `${route.eventSource}.${route.stream}`;
        return location?.line === line + 1 && start >= location.column && end <= location.column + name.length &&
            withoutComment(lines[line] ?? '').slice(location.column - 1, location.column - 1 + name.length) === name;
    };
    const candidate = analysis.ambiguousCandidates.find(at);
    if (candidate) return { route: candidate, resolution: { state: 'ambiguous', source: undefined, stream: undefined }, target: undefined };
    const route = analysis.routes.find(at);
    if (!route) return null;
    const resolution = analysis.resolve(route.eventSource, route.stream);
    const sourcePart = end <= route.referenceLocation!.column + route.eventSource.length;
    return { route, resolution, target: resolution.state === 'unique' ? sourcePart ? resolution.source : resolution.stream : undefined };
}

// The location is a typed header start. Match its exact prefix, never search comments or another
// occurrence of the same name. Both hosts use this to navigate to the authored identifier.
export function eventSourceIdentifier(location: { line: number; column: number; path?: string }, name: string, source: string) {
    const line = withoutComment(source.split(/\r?\n/)[location.line - 1] ?? '');
    const prefix = line.slice(location.column - 1).match(/^(?:eventsource|stream)\s+/)?.[0];
    return prefix && line.slice(location.column - 1 + prefix.length, location.column - 1 + prefix.length + name.length) === name
        ? { ...location, column: location.column + prefix.length } : undefined;
}

export function eventSourceHover(lines: string[], line: number, start: number, end: number, symbols?: DocumentSymbols): string | null {
    symbols = symbolsForBuffer(lines, symbols);
    const analysis = analyzeEventSources(lines, symbols);
    const filter = analysis.contexts.get(line)?.observer?.from;
    if (filter?.location.line === line + 1 && /^\s*from\s+/.test(withoutComment(lines[line] ?? ''))) {
        const resolved = analysis.resolve(filter.eventSource, filter.stream ?? undefined);
        return resolved.source ? `${eventSourceDetails(resolved.source, resolved.stream)}\n\nObserves routed facts only. Stream ids are not filtered. Admitted by ESM v10.` : 'Unresolved observer filter (PLAY0665).';
    }
    const reference = eventSourceReferenceAt(lines, line, start, end, symbols);
    if (reference) return reference.resolution.source && reference.resolution.stream ? eventSourceDetails(reference.resolution.source, reference.resolution.stream) + (analysis.contexts.get(line)?.event ? `\n\n${specificationRouteAvailability}` : '')
        : `Physical stream owner: ${reference.resolution.state}; no route selected. ${'reasons' in reference.resolution ? reference.resolution.reasons.join(' ') : ''} ${eventSourceAvailability}`;
    const context = analysis.contexts.get(line);
    if (context?.event?.noStream?.location.line === line + 1 && start >= context.event.noStream.location.column && end <= context.event.noStream.location.column + 9)
        return `Assert an unrouted event; omitting a route on then leaves it unasserted. ${specificationRouteAvailability}`;
    if (context?.event && context.route?.streamId?.location.line === line + 1 && start === context.route.streamId.location.column && end === start + 8)
        return `Concrete literal stream id, not a command property mapping. ${specificationRouteAvailability}`;
    const blockLocation = context?.route?.directiveLocations?.streamId ?? context?.stream?.directiveLocations?.streamId;
    if (blockLocation?.line === line + 1 && start === blockLocation.column && end === start + 8)
        return `Composite stream id: named parts, not a pre-joined value. ${context?.event ? specificationRouteAvailability : eventSourceAvailability}`;
    for (const part of context?.route?.streamIdParts ?? []) {
        if (part.location.line === line + 1 && start === part.location.column && end === start + part.property.length)
            return `Authored stream id part **${part.property}**. ${context?.event ? `Concrete literal. ${specificationRouteAvailability}` : eventSourceAvailability}`;
    }
    if (context?.stream && /^\s*prefix\s+"/.test(withoutComment(lines[line] ?? '')) && start === indentOf(lines[line]) + 1 && end === start + 6 &&
        enclosingChain(lines, fenceMap(lines), line, indentOf(lines[line]))[0] === 'stream')
        return `**prefix** — ${streamIdPrefixDoc}`;
    const declaration = context?.stream ?? context?.source;
    if (declaration) {
        const name = eventSourceIdentifier(declaration.location, declaration.name, lines.join('\n'));
        if (name?.line === line + 1 && start === name.column && end === start + declaration.name.length && context?.source) {
            const confidence = analysis.resolve(context.source.name, context.stream?.name);
            return eventSourceDetails(context.source, context.stream) + (confidence.state === 'unique' ? '' : `\n\nPhysical ownership: ${confidence.state}. ${confidence.reasons.join(' ')}`);
        }
    }
    const mapping = context?.route ? [context.route.streamId, ...context.route.streamIdParts].find(mapping => mapping?.location.line === line + 1) : undefined;
    if (mapping && context?.command) {
        if (mapping.location.line === line + 1 && start === mapping.location.column && end === start + 8)
            return `Authored stream id mapping. ${eventSourceAvailability}`;
        const expression = mapping.source as { kind?: string; path?: string; location?: { line: number; column: number } };
        if (expression.kind === 'PathExpressionSyntax' && expression.path && expression.location?.line === line + 1 &&
            start >= expression.location.column && end <= expression.location.column + expression.path.length) {
            const typed = responseAnalysis(lines, symbols?.authoringDocuments ?? symbols?.authoringSources?.filter(source => source !== lines.join('\n')) ?? [], symbols?.authoringPlacement, symbols?.authoringPath, symbols?.authoringPlacementResolved);
            const prefix = expression.path.slice(0, end - expression.location.column);
            const parts = prefix.split('.');
            let properties = context.command.properties;
            let optional = false;
            let collection = false;
            for (const [index, part] of parts.entries()) {
                const matches = properties.filter(property => property.name === part);
                if (matches.length !== 1) break;
                const property = matches[0];
                optional ||= property.type.isOptional;
                collection ||= property.type.isCollection;
                if (index === parts.length - 1)
                    return `**${part}** — ${typeReferenceText({ ...property.type, isOptional: optional, isCollection: collection })}. Command source for authored stream id. ${eventSourceAvailability}`;
                const types = typed.operations.types.filter(type => type.name === property.type.name);
                if (types.length !== 1 || collection) break;
                properties = types[0].properties.map(property => ({ ...property, isIdentifier: false }));
            }
        }
    }
    if (context?.source && /^\s*id\s+"/.test(withoutComment(lines[line] ?? '')) && start === indentOf(lines[line]) + 1 && end === start + 2)
        return `Stored-name pin: rename-only metadata, not a semantic identity or an automatic refactor. ${eventSourceAvailability}`;
    const type = context?.stream?.streamIdParts.find(part => part.type.location?.line === line + 1)?.type ?? context?.stream?.streamId ?? context?.source?.identifier;
    if (type && type.location?.line === line + 1 && start >= type.location.column && end <= type.location.column + type.name.length)
        return `${typeReferenceText(type)} — authored ${context?.stream ? 'stream id' : 'identifier'} type. ${eventSourceAvailability}`;
    return null;
}

function streamIdHeader(lines: string[], line: number, owner: number): number | null {
    const indent = indentOf(lines[line] ?? '');
    for (let index = line - 1; index > owner; index--) {
        const text = withoutComment(lines[index]);
        if (!text.trim() || indentOf(text) >= indent) continue;
        return text.trim() === 'streamId' ? index : null;
    }
    return null;
}

export function eventSourceCompletions(lines: string[], line: number, before: string, symbols: DocumentSymbols): CompletionEntry[] | null {
    // .NET word characters are UTF-16 code units; supplementary letters are not identifiers.
    if (fenceMap(lines)[line] || withoutComment(before).length < before.length || /[\uD800-\uDFFF]/.test(before)) return null;
    const analysis = analyzeEventSources(lines, symbols);
    const context = analysis.contexts.get(line);
    const indent = before.trim() ? indentOf(lines[line]) : before.length;
    const chain = enclosingChain(lines, fenceMap(lines), line, indent);
    if (context?.observer && ['reaction', 'reducer'].includes(chain[0])) {
        if (/^\s*from\s+[\w.]*$/.test(before) && (!context.observer.from || context.observer.from.location.line === line + 1)) {
            const prefix = before.trim().split(/\s+/)[1] ?? '';
            return analysis.declarations.filter(source => analysis.resolve(source.name).state === 'unique').flatMap(source => [
                { name: source.name, source, stream: undefined },
                ...source.streams.filter(stream => analysis.resolve(source.name, stream.name).state === 'unique').map(stream => ({ name: `${source.name}.${stream.name}`, source, stream }))
            ]).filter(target => target.name.startsWith(prefix)).map(target => ({ label: target.name, insertText: prefix.includes('.') ? target.stream?.name ?? target.name : target.name, documentation: 'Observes routed facts from this source or stream. Stream ids are not filtered. ESM v10.' }));
        }
    }
    if (context?.route && indent > indentOf(lines[context.route.location.line - 1])) {
        const stream = analysis.resolve(context.route.eventSource, context.route.stream).stream;
        if (stream?.streamIdParts.length) {
            const typed = responseAnalysis(lines, symbols.authoringDocuments ?? symbols.authoringSources?.filter(source => source !== lines.join('\n')) ?? [], symbols.authoringPlacement, symbols.authoringPath, symbols.authoringPlacementResolved);
            const literal = (name: string) => {
                const primitive = typed.operations.concepts.find(concept => concept.name === name)?.type ?? name;
                return primitive === 'Int' ? '0' : primitive === 'Uuid' ? '"00000000-0000-0000-0000-000000000000"' : '"${1:value}"';
            };
            if (streamIdHeader(lines, line, context.route.location.line - 1) !== null) {
                const mapping = sourceStreamPattern('^\\s*([A-Za-z_]\\w*)\\s*=(?!=|>)\\s*([\\w.]*)$').exec(before);
                if (mapping) {
                    const part = stream.streamIdParts.find(part => part.name === mapping[1]);
                    if (!part) return [];
                    if (context.event) return [{ label: part.name, insertText: literal(part.type.name), documentation: specificationRouteAvailability }];
                    if (!context.command) return [];
                    const concepts = typed.operations.concepts.filter(concept => concept.name === part.type.name);
                    if (part.type.isOptional || part.type.isCollection || !(['String', 'Uuid'].includes(part.type.name) || concepts.length === 1 && ['String', 'Uuid', 'Int'].includes(concepts[0].type) && concepts[0].values.length === 0)) return [];
                    const path = mapping[2].split('.');
                    let properties = context.command.properties;
                    for (const segment of path.slice(0, -1)) {
                        const fields = properties.filter(property => property.name === segment && !property.type.isOptional && !property.type.isCollection);
                        if (fields.length !== 1) return [];
                        const types = typed.operations.types.filter(type => type.name === fields[0].type.name);
                        if (types.length !== 1) return [];
                        properties = types[0].properties.map(property => ({ ...property, isIdentifier: false }));
                    }
                    return properties.filter(property => isSourceStreamName(property.name) && property.type.name === part.type.name && !property.type.isOptional && !property.type.isCollection)
                        .map(property => ({ label: property.name, insertText: property.name, documentation: `${typeReferenceText(property.type)} — command source for authored stream id. ${eventSourceAvailability}` }));
                }
                const mapped = new Set(context.route.streamIdParts.filter(part => part.location.line !== line + 1).map(part => part.property));
                return stream.streamIdParts.filter(part => !mapped.has(part.name) && part.name.startsWith(before.trim()))
                    .map(part => ({ label: part.name, insertText: `${part.name} = ${context.event ? literal(part.type.name) : ''}`, documentation: context.event ? specificationRouteAvailability : eventSourceAvailability }));
            }
            if (/^\s*(?:streamId)?$/.test(before)) return [{ label: 'streamId parts', insertText: `streamId\n${stream.streamIdParts.map((part, index) => `  ${part.name} = ${context.event ? literal(part.type.name) : `\${${index + 1}:source}`}`).join('\n')}`, documentation: context.event ? specificationRouteAvailability : eventSourceAvailability }];
            return [];
        }
    }
    if (context?.event && indent > indentOf(lines[context.event.location.line - 1])) {
        if (context.route && indent > indentOf(lines[context.route.location.line - 1])) {
            const target = analysis.resolve(context.route.eventSource, context.route.stream).stream?.streamId;
            if (!target || context.route.streamId && context.route.streamId.location.line !== line + 1) return [];
            const typed = responseAnalysis(lines, symbols.authoringDocuments ?? symbols.authoringSources?.filter(source => source !== lines.join('\n')) ?? [], symbols.authoringPlacement, symbols.authoringPath, symbols.authoringPlacementResolved);
            const primitive = typed.operations.concepts.find(concept => concept.name === target.name)?.type ?? target.name;
            const literal = primitive === 'Int' ? '0' : primitive === 'Uuid' ? '"00000000-0000-0000-0000-000000000000"' : '"${1:value}"';
            if (/^\s*(?:streamId\s*=\s*)?$/.test(before) || 'streamId'.startsWith(before.trim()))
                return [{ label: 'streamId', insertText: before.includes('=') ? literal : `streamId = ${literal}`, documentation: `Concrete ${typeReferenceText(target)} literal. ${specificationRouteAvailability}` }];
            return [];
        }
        if (routePrefix.test(before) && (!context.event.stream || context.event.stream.location.line === line + 1) && !context.event.noStream) {
            const qualified = before.trim().split(/\s+/)[1] ?? '';
            // Specification payload lines require '=', so imported value types cannot compete
            // with a route here as they do under a command. Physical ownership still must be unique.
            const targets = analysis.declarations.flatMap(source => source.streams.filter(stream => analysis.resolve(source.name, stream.name).state === 'unique')
                .map(stream => ({ name: `${source.name}.${stream.name}`, source, stream })));
            return targets.filter(target => isSourceStreamName(target.source.name) && isSourceStreamName(target.stream.name) && (!qualified.includes('.') || target.name.startsWith(qualified.slice(0, qualified.lastIndexOf('.') + 1))))
                .map(target => ({ label: target.name, insertText: qualified.includes('.') ? target.stream.name : target.name, documentation: `${eventSourceDetails(target.source, target.stream)}\n\n${specificationRouteAvailability}` }));
        }
        if (context.event.stream || context.event.noStream)
            return !before.trim() || 'stream'.startsWith(before.trim()) || 'no stream'.startsWith(before.trim()) ? [] : null;
        const entries = [{ label: 'stream', insertText: 'stream ${1:Source.Stream}', documentation: specificationRouteAvailability },
            ...(context.expectation ? [{ label: 'no stream', insertText: /^\s*no\s+/.test(before) ? 'stream' : 'no stream', documentation: `Assert an unrouted fact. ${specificationRouteAvailability}` }] : [])];
        const matching = entries.filter(entry => entry.label.startsWith(before.trim()));
        return matching.length > 0 ? matching : null;
    }
    if (context?.command && indent > indentOf(lines[context.command.location.line - 1]) &&
        (!context.route || indent <= indentOf(lines[context.route.location.line - 1])) && routePrefix.test(before)) {
        // A property named stream remains legal. Only offer routes whose complete-input
        // candidates have no known value-type competitor; never silently rewrite ambiguity.
        const typed = responseAnalysis(lines, symbols.authoringDocuments ?? symbols.authoringSources?.filter(source => source !== lines.join('\n')) ?? [], symbols.authoringPlacement, symbols.authoringPath);
        const names = new Set([...typed.operations.concepts, ...typed.operations.types].map(type => type.name));
        // targets already exclude competing imports from the authoritative parsed documents.
        // Scanned symbols can retain an import removed from the current unsaved buffer.
        const qualified = before.trim().split(/\s+/)[1] ?? '';
        return analysis.targets.filter(target => isSourceStreamName(target.source.name) && isSourceStreamName(target.stream.name) && (context.production || !names.has(target.name)) && (!qualified.includes('.') || target.name.startsWith(qualified.slice(0, qualified.lastIndexOf('.') + 1))))
            .map(target => ({ label: target.name, insertText: qualified.includes('.') ? target.stream.name : target.name, documentation: eventSourceDetails(target.source, target.stream) }));
    }
    if (context?.route && context.command && indent > indentOf(lines[context.route.location.line - 1]) && keyPrefix.test(before)) {
        const target = analysis.resolve(context.route.eventSource, context.route.stream).stream?.streamId;
        if (!target) return [];
        const typed = responseAnalysis(lines, symbols.authoringDocuments ?? symbols.authoringSources?.filter(source => source !== lines.join('\n')) ?? [], symbols.authoringPlacement, symbols.authoringPath);
        const concepts = typed.operations.concepts.filter(concept => concept.name === target.name);
        const supported = ['String', 'Uuid'].includes(target.name) || concepts.length === 1 && ['String', 'Uuid', 'Int'].includes(concepts[0].type) && concepts[0].values.length === 0;
        if (!supported || target.isOptional || target.isCollection) return [];
        const parts = keyPrefix.exec(before)![1].split('.');
        let properties = context.command.properties;
        for (const part of parts.slice(0, -1)) {
            const matches = properties.filter(property => property.name === part);
            if (matches.length !== 1 || matches[0].type.isOptional || matches[0].type.isCollection) return [];
            const types = typed.operations.types.filter(type => type.name === matches[0].type.name);
            if (types.length !== 1) return [];
            properties = types[0].properties.map(property => ({ ...property, isIdentifier: false }));
        }
        return properties.filter(property => isSourceStreamName(property.name) && property.type.name === target.name && !property.type.isOptional && !property.type.isCollection)
            .map(property => ({ label: property.name, insertText: property.name, documentation: `${typeReferenceText(property.type)} — command source for authored stream id. ${eventSourceAvailability}` }));
    }
    if (context?.source && indent > indentOf(lines[context.source.location.line - 1])) {
        const ownsStream = context.stream && indent > indentOf(lines[context.stream.location.line - 1]);
        const partType = ownsStream && streamIdHeader(lines, line, context.stream!.location.line - 1) !== null && sourceStreamPattern('^\\s*[A-Za-z_]\\w*\\s+[\\w.]*$').test(before);
        if (partType || (ownsStream ? streamTypePrefix : identifierTypePrefix).test(before)) {
            const typed = responseAnalysis(lines, symbols.authoringDocuments ?? [], symbols.authoringPlacement, symbols.authoringPath);
            const streamId = partType || /^\s*streamId\b/.test(before);
            return [...(streamId ? ['String', 'Uuid'] : ['String', 'Uuid', 'Int', 'Decimal', 'Bool', 'Date', 'DateTime', 'Time']), ...typed.operations.concepts.filter(concept => !streamId || ['String', 'Uuid', 'Int'].includes(concept.type) && concept.values.length === 0).map(concept => concept.name)]
                .filter((name, index, names) => isSourceStreamTypeName(name) && names.indexOf(name) === index).map(name => ({ label: name, insertText: name, documentation: eventSourceAvailability }));
        }
        if (/^\s*$/.test(before)) return ownsStream ? [
            ...(chain[0] === 'stream' && context.stream!.directiveLocations?.prefix === undefined ? [streamIdPrefixItem] : []),
            { label: 'streamId', insertText: 'streamId ${1:Type}', documentation: eventSourceAvailability },
            { label: 'streamId parts', insertText: 'streamId\n  ${1:first} ${2:Type}\n  ${3:second} ${4:Type}', documentation: eventSourceAvailability },
            { label: 'description', insertText: 'description "${1:Description}"', documentation: 'Authored description.' }
        ] : [
            { label: 'identifier', insertText: 'identifier ${1:Type}', documentation: eventSourceAvailability },
            { label: 'stream', insertText: 'stream ${1:Name}', documentation: eventSourceAvailability },
            { label: 'description', insertText: 'description "${1:Description}"', documentation: 'Authored description.' }
        ];
    }
    return null;
}
