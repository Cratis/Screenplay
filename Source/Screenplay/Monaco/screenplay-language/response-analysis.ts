// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { AuthoringProductionKind, AuthoringProductionResolver, CommandSyntax, dependencySourcesOf, Diagnostic, EventSourceReadConfidence, FeatureSyntax, OperationSyntax, parseForAuthoring, parsePlacedDocuments, PlacedDocumentCache, PlacedDocumentReuse, PlacedPlayDocument, responseCommandResolver, SpecificationSyntax, toolbarChoiceCommand } from '@cratis/screenplay-compiler';
import { fenceMap, indentOf, withoutComment } from './document-context';
import { ResponseAnalysis } from './ResponseAnalysis';
import { ContinuationResponseField } from './ContinuationResponseField';
import { ExampleAnalysis } from './ExampleAnalysis';
import { exampleAnalysis } from './example-analysis';
import { personaAnalysis } from './persona-analysis';
import { dependencyTargetAnalysis } from './dependency-target-analysis';
import { EventSourceAnalysis } from './EventSourceAnalysis';
import { AuthoredCommandRoute } from './AuthoredCommandRoute';
import { AuthoredReadModelKeys } from './AuthoredReadModelKeys';
import { AuthoringDocument } from './AuthoringDocument';
import { OperationAnalysis, OperationDeclaration, OperationReference } from './OperationAnalysis';
import { SharedAnalysisEngine, sharedAnalysis } from './shared-application-analysis';

// Public editor shapes are structural: packed declarations never expose the private compiler.
export type { AuthoringDocument } from './AuthoringDocument';
export type { AnalysisLocation } from './AnalysisLocation';
export type { AnalysisDiagnostic } from './AnalysisDiagnostic';
export type { AnalysisType } from './AnalysisType';
export type { AnalysisCommand } from './AnalysisCommand';
export type { AnalysisSpecification } from './AnalysisSpecification';
export type { CommandResponseSymbol } from './CommandResponseSymbol';
export type { ResponseFieldSymbol } from './ResponseFieldSymbol';
export type { ResponseSourceSymbol } from './ResponseSourceSymbol';
export type { ResponseAnalysis } from './ResponseAnalysis';

export const responseAvailability = 'Executable as ESM v7. Generated values require fixtures in reference execution; other unadmitted constructs still prevent binding.';

// A bounded revision cache shared by symbols, validation, completion and hover. Index typed nodes
// once, not by reparsing the document for each command or response field.
// Measured (#1136): the oldest entry goes first, so refreshing more open documents than this misses every time -
// a refresh with nothing changed took 13 s for 30 open documents over 160 files and 11 ms for 10.
interface ChoiceCompletionAnalysis {
    choiceNames(kind: 'command' | 'slice' | 'query', reference: string, scope: readonly string[]): readonly string[];
}

const revisionLimit = 64;
const revisions = new Map<string, { sources: readonly (string | AuthoringDocument)[]; analysis: Analysis }>();
const documentCache = new PlacedDocumentCache();
const sourceWordLimit = 512;
const sourceWords = new Map<string, ReadonlySet<string>>();

function wordsIn(source: string): ReadonlySet<string> {
    const cached = sourceWords.get(source);
    if (cached !== undefined) sourceWords.delete(source);
    const words = cached ?? new Set(source.match(/\w+/g) ?? []);
    sourceWords.set(source, words);
    if (sourceWords.size > sourceWordLimit) sourceWords.delete(sourceWords.keys().next().value!);
    return words;
}

