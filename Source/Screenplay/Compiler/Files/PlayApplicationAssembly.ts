// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { validateInteractionReferences, validateScreenCommandReferences } from '../Parsing/InteractionReferenceValidator';
import { RegisteredTriggerShapes, validateReactionTriggers } from '../Parsing/ReactionTriggerValidator';
import { validateRedundantImports } from '../Parsing/ReferenceNames';
import { validateStorylines } from '../Parsing/StorylineValidator';
import { validateUsers } from '../Parsing/UserValidator';
import { validateCommandConsistency, validateCommandDeclarations } from '../Parsing/CommandConsistencyValidator';
import { validateEventFields, validateEventGenerations } from '../Parsing/EventConsistencyValidator';
import { validatePassiveReadModels, validateReadModelDeclarations } from '../Parsing/ReadModelDeclarationValidator';
import { validateProjectionCompleteness, validateProjectionVariants } from '../Parsing/ProjectionShapeValidator';
import { projectionShapes } from '../Parsing/ProjectionShapes';
import { RefusalDeclarations } from '../Parsing/RefusalDeclarations';
import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { validateOutletPresentation } from '../Parsing/OutletPresentationValidator';
import { validatePerformedQueryAvailability } from '../Parsing/AvailabilityValidator';
import { validateTemplateCategories } from '../Parsing/TemplateCategoryValidator';
import { Diagnostic } from '../Diagnostics/Diagnostic';
import { validateSpecificationCases } from '../Parsing/SpecificationCaseValidator';
import { validateSpecificationConsistency } from '../Parsing/SpecificationConsistencyValidator';
import { expandSpecificationExamples, validateSpecificationExampleTypes } from '../Parsing/SpecificationCommandExamples';
import { productionDestinationDiagnostics } from '../Diagnostics/ProductionDestinationDiagnostics';
import { validateConstraintProperties } from '../Parsing/ConstraintPropertyValidator';
import { validateDependencyDeclarations } from '../Dependencies/DeclaredDependencyTargets';
import { DeclaredDependencies } from '../Dependencies/DeclaredDependencies';
import { validateInlineEvents } from '../Parsing/InlineEventValidator';
import { validateClockMappings } from '../Parsing/ClockMappingValidator';
import { validateTableSearches } from '../Parsing/TableSearchValidator';
import { validateScreenDataFilters } from '../Parsing/ScreenDataFilters';
import { scopedScreens } from '../Parsing/ScopedScreens';
import { validateScreenAdoptions } from '../Parsing/ScreenAdoptionValidator';
import { validateDialogTemplateValues } from '../Parsing/DialogTemplateValueValidator';
import { validateScreenDialogTargets } from '../Parsing/ScreenDialogTargetValidator';
import { ScreenTargetKeys } from '../Parsing/ScreenTargetKeys';
import { ReadModelKeyShapes } from '../Parsing/ReadModelKeyShapes';
import { validateNavigationTargets } from '../Parsing/NavigationTargetValidator';
import { validateScreenBindings } from '../Parsing/ScreenBindingValidator';
import { validateScreenLookups } from '../Parsing/ScreenLookupValidator';
import { validateScreenTitleBindings } from '../Parsing/ScreenTitleBinding';
import { LineReader } from '../Parsing/LineReader';
import { CommandStreamCandidates } from '../Parsing/CommandStreamCandidates';
import { validateEventSources } from '../Parsing/EventSourceValidator';
import { validateProjectionTargets } from '../Parsing/ProjectionTargetValidator';
import { validateIdentifierCompliance } from '../Parsing/IdentifierComplianceValidator';
import { validateEventSubjects } from '../Parsing/EventSubjectValidator';
import { validateSecretProjections } from '../Parsing/SecretProjectionValidator';
import { validateProjectionTemplates } from '../Parsing/ProjectionTemplateValidator';
import { validateReadModelKeys } from '../Parsing/ReadModelKeyValidator';
import { validateGraphs } from '../Parsing/GraphValidator';
import { resolveSinks, validateSinks } from '../Parsing/Sinks';
import { validateExternalServices } from '../Parsing/Services';
import { validateLifecycles } from '../Parsing/LifecycleValidator';
import { validateReadModelMemberTypes } from '../Parsing/ReadModelMemberTypeValidator';
import { validateReactionRefusals } from '../Parsing/ReactionRefusalValidator';
import { validateSpecificationRedelivery } from '../Parsing/SpecificationRedeliveryValidator';
import { effectiveStructuralInteractions } from '../Parsing/StructuralInteractionSites';
import { validateGuardedActions } from '../Parsing/GuardedActionValidator';
import { validateSpecificationQueryActions } from '../Parsing/SpecificationQueryValidator';
import { validatePersonaCallers } from '../Parsing/PersonaCallerValidator';
import { validatePurposes } from '../Parsing/PurposeValidator';
import { splitLines } from '../Parsing/SourceLineSplitter';
import { ParserContext } from '../Parsing/ParserContext';
import { validateResponses } from '../Parsing/ResponseValidator';
import { validatePublicEventUsage } from '../Parsing/PublicEventUsageValidator';
import { validateOperations } from '../Parsing/OperationValidator';
import { validateInvocationMappings } from '../Parsing/InvocationMappingValidator';
import { CompilationResult, discoverImports, parseForAuthoring } from '../ScreenplayCompiler';
import { ApplicationSyntax } from '../Syntax/Structure';
import { EventSourceSyntax } from '../Syntax/EventSources';
import { EventSourceReadConfidence } from '../Syntax/EventSourceReadConfidence';
import { mergeDocuments } from './PlayFolderMerge';
import { inMemoryDocumentSource, PlacedPlayDocument, PlayDocumentSource } from './PlayDocumentSource';
import { normalizePlayPath } from './PlayGlob';
import { resolveImports } from './PlayImports';
import { recordAuthoredOrder } from './AuthoredOrder';
import { selectOrderingRoot } from './OrderingRoot';
import { timelineOrderDiagnostics } from './TimelineOrder';
import { PlacedDocumentReuse } from './PlacedDocumentReuse';
import { validateConceptBases } from '../Parsing/ConceptBaseValidator';