function authoringSource(lines: string[], headers: readonly string[]) {
    const fences = fenceMap(lines);
    const roots = lines.flatMap((line, index) => !fences[index] && indentOf(line) === 0 && /^\w/.test(line) && !/^(?:time\s+zone\b|default\s+locale\b|reaction\s+batches\b|command\s+reads\s+(?!\/\/)\S+)/.test(line) ? [line.split(/\s+/)[0]] : []);
    if (roots.includes('module') || !roots.some(root => ['feature', 'slice', 'command', 'event', 'operation', 'reaction', 'specification'].includes(root))) {
        return { source: lines.join('\n'), locations: lines.map((_, index) => ({ line: index + 1, column: 0 })) };
    }
    // Isolated slice/command fragments are a supported editor input. Global declarations stay global.
    const globals: number[] = [];
    const body: number[] = [];
    let global = false;
    lines.forEach((line, index) => {
        if (!fences[index] && indentOf(line) === 0 && /^\w/.test(line)) global = /^(?:concept|type|import|domain|system|eventsource|policy|persona|identity|context|time\s+zone|default\s+locale|reaction\s+batches|command\s+reads(?=\s+(?!\/\/)\S))\b/.test(line);
        (global ? globals : body).push(index);
    });
    const depth = roots.includes('feature') ? 1 : roots.includes('slice') ? 2 : 3;
    const wrappers = headers.slice(0, depth);
    const source = [...globals.map(index => lines[index]), ...wrappers, ...body.map(index => ' '.repeat(depth * 2) + lines[index])].join('\n');
    const locations = [...globals.map(index => ({ line: index + 1, column: 0 })), ...wrappers.map(() => ({ line: 0, column: 0 })), ...body.map(index => ({ line: index + 1, column: depth * 2 }))];
    return { source, locations };
}

type Analysis = ResponseAnalysis & ChoiceCompletionAnalysis & { readonly operations: OperationAnalysis; readonly eventSources: EventSourceAnalysis; readonly readModels: readonly AuthoredReadModelKeys[]; readonly examples: ExampleAnalysis; readonly personas: ReturnType<typeof personaAnalysis>; readonly dependencies: ReturnType<typeof dependencyTargetAnalysis> };

// The application-wide part of the analysis: everything that does not depend on which file is
// being edited. projectAnalysis adds what is per path. The documents are parsed in the given
// order; `collectedPaths` are the files whose commands, specifications and calendar reads are kept.
function parseAuthoringApplication(documents: readonly AuthoringDocument[], collectedPaths: ReadonlySet<string>, capture?: (path: string, value: unknown) => void) {
    // Modules/features merge, but slices are real declarations: equal slice names discard later
    // documents. Share only fresh synthetic module/feature names, with a distinct synthetic slice
    // per fragment. This retains all commands for normal (including ambiguous) scope resolution,
    // without combining source texts or renaming real declarations/explicit placements. Reserve
    // source/placement names once so even a real Editor.Authoring.Fragment cannot collide.
    const names = new Set(documents.flatMap(document => document.placement ?? []));
    const words = documents.map(document => wordsIn(document.source));
    const fresh = (prefix: string): string => {
        let name = prefix;
        for (let suffix = 1; names.has(name) || words.some(source => source.has(name)); suffix++) name = `${prefix}${suffix}`;
        names.add(name);
        return name;
    };
    const module = fresh('EditorAuthoring');
    const feature = fresh('FragmentFeature');
    const syntheticScopes = new Set([module, feature]);
    // Fragment names follow the path order, so they do not depend on which file is current.
    const fragmentOrder = documents.map((_, index) => index).sort((left, right) => documents[left].path < documents[right].path ? -1 : documents[left].path > documents[right].path ? 1 : left - right);
    const fragments: string[] = [];
    fragmentOrder.forEach((index, rank) => { fragments[index] = fresh(`Fragment${rank}`); });
    const preparedDocuments = documents.map((document, index) => {
        const sourceLines = document.source.split('\n');
        const fragment = fragments[index];
        syntheticScopes.add(fragment);
        const prepared = document.placement?.length ? { source: document.source, locations: sourceLines.map((_, line) => ({ line: line + 1, column: 0 })) }
            : authoringSource(sourceLines, [`module ${module}`, `  feature ${feature}`, `    slice StateChange ${fragment}`]);
        return { ...document, ...prepared, placement: document.placement ?? [] };
    });
    const locations = new Map(preparedDocuments.map(document => [document.path, document.locations]));
    const reusable = new Set<PlacedPlayDocument>();
    const reusablePaths = new Set<string>();
    for (const document of preparedDocuments) {
        // Wrapped fragments are remapped in place; use the same path mapping as the walk.
        if (locations.get(document.path) === document.locations && document.locations.every((location, index) => location.line === index + 1 && location.column === 0)) {
            reusable.add(document);
            reusablePaths.add(document.path);
        }
    }
    const reuse: PlacedDocumentReuse = {
        captured: (...args) => documentCache.captured(...args),
        parsed: (document, fingerprint, languages, parse) => {
            const result = reusable.has(document) ? documentCache.parsed(document, fingerprint, languages, parse) : parse();
            capture?.(document.path, result.value);
            return result;
        },
    };
    // Editor context can omit imported declarations. Defer only those missing types; imports whose
    // targets are present in the merged inventory still receive declaration-dependent validation.
    const parsed = parsePlacedDocuments(preparedDocuments, undefined, true, reuse);
    const collected = new Map([...collectedPaths].map(path => [path, { commands: new Map<number, CommandSyntax>(), specifications: new Map<number, SpecificationSyntax>(), calendarReads: new Map<number, string | null>() }]));
    const visited = new WeakSet<object>();
    const remap = (node: Record<string, unknown>, path: string, line: number, column: number): void => {
        const original = locations.get(path)?.[line - 1];
        if (!original) return;
        const mappedColumn = Math.max(1, column - original.column);
        if (line === original.line && column === mappedColumn) return;
        // Don't leave a remapped location in a parse available to later analyses.
        if (reusablePaths.delete(path)) documentCache.forget(path);
        if (line !== original.line) node.line = original.line;
        if (column !== mappedColumn) node.column = mappedColumn;
    };
    const walk = (value: unknown): void => {
        if (value === null || typeof value !== 'object' || visited.has(value)) return;
        visited.add(value);
        if (Array.isArray(value)) { value.forEach(walk); return; }
        const node = value as Record<string, unknown>;
        // Source locations also occur as standalone members (usesLocation, targetLocation).
        // Mutate each original identity once: shared locations must not be shifted twice.
        if (typeof node.path === 'string' && typeof node.line === 'number' && typeof node.column === 'number') {
            remap(node, node.path, node.line, node.column);
            return;
        }
        const location = node.location as { path?: string; line: number } | undefined;
        // Modules and features can combine declarations from different files, but a slice is
        // kept whole. Only descend into other slices when their source locations need remapping.
        if (node.kind === 'SliceSyntax' && location?.path !== undefined && !collectedPaths.has(location.path) && reusablePaths.has(location.path)) return;
        for (const child of Object.values(node)) walk(child);
        const own = location?.path === undefined ? undefined : collected.get(location.path);
        if (own === undefined || location === undefined) return;
        if (node.kind === 'CommandSyntax') own.commands.set(location.line - 1, value as CommandSyntax);
        if (node.kind === 'SpecificationSyntax') own.specifications.set(location.line - 1, value as SpecificationSyntax);
        if (node.kind === 'CommandCalendarSyntax') own.calendarReads.set(location.line - 1, typeof node.contextMember === 'string' ? node.contextMember : null);
    };
    walk(parsed.value);
    walk(parsed.physicalEventSources);
    walk(parsed.continuationValues);
    // Fragment wrappers must not turn an unread original root into confidence evidence.
    // Retain the parser's unknown-owner diagnostic at its original physical root location.
    for (const diagnostic of parsed.diagnostics) walk(diagnostic.location);
    const unknownFragmentExtent = parsed.diagnostics.some(diagnostic => {
        if (!['PLAY0022', 'PLAY0024', 'PLAY0029'].includes(diagnostic.code)) return false;
        const document = preparedDocuments.find(document => document.path === diagnostic.location.path);
        const original = documents.find(document => document.path === diagnostic.location.path)?.source.split('\n')[diagnostic.location.line - 1];
        return document?.locations.some(location => location.line === 0) && original !== undefined && indentOf(original) === 0;
    });
    const productions = new AuthoringProductionResolver(parsed.value);
    for (const { slice } of productions.slices) for (const reducer of dependencySourcesOf(slice).reducers ?? []) walk(reducer);
    const declarations: OperationDeclaration[] = productions.declarations.filter(declaration => declaration.kind === AuthoringProductionKind.Operation)
        .map(declaration => ({ ...declaration.node as OperationSyntax, scope: declaration.scope.filter(segment => !syntheticScopes.has(segment)) }));
    const declarationScopes = new Map(productions.declarations.map(declaration => [declaration.node.location, declaration.scope]));
    const declarationsByLocation = new Map(declarations.map(declaration => [declaration.location, declaration]));
    const sourceDeclarations = parsed.physicalEventSources.map(entry => entry.source);
    const sourceCatalog = new EventSourceReadConfidence(parsed.physicalEventSources, parsed.sourceInventoryComplete && !unknownFragmentExtent);
    const resolutions = new Map<string, ReturnType<EventSourceReadConfidence['resolve']>>();
    const resolve = (source: string, stream?: string) => {
        const key = JSON.stringify([source, stream]);
        let result = resolutions.get(key);
        if (!result) { result = sourceCatalog.resolve(source, stream); resolutions.set(key, result); }
        return { ...result, source: result.state === 'unique' ? result.sources[0] : undefined, stream: result.state === 'unique' ? result.streams[0] : undefined };
    };
    const importedTypeReferences = new Set(parsed.value.imports.map(imported => imported.qualifiedName));
    const targets = sourceDeclarations.flatMap(source => {
        return source.streams.filter(stream => resolve(source.name, stream.name).state === 'unique' && !importedTypeReferences.has(`${source.name}.${stream.name}`)).map(stream => ({ name: `${source.name}.${stream.name}`, source, stream }));
    });
    const commandSlices = new Map(productions.slices.flatMap(({ slice }) => slice.commands.map(command => [command, slice] as const)));
    const resolveCommand = responseCommandResolver(productions.slices.flatMap(({ slice, scope }) => slice.commands.map(command => ({ command, scope }))), parsed.value.imports);
    const identityDetails = (parsed.value.identity?.details ?? []).map(detail => ({ name: detail.name, type: `${detail.type.name}${detail.type.isCollection ? '[]' : ''}${detail.type.isOptional ? ' optional' : ''}`, line: detail.location.line - 1, ...(detail.source.kind === 'QueryIdentitySourceSyntax' ? { rowType: detail.type.name.split('.').pop()!, query: detail.source.query.split('.').pop()! } : {}) }));
    const calendarMembers = ['timeZone', ...(parsed.value.context?.members.map(member => member.name) ?? [])];
    const readModels = productions.slices.flatMap(({ slice, scope }) => (slice.readModels ?? []).map(model => ({ model, queries: slice.queries.filter(query => query.returnType.name.split('.').pop() === model.name).map(query => query.name), scope: scope.filter(segment => !syntheticScopes.has(segment)) })));
    const choiceNames: ChoiceCompletionAnalysis['choiceNames'] = (kind, reference, scope) => {
        if (kind !== 'query') {
            const command = kind === 'command' ? resolveCommand(reference, scope) : toolbarChoiceCommand(productions.slices, reference);
            return command?.properties.filter(property => !property.isGenerated).map(property => property.name) ?? [];
        }
        const queries = productions.slices.flatMap(({ slice, scope }) => slice.queries.map(node => ({ scope, node })));
        const matches = choiceDeclarations(queries, entry => entry.node.name, reference, scope);
        const query = matches.length === 1 ? matches[0] : undefined;
        if (!query?.node.returnType.isCollection) return [];
        const models = choiceDeclarations(readModels, entry => entry.model.name, query.node.returnType.name, query.scope, false);
        return models.length === 1 ? models[0].model.properties.map(property => property.name) : [];
    };
    return { documents, preparedDocuments, parsed, productions, syntheticScopes, collected, walk, declarations, declarationScopes, declarationsByLocation, sourceDeclarations, resolve, targets, commandSlices, resolveCommand, identityDetails, calendarMembers, readModels, choiceNames };
}