// One .play document of a folder: its path relative to the folder, and its text.
export interface PlayFileSource {
    readonly path: string;
    readonly source: string;
}

// One application compiled from documents: the documents that make it up, each with where its top level
// belongs, and the merged syntax with every diagnostic - resolving, parsing and merging.
export interface ApplicationCompilation extends CompilationResult<ApplicationSyntax> {
    readonly documents: readonly PlacedPlayDocument[];
}

// Assembles one application from documents - following their imports from the roots, parsing each where it is
// placed, and merging the lot. The port of the C# PlayApplicationAssembly.Compile.
export function assembleApplication(roots: Iterable<string>, source: PlayDocumentSource, languages?: ReadonlySet<string>, presentationRoot?: string | null, registeredTriggers?: RegisteredTriggerShapes): ApplicationCompilation {
    const rootPaths = [...roots];
    const { documents, diagnostics } = resolveImports(rootPaths, source, languages);
    const { result: merged, syntax } = parsePlacedDocumentsWithSyntax(documents, languages, false, undefined, registeredTriggers);
    // Resolution owns its import inventory; share one discovery between the presentation passes.
    const imports = new Map(documents.map(document => [document.path, discoverImports(document.source, document.path, languages)]));
    const orderingRoot = presentationRoot === null ? undefined : selectOrderingRoot(presentationRoot === undefined ? rootPaths : [presentationRoot], documents, languages, imports);
    if (orderingRoot !== undefined) recordAuthoredOrder(merged.value, [orderingRoot], documents, languages, syntax, imports);
    const timeline = orderingRoot === undefined ? [] : timelineOrderDiagnostics(merged.value);
    const all = [...diagnostics, ...merged.diagnostics, ...timeline];
    return { ...merged, documents, diagnostics: all, success: !all.some(diagnostic => diagnostic.severity === 'error') };
}

// Parses documents whose source identities and placements are already known (for example unsaved
// editor buffers), then validates contracts against the merged declaration inventory. Editor callers may
// defer example types whose imports are not in that inventory; resolved types are still checked.
export function parsePlacedDocuments(documents: readonly PlacedPlayDocument[], languages?: ReadonlySet<string>, deferImportedExampleTypes = false, reuse?: PlacedDocumentReuse): CompilationResult<ApplicationSyntax> & {
    readonly physicalEventSources: readonly { source: EventSourceSyntax; placementResolved: boolean }[];
    readonly sourceInventoryComplete: boolean;
    readonly continuationValues: ReturnType<typeof parseForAuthoring>['continuationValues'];
} {
    return parsePlacedDocumentsWithSyntax(documents, languages, deferImportedExampleTypes, reuse).result;
}