type SharedParse = ReturnType<typeof parseAuthoringApplication>;

function projectAnalysis(shared: SharedParse, path: string): Analysis {
    const { documents, preparedDocuments, parsed, productions, syntheticScopes, walk, declarations, declarationScopes, declarationsByLocation, sourceDeclarations, resolve, targets, commandSlices, resolveCommand, identityDetails, calendarMembers, readModels, choiceNames } = shared;
    const { commands, specifications, calendarReads } = shared.collected.get(path)!;
    const prepared = preparedDocuments[documents.findIndex(document => document.path === path)];
    const lines = documents.find(document => document.path === path)!.source.split('\n');
    const diagnostics: Diagnostic[] = parsed.diagnostics.filter(diagnostic => diagnostic.location.path === path && diagnostic.location.line > 0);
    const operationProductionLines = new Set(productions.slices.flatMap(({ slice }) => [...slice.commands.flatMap(command => command.produces), ...slice.reactions.flatMap(reaction => reaction.triggers).flatMap(trigger => trigger.produces)]
        .filter(production => production.location.path === path && !productions.isEventProduction(production, slice))
        .map(production => production.location.line - 1)));
    // Rejected inline operation declarations have no syntax node, but the core parser still owns
    // the command-only kind fact. Retain it rather than suggesting an event declaration repair.
    for (const diagnostic of diagnostics) if (diagnostic.code === 'PLAY0499') operationProductionLines.add(diagnostic.location.line - 1);
    const contexts = new Map<number, { scope: readonly string[]; commandLine?: number; operation?: OperationDeclaration; production?: OperationReference }>();
    // Index source ownership once per revision. Typed headers, not keyword-shaped properties,
    // define the ranges; greater-indented legacy properties remain leaves.
    const fences = fenceMap(lines);
    const range = (start: number): number[] => {
        const result: number[] = [];
        const indent = indentOf(lines[start]);
        for (let line = start; line < lines.length; line++) {
            if (line > start && !fences[line] && withoutComment(lines[line]).trim() && indentOf(lines[line]) <= indent) break;
            result.push(line);
        }
        return result;
    };
    for (const { slice, scope } of productions.slices) {
        if (slice.location.path === path && slice.location.line > 0) for (const line of range(slice.location.line - 1)) contexts.set(line, { scope });
        for (const specification of slice.specifications.filter(specification => specification.location.path === path && specification.location.line > 0)) {
            for (const line of range(specification.location.line - 1)) contexts.set(line, { scope });
        }
        for (const command of slice.commands.filter(command => command.location.path === path && command.location.line > 0)) {
            for (const line of range(command.location.line - 1)) contexts.set(line, { scope, commandLine: command.location.line - 1 });
        }
    }
    for (const operation of declarations.filter(operation => operation.location.path === path)) {
        const scope = declarationScopes.get(operation.location)!;
        for (const line of range(operation.location.line - 1)) contexts.set(line, { ...contexts.get(line), scope, operation });
    }
    const referenceLocation = (location: { path?: string; line: number; column: number }, name: string) => {
        const source = withoutComment(lines[location.line - 1] ?? '');
        const prefix = source.slice(location.column - 1).match(/^(?:given\s+operation|then\s+(?:operation|compensated))\s+/)?.[0];
        return prefix && source.slice(location.column - 1 + prefix.length, location.column - 1 + prefix.length + name.length) === name
            ? { ...location, column: location.column + prefix.length } : location;
    };
    const references: OperationReference[] = [];
    for (const { slice } of productions.slices) {
        for (const command of slice.commands) for (const production of command.produces) {
            if (production.location.path !== path) continue;
            const resolved = productions.resolve(production.event, slice);
            const declaration = resolved.declaration ? declarationsByLocation.get(resolved.declaration.node.location) ?? null : null;
            const reference = { name: production.event, location: production.location, targetLocation: production.targetLocation ?? production.location, kind: resolved.kind, declaration, mappings: production.mappings };
            references.push(reference);
            if (resolved.kind === AuthoringProductionKind.Operation) {
                for (const line of range(production.location.line - 1)) {
                    const context = contexts.get(line);
                    if (context) contexts.set(line, { ...context, production: reference });
                }
            }
        }
        for (const specification of slice.specifications) {
            for (const step of [...specification.givenOperationFailures ?? [], ...specification.thenOperations ?? [], ...specification.thenCompensated ?? []]) {
                if (step.location.path !== path) continue;
                const resolved = productions.resolve(step.operation, slice);
                references.push({ name: step.operation, location: step.location, targetLocation: referenceLocation(step.location, step.operation), kind: resolved.kind,
                    declaration: resolved.declaration ? declarationsByLocation.get(resolved.declaration.node.location) ?? null : null,
                    mappings: [] });
            }
        }
    }
    const operations: OperationAnalysis = { declarations, systems: parsed.value.systems ?? [], references, contexts, types: parsed.value.types, concepts: parsed.value.concepts,
        targets: scope => {
            const slice = productions.slices.find(entry => entry.scope.length === scope.length && entry.scope.every((part, index) => part === scope[index]))?.slice;
            if (!slice) return [];
            return declarations.flatMap(declaration => {
                const name = productions.resolve(declaration.name, slice).declaration?.node.location === declaration.location
                    ? declaration.name : [...declaration.scope, declaration.name].join('.');
                return productions.resolve(name, slice).kind === AuthoringProductionKind.Operation &&
                    productions.resolve(name, slice).declaration?.node.location === declaration.location ? [{ name, declaration }] : [];
            });
        }
    };
    const sourceContexts = new Map<number, EventSourceAnalysis['contexts'] extends ReadonlyMap<number, infer Context> ? Context : never>();
    const routes: AuthoredCommandRoute[] = [];
    for (const command of commands.values()) {
        for (const line of range(command.location.line - 1)) sourceContexts.set(line, { command });
        for (const member of [...command.produces, ...command.validations, ...(command.handler ? [command.handler] : [])])
            for (const line of range(member.location.line - 1)) sourceContexts.delete(line);
        // Retained ambiguity candidates are not selected authored routes.
        if (command.stream) {
            routes.push(command.stream);
            for (const line of range(command.stream.location.line - 1)) sourceContexts.set(line, { command, route: command.stream });
        }
    }
    for (const command of commands.values()) {
        const slice = commandSlices.get(command);
        if (!slice) continue;
        for (const production of command.produces) {
            if (!productions.isEventProduction(production, slice)) continue;
            for (const line of range(production.location.line - 1)) sourceContexts.set(line, { command, production: true });
            if (production.stream) {
                routes.push(production.stream);
                for (const line of range(production.stream.location.line - 1)) sourceContexts.set(line, { command, production: true, route: production.stream });
            }
        }
    }
    for (const { slice } of productions.slices) {
        for (const observer of [...slice.reactions, ...dependencySourcesOf(slice).reducers ?? []].filter(observer => observer.location.path === path && observer.location.line > 0)) {
            for (const line of range(observer.location.line - 1)) sourceContexts.set(line, { observer });
        }
    }
    const examples = exampleAnalysis(parsed.value, path, lines, range, syntheticScopes, parsed.diagnostics);
    const routeOwners = [
        ...[...specifications.values()].flatMap(specification => [
            ...specification.given.map(event => ({ event, expectation: false })),
            ...(specification.whenAppended ? [{ event: specification.whenAppended, expectation: false }] : []),
            ...specification.thenEvents.map(event => ({ event, expectation: true })),
            ...(specification.whenRedelivered ? [{ event: specification.whenRedelivered, expectation: true }] : [])
        ]),
        ...(examples.eventExamples ?? []).map(event => ({ event, expectation: true }))
    ];
    for (const context of routeOwners) {
        const event = context.event;
        for (const line of range(event.location.line - 1)) sourceContexts.set(line, context);
        if (event.stream) {
            routes.push(event.stream);
            for (const line of range(event.stream.location.line - 1)) sourceContexts.set(line, { ...context, route: event.stream });
        }
    }
    for (const source of sourceDeclarations.filter(source => source.location.path === path)) {
        for (const line of range(source.location.line - 1)) sourceContexts.set(line, { source });
        for (const stream of source.streams) for (const line of range(stream.location.line - 1)) sourceContexts.set(line, { source, stream });
    }
    const ambiguousCandidates = [...commands.values()].flatMap(command => command.streamCandidates ?? []).filter(candidate => candidate.propertyCandidate !== null);
    const eventSources: EventSourceAnalysis = { declarations: sourceDeclarations, routes, ambiguousCandidates, contexts: sourceContexts, targets, resolve };
    let dependencyAnalysis: ReturnType<typeof dependencyTargetAnalysis> | undefined;
    const dependencies: ReturnType<typeof dependencyTargetAnalysis> = {
        completions(line, qualifier, placement) {
            if (dependencyAnalysis === undefined) {
                // Merging restated headers retains the first header's location. Index physical typed
                // headers only when needed, so later fragments still own their incomplete lines.
                const localDependencies = parseForAuthoring(prepared.source, path, prepared.placement, false).value;
                const remapDependencyHeaders = (node: typeof localDependencies.modules[number] | FeatureSyntax): void => {
                    walk(node.location);
                    node.features.forEach(remapDependencyHeaders);
                };
                localDependencies.modules.forEach(remapDependencyHeaders);
                dependencyAnalysis = dependencyTargetAnalysis(parsed.value, localDependencies, path, range, syntheticScopes);
            }
            return dependencyAnalysis.completions(line, qualifier, placement);
        },
    };
    const continuationResponses = new Map<number, readonly ContinuationResponseField[]>();
    for (const use of parsed.continuationValues.filter(use => use.location.path === path)) {
        const fields = new Map<string, ContinuationResponseField>();
        for (const name of [...use.success].reverse().filter(name => !use.parameters.includes(name))) {
            const command = resolveCommand(name, use.scope);
            if (!command?.response) continue;
            const properties = new Map(command.properties.map(property => [property.name, property.type]));
            const response = command.response;
            const returned = response.kind === 'ScalarCommandResponseSyntax' ? [{ name: response.source.property, source: response.source, type: null }] : response.fields;
            for (const field of returned) {
                const type = field.type ?? properties.get(field.source.property);
                if (type && !use.locals.includes(field.name) && !fields.has(field.name)) fields.set(field.name, { name: field.name, type, command: command.name });
            }
        }
        continuationResponses.set(use.location.line - 1, [...fields.values()]);
    }
    const calendarContext = { members: calendarMembers, reads: calendarReads };
    const identityRowMembers = readModels.flatMap(({ model, queries }) => model.properties.filter(property => !property.type.isCollection)
        .map(property => ({ rowType: model.name, queries, name: property.name, type: property.type.name, isOptional: property.type.isOptional })));
    return { identityDetails, identityRowMembers, calendarContext, continuationResponses, commands, specifications, diagnostics, operationProductionLines, operations, eventSources, readModels, choiceNames, examples, personas: personaAnalysis(parsed.value, lines), dependencies };
}

function analyze(lines: string[], otherSources: readonly (string | AuthoringDocument)[], placement?: readonly string[], path = 'current.play', isPlacementResolved = true): Analysis {
    const others = otherSources.map((document, index) => typeof document === 'string' ? { path: `other-${index}.play`, source: document } : document).filter(document => document.path !== path);
    // Put the buffer after its supplied context so duplicate real declarations are reported at
    // the current source, not silently dropped from its source-local diagnostic view.
    return projectAnalysis(parseAuthoringApplication([...others, { path, source: lines.join('\n'), placement, isPlacementResolved }], new Set([path])), path);
}

// One parse per registered application revision serves every file that cannot change its own result.
const sharedEngine: SharedAnalysisEngine<SharedParse, Analysis> = {
    parse: (documents, capture) => parseAuthoringApplication(documents, new Set(documents.map(document => document.path)), capture),
    project: projectAnalysis,
};

function choiceDeclarations<T extends { scope: readonly string[] }>(declarations: readonly T[], nameOf: (entry: T) => string, name: string, scope: readonly string[], uniqueLocal = true) {
    const matches = declarations.filter(entry => nameOf(entry) === name || `${entry.scope.join('.')}.${nameOf(entry)}` === name);
    const owner = scope.join('.');
    const local = matches.filter(entry => entry.scope.join('.') === owner);
    return (uniqueLocal ? local.length === 1 : local.length > 0) ? local : matches;
}