function parsePhysicalDocuments(documents: readonly PlacedPlayDocument[], languages?: ReadonlySet<string>, reuse?: PlacedDocumentReuse) {
    const candidates = CommandStreamCandidates.fromCaptured(documents.filter(document => document.isPlacementResolved !== false).map(document => {
        const capture = () => CommandStreamCandidates.captureDocument(splitLines(document.source, false, document.path), document.placement, languages);
        return reuse ? reuse.captured(document, languages, capture) : capture();
    }));
    const fingerprint = reuse ? candidates.fingerprint : '';
    return documents.map(document => {
        const parse = () => parseForAuthoring(document.source, document.path, document.isPlacementResolved === false ? [] : document.placement, false, candidates, languages);
        return reuse ? reuse.parsed(document, fingerprint, languages, parse) : parse();
    });
}

function parsePlacedDocumentsWithSyntax(documents: readonly PlacedPlayDocument[], languages?: ReadonlySet<string>, deferImportedExampleTypes = false, reuse?: PlacedDocumentReuse, registeredTriggers?: RegisteredTriggerShapes) {
    const physical = parsePhysicalDocuments(documents, languages, reuse);
    const physicalEventSources = physical.flatMap((result, index) => (result.value.eventSources ?? []).map(source => ({ source, placementResolved: documents[index].isPlacementResolved !== false })));
    const sourceInventoryComplete = documents.every(document => document.isPlacementResolved !== false) && physical.every(result => !EventSourceReadConfidence.hasUnknownExtent(result.diagnostics));
    const parsed = physical.map((result, index) => documents[index].isPlacementResolved === false ? { ...result, value: { ...result.value, eventSources: [] } } : result);
    const unresolved = mergeDocuments(parsed);
    const context = new ParserContext(new LineReader([]), undefined, languages);
    if (unresolved.value.sourceOptions !== undefined) context.sourceOptions = unresolved.value.sourceOptions;
    // A read model's 'sink <Name>' becomes the directive once the sinks of every file are known.
    const merged = { ...unresolved, value: resolveSinks(unresolved.value, context) };
    context.guardedInteractions.push(...parsed.flatMap(document => document.guardedInteractions));
    context.interactionBehaviors.push(...parsed.flatMap(document => document.interactionBehaviors));
    context.interactionUses.push(...effectiveStructuralInteractions(merged.value).filter(site => 'behavior' in site),
        ...parsed.flatMap(document => document.interactionUses).filter(site => site.ancestors.some(ancestor => ancestor.keyword === 'screen')));
    context.continuationValues.push(...parsed.flatMap(document => document.continuationValues));
    validateConceptBases(merged.value, context);
    validateUsers(merged.value, context);
    validateOutletPresentation(merged.value, context);
    validateTemplateCategories(merged.value, context);
    validateSpecificationCases(merged.value, context);
    validateSpecificationExampleTypes(merged.value, context, deferImportedExampleTypes);
    const effective = expandSpecificationExamples(merged.value);
    const productions = new AuthoringProductionResolver(effective);
    const declarations = new RefusalDeclarations(effective, productions);
    validatePerformedQueryAvailability(declarations.slices, context);
    validateStorylines(merged.value, declarations.slices, context);
    const shapes = projectionShapes(effective, declarations.slices);
    validateReadModelDeclarations(declarations.slices, context);
    validateEventGenerations(declarations.slices, context);
    validateReactionTriggers(merged.value, declarations.slices, context, registeredTriggers);
    validateEventSources(merged.value, context);
    validateOperations(merged.value, context);
    validateInvocationMappings(merged.value, context);
    validatePublicEventUsage(merged.value, context);
    validateInlineEvents(merged.value, context);
    validateClockMappings(merged.value, context);
    validateTableSearches(merged.value, context, true);
    validateScreenTitleBindings(merged.value, context);
    validateScreenDataFilters(merged.value, context);
    validateConstraintProperties(merged.value, context);
    validateResponses(effective, context, parsed.flatMap(document => document.inputUses));
    validateCommandDeclarations(effective, declarations, context);
    validateRedundantImports(merged.value, declarations.slices, context);
    validateCommandConsistency(declarations, shapes, context);
    validateEventFields(declarations, shapes, productions, context);
    validateProjectionCompleteness(declarations, shapes, context);
    validateProjectionVariants(declarations, shapes, context);
    validateProjectionTargets(merged.value, context);
    validateProjectionTemplates(merged.value, context);
    validateIdentifierCompliance(effective, context);
    validateEventSubjects(merged.value, context);
    validateSecretProjections(merged.value, context);
    validateReadModelKeys(effective, declarations, shapes, context);
    validatePassiveReadModels(declarations, context);
    validateLifecycles(effective, context);
    validateReadModelMemberTypes(merged.value, context);
    validateGraphs(merged.value, context);
    validateSinks(merged.value, context);
    validateExternalServices(merged.value, context);
    validateSpecificationConsistency(declarations, shapes, context, deferImportedExampleTypes);
    validateSpecificationQueryActions(declarations, context);
    validateReactionRefusals(merged.value, context);
    validateSpecificationRedelivery(merged.value, context);
    const screens = scopedScreens(merged.value, declarations.slices);
    validateScreenCommandReferences(screens, declarations.slices, context);
    validateScreenAdoptions(declarations, screens, context);
    validateGuardedActions(merged.value, context);
    validateInteractionReferences(merged.value, declarations.slices, context);
    const targetKeys = new ScreenTargetKeys(declarations, screens);
    validateScreenDialogTargets(merged.value, targetKeys, screens, context);
    validateDialogTemplateValues(merged.value, context);
    validateNavigationTargets(merged.value, targetKeys, new ReadModelKeyShapes(declarations, shapes), context);
    validateScreenBindings(declarations, shapes, targetKeys, context);
    validateScreenLookups(merged.value, { screens, shapes, targets: targetKeys }, context);
    validatePersonaCallers(merged.value, context);
    validatePurposes(merged.value, context);
    const value = validateDependencyDeclarations(merged.value, context);
    DeclaredDependencies.validate(value, context);
    for (const diagnostic of productionDestinationDiagnostics(value)) context.information(diagnostic.code, diagnostic.message, diagnostic.location);
    const existing = merged.diagnostics;
    const reported = new Set(existing.map(diagnosticKey));
    const all = [...existing, ...context.diagnostics.filter(diagnostic => !reported.has(diagnosticKey(diagnostic)))];
    return {
        result: { ...merged, value, diagnostics: all, success: !all.some(diagnostic => diagnostic.severity === 'error'), physicalEventSources, sourceInventoryComplete, continuationValues: context.continuationValues },
        syntax: new Map(parsed.map((result, index) => [documents[index].path, result.value])),
    };
}