// The VS Code workspace filters a fresh document array per request, and legacy Monaco sources can
// also be freshly filtered. Mix lengths and a few characters without reading every source in full.
function sourceFingerprint(sources: readonly (string | AuthoringDocument)[]): number {
    let hash = sources.length;
    for (const document of sources) {
        if (document === undefined) continue;
        const source = typeof document === 'string' ? document : document.source;
        hash = Math.imul(hash ^ source.length ^ source.charCodeAt(0), 16777619);
        hash = Math.imul(hash ^ source.charCodeAt(source.length >>> 1) ^ source.charCodeAt(source.length - 1), 16777619);
    }
    return hash;
}

function sameSources(previous: readonly (string | AuthoringDocument)[], current: readonly (string | AuthoringDocument)[]): boolean {
    for (let index = 0; index < previous.length; index++) {
        const before = previous[index];
        const after = current[index];
        if (before === after) continue;
        if (typeof before !== 'object' || typeof after !== 'object') return false;
        if (before.path !== after.path || before.source !== after.source || before.isPlacementResolved !== after.isPlacementResolved ||
            before.placement?.length !== after.placement?.length ||
            before.placement?.some((part, index) => part !== after.placement?.[index])) return false;
    }
    return true;
}

export function responseAnalysis(lines: string[], otherSources: readonly (string | AuthoringDocument)[] = [], placement?: readonly string[], path = 'current.play', isPlacementResolved = true): Analysis {
    const shared = sharedAnalysis(sharedEngine, lines, otherSources, placement, path, isPlacementResolved);
    if (shared !== undefined) return shared;
    const key = JSON.stringify([lines, placement, path, isPlacementResolved, otherSources.length, sourceFingerprint(otherSources)]);
    const revision = revisions.get(key);
    // Check the exact values against a snapshot: a sampled fingerprint can collide, and the caller
    // can update an array, document or placement in place without changing its identity.
    if (revision && sameSources(revision.sources, otherSources)) return revision.analysis;
    const sources = otherSources.map(document => typeof document === 'string' ? document : { ...document, placement: document.placement?.slice() });
    const analysis = analyze(lines.slice(), sources, placement?.slice(), path, isPlacementResolved);
    if (revisions.size >= revisionLimit && !revisions.has(key)) revisions.delete(revisions.keys().next().value!);
    revisions.set(key, { sources, analysis });
    return analysis;
}