function diagnosticKey(diagnostic: Diagnostic): string {
    return JSON.stringify([diagnostic.code, diagnostic.location.path, diagnostic.location.line, diagnostic.location.column]);
}

// Compiles documents held in memory, keyed by portable path, as one application. Without roots every
// document is a root, in ordinal order of its path - a folder compiled as one application, where a file an
// import places in a module or feature is placed there. With roots, only those documents and what they import
// make up the application - a single file compiled with its imports followed. The default sort compares
// UTF-16 code units, which is the C# ordinal order.
export function compileApplication(documents: ReadonlyMap<string, string>, roots?: readonly string[], languages?: ReadonlySet<string>, presentationRoot?: string | null, registeredTriggers?: RegisteredTriggerShapes): ApplicationCompilation {
    const normalized = new Map([...documents].map(([path, source]) => [normalizePlayPath(path), source]));
    return assembleApplication(roots ?? [...normalized.keys()].sort(), inMemoryDocumentSource(normalized), languages, presentationRoot, registeredTriggers);
}

// Compiles the documents of a folder as one application - the counterpart of the C# CompileFolder. Every
// document is a root, read in ordinal order of its relative path as the C# compiler reads them, so a merge
// keeps the same first declaration in either language; one an import places in a module or feature is
// placed there.
export function parseFolder(files: readonly PlayFileSource[], languages?: ReadonlySet<string>): ApplicationCompilation {
    return compileApplication(new Map(files.map(file => [file.path, file.source])), undefined, languages);
}

