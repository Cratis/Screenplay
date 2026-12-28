// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { validateInteractionReferences, validateScreenCommandReferences } from './Parsing/InteractionReferenceValidator';
import { RegisteredTriggerShapes, validateReactionTriggers } from './Parsing/ReactionTriggerValidator';
import { validateRedundantImports } from './Parsing/ReferenceNames';
import { validateStorylines } from './Parsing/StorylineValidator';
import { validateUsers } from './Parsing/UserValidator';
import { validateCommandConsistency, validateCommandDeclarations } from './Parsing/CommandConsistencyValidator';
import { validateEventFields, validateEventGenerations } from './Parsing/EventConsistencyValidator';
import { validatePassiveReadModels, validateReadModelDeclarations } from './Parsing/ReadModelDeclarationValidator';
import { validateProjectionCompleteness, validateProjectionVariants } from './Parsing/ProjectionShapeValidator';
import { projectionShapes } from './Parsing/ProjectionShapes';
import { RefusalDeclarations } from './Parsing/RefusalDeclarations';
import { AuthoringProductionResolver } from './Syntax/AuthoringProductionResolver';
import { validateRehearsals } from './Parsing/RehearsalParser';
import { validateRoles } from './Parsing/RoleParser';
import { validateGroups } from './Parsing/GroupParser';
import { validateOutletPresentation } from './Parsing/OutletPresentationValidator';
import { validateTableSearches } from './Parsing/TableSearchValidator';
import { validateScreenDataFilters } from './Parsing/ScreenDataFilters';
import { scopedScreens } from './Parsing/ScopedScreens';
import { validateScreenAdoptions } from './Parsing/ScreenAdoptionValidator';
import { validateDialogTemplateValues } from './Parsing/DialogTemplateValueValidator';
import { validateScreenDialogTargets } from './Parsing/ScreenDialogTargetValidator';
import { ScreenTargetKeys } from './Parsing/ScreenTargetKeys';
import { ReadModelKeyShapes } from './Parsing/ReadModelKeyShapes';
import { validateNavigationTargets } from './Parsing/NavigationTargetValidator';
import { validateScreenBindings } from './Parsing/ScreenBindingValidator';
import { validateScreenLookups } from './Parsing/ScreenLookupValidator';
import { validateScreenTitleBindings } from './Parsing/ScreenTitleBinding';
import { validateTemplateCategories } from './Parsing/TemplateCategoryValidator';
import { validateIdentity } from './Parsing/IdentityValidator';
import { validateProvides } from './Parsing/ProvideValidator';
import { validateAvailability, validateAvailabilityInvocations, validatePerformedQueryAvailability } from './Parsing/AvailabilityValidator';
import { validateDesignSystem } from './Parsing/DesignSystemValidator';
import { validateApplicationHandlers } from './Parsing/CommandHandlerValidator';
import { recordStructuralInteractions } from './Parsing/StructuralInteractionSites';
import { Diagnostic } from './Diagnostics/Diagnostic';
import { validateSpecificationCases } from './Parsing/SpecificationCaseValidator';
import { validateSpecificationConsistency } from './Parsing/SpecificationConsistencyValidator';
import { expandSpecificationExamples, validateSpecificationExampleTypes } from './Parsing/SpecificationCommandExamples';
import { productionDestinationDiagnostics } from './Diagnostics/ProductionDestinationDiagnostics';
import { validateConstraintProperties } from './Parsing/ConstraintPropertyValidator';
import { validateDependencyDeclarations } from './Dependencies/DeclaredDependencyTargets';
import { DeclaredDependencies } from './Dependencies/DeclaredDependencies';
import { documentPlacement, PlayPlacement } from './Files/PlayPlacement';
import { DiscoveredImport, discoverImports as discoverImportsIn } from './Parsing/ImportDiscovery';
import { ContinuationValueUse } from './Parsing/ContinuationValueUse';
import { InputUse } from './Parsing/InputUses';
import { GuardedInteractionBinding, interactionAncestry } from './Parsing/InteractionAlternatives';
import { validateResponses } from './Parsing/ResponseValidator';
import { validatePublicEventUsage } from './Parsing/PublicEventUsageValidator';
import { sourceContext } from './Parsing/SourceOptionsParser';
import { parseExtensionContractDocument } from './Parsing/ExtensionContractParser';
import { ExtensionContract } from './Syntax/ExtensionContract';
import { validateInlineEvents } from './Parsing/InlineEventValidator';
import { validateClockMappings } from './Parsing/ClockMappingValidator';
import { validateOperations } from './Parsing/OperationValidator';
import { validateInvocations } from './Parsing/InvocationValidator';
import { validateLifecycles } from './Parsing/LifecycleValidator';
import { validateInvocationMappings } from './Parsing/InvocationMappingValidator';
import { validateSystemConfiguration } from './Parsing/SystemConfigurationValidator';
import { CommandStreamCandidates } from './Parsing/CommandStreamCandidates';
import { validateEventSources } from './Parsing/EventSourceValidator';
import { validateProjectionTargets } from './Parsing/ProjectionTargetValidator';
import { validateIdentifierCompliance } from './Parsing/IdentifierComplianceValidator';
import { validateEventSubjects } from './Parsing/EventSubjectValidator';
import { validateSecretProjections } from './Parsing/SecretProjectionValidator';
import { validateProjectionTemplates } from './Parsing/ProjectionTemplateValidator';
import { validateReadModelKeys } from './Parsing/ReadModelKeyValidator';
import { validateGraphs } from './Parsing/GraphValidator';
import { validateSinks } from './Parsing/Sinks';
import { validateExternalServices } from './Parsing/Services';
import { validateSlicePlacements } from './Parsing/SlicePlacementValidator';
import { validateReadModelMemberTypes } from './Parsing/ReadModelMemberTypeValidator';
import { validateReactionRefusals } from './Parsing/ReactionRefusalValidator';
import { validateSpecificationRedelivery } from './Parsing/SpecificationRedeliveryValidator';
import { validateGuardedActions } from './Parsing/GuardedActionValidator';
import { validateSpecificationQueryActions } from './Parsing/SpecificationQueryValidator';
import { validatePersonaCallers } from './Parsing/PersonaCallerValidator';
import { validatePurposes } from './Parsing/PurposeValidator';
import { parseApplication } from './Parsing/ScreenplayParser';
import { validateCommandApprovals } from './Parsing/CommandApprovalValidator';
import { validateAgents } from './Parsing/AgentsValidator';
import { validatePlatform } from './Parsing/PlatformValidator';
import { splitLines } from './Parsing/SourceLineSplitter';
import { PropertySyntax } from './Syntax/Declarations';
import { ApplicationSyntax } from './Syntax/Structure';
import { ApplicationSyntaxVisitor } from './Syntax/Visitors';
import { ProjectionSyntax } from './Syntax/Projections';
import { CaptureSyntax } from './Syntax/Captures';
import { SpecificationExampleSyntax, SpecificationSyntax } from './Syntax/Specifications';
import { SyntaxNode } from './Syntax/SyntaxNode';
import { ParserContext } from './Parsing/ParserContext';
import { parseProjection } from './Parsing/ProjectionParser';
import { parseCapture } from './Parsing/CaptureParser';
import { parseSpecification } from './Parsing/SpecificationParser';
import { parseExample } from './Parsing/SpecificationExampleParser';
import { firstWord } from './Parsing/LineText';
import { SourceLine, locationOf } from './Parsing/SourceLine';
import { DiagnosticCodes } from './Diagnostics/DiagnosticCodes';
import { timelineOrderDiagnostics } from './Files/TimelineOrder';
import { validateConceptBases } from './Parsing/ConceptBaseValidator';

// What compiling produced: the syntax tree, and the diagnostics found on the way. A tree is always
// produced, so a document with errors still shows everything that could be read.
export interface CompilationResult<T> {
    readonly value: T;
    readonly diagnostics: readonly Diagnostic[];
    readonly success: boolean;
}

// Parses one .play document - the TypeScript counterpart of the C# ScreenplayCompiler.Parse. The path, when
// given, is carried on every source location so a folder of documents can be merged and still point back
// at the file each node came from. A placement says the document's top level belongs to the module or
// feature an import placed it in: that module and feature are in the tree, marked as placements, holding what
// the document declares at its top level.
export function parse(source: string, path?: string, placement: PlayPlacement = documentPlacement): CompilationResult<ApplicationSyntax> {
    const { value, diagnostics, success } = parseForAuthoring(source, path, placement);
    return { value, diagnostics, success };
}

// Additive authoring view: do not widen TypeRefSyntax or the cross-compiler SyntaxJson projection.
export function parseForAuthoring(source: string, path?: string, placement: PlayPlacement = documentPlacement, validateResponseContracts = true, streamCandidates?: CommandStreamCandidates, languages?: ReadonlySet<string>, registeredTriggers?: RegisteredTriggerShapes): CompilationResult<ApplicationSyntax> & { readonly triggerData: readonly PropertySyntax[]; readonly inputUses: readonly InputUse[]; readonly continuationValues: readonly ContinuationValueUse[]; readonly guardedInteractions: readonly GuardedInteractionBinding[]; readonly interactionBehaviors: ParserContext['interactionBehaviors']; readonly interactionUses: ParserContext['interactionUses'] } {
    const lines = splitLines(source, false, path);
    const context = sourceContext(lines, path, languages);
    context.scope = placement;
    context.interactionAncestors = interactionAncestry(lines);
    context.streamCandidates = streamCandidates ?? CommandStreamCandidates.capture([lines], placement, languages);
    let value = parseApplication(context, lines, placement);
    recordStructuralInteractions(value, context);
    // Folder assembly validates declaration-dependent contracts once against the merged inventory.
    if (validateResponseContracts) value = validateApplicationContracts(value, context, registeredTriggers);
    return {
        value,
        diagnostics: context.diagnostics,
        triggerData: context.triggerData,
        inputUses: context.inputUses,
        continuationValues: context.continuationValues,
        guardedInteractions: context.guardedInteractions,
        interactionBehaviors: context.interactionBehaviors,
        interactionUses: context.interactionUses,
        success: !context.diagnostics.some(diagnostic => diagnostic.severity === 'error'),
    };
}

function validateApplicationContracts(value: ApplicationSyntax, context: ParserContext, registeredTriggers?: RegisteredTriggerShapes): ApplicationSyntax {
    validateConceptBases(value, context);
    validateApplicationHandlers(value, context);
    validateIdentity(value, context);
    validateOutletPresentation(value, context);
    validateTableSearches(value, context);
    validateScreenTitleBindings(value, context);
    validateScreenDataFilters(value, context);
    validateTemplateCategories(value, context);
    validateProvides(value, context);
    validateAvailability(value, context);
    validateRehearsals(value, context);
    validateRoles(value, context);
    validateGroups(value, context);
    validateUsers(value, context);
    validateAvailabilityInvocations(value, context);
    validateDesignSystem(value, context);
    validatePurposes(value, context);
    validateSlicePlacements(value, context);
    validateInlineEvents(value, context);
    validateClockMappings(value, context);
    validateConstraintProperties(value, context);
    validateOperations(value, context);
    validateInvocations(value, context);
    validateInvocationMappings(value, context);
    validateSystemConfiguration(value, context);
    validatePublicEventUsage(value, context);
    validateSpecificationCases(value, context);
    validateSpecificationExampleTypes(value, context, true);
    const effective = expandSpecificationExamples(value);
    const productions = new AuthoringProductionResolver(effective);
    const declarations = new RefusalDeclarations(effective, productions);
    validatePerformedQueryAvailability(declarations.slices, context);
    validateStorylines(value, declarations.slices, context);
    const shapes = projectionShapes(effective, declarations.slices);
    validateReadModelDeclarations(declarations.slices, context);
    validateEventGenerations(declarations.slices, context);
    validateReactionTriggers(value, declarations.slices, context, registeredTriggers);
    validateResponses(effective, context);
    validateEventSources(value, context);
    validateCommandDeclarations(effective, declarations, context);
    validateRedundantImports(value, declarations.slices, context);
    validateCommandConsistency(declarations, shapes, context);
    validateEventFields(declarations, shapes, productions, context);
    validateProjectionCompleteness(declarations, shapes, context);
    validateProjectionVariants(declarations, shapes, context);
    validateProjectionTargets(value, context);
    validateProjectionTemplates(value, context);
    validateIdentifierCompliance(effective, context);
    validateEventSubjects(value, context);
    validateSecretProjections(value, context);
    validateReadModelKeys(effective, declarations, shapes, context);
    validatePassiveReadModels(declarations, context);
    validateLifecycles(effective, context);
    validateReadModelMemberTypes(value, context);
    validateGraphs(value, context);
    validateSinks(value, context);
    validateExternalServices(value, context);
    validateSpecificationConsistency(declarations, shapes, context, true);
    validateSpecificationQueryActions(declarations, context);
    validateReactionRefusals(value, context);
    validateSpecificationRedelivery(value, context);
    const screens = scopedScreens(value, declarations.slices);
    validateScreenCommandReferences(screens, declarations.slices, context);
    validateScreenAdoptions(declarations, screens, context);
    validateGuardedActions(value, context);
    validateInteractionReferences(value, declarations.slices, context);
    const targetKeys = new ScreenTargetKeys(declarations, screens);
    validateScreenDialogTargets(value, targetKeys, screens, context);
    validateDialogTemplateValues(value, context);
    validateNavigationTargets(value, targetKeys, new ReadModelKeyShapes(declarations, shapes), context);
    validateScreenBindings(declarations, shapes, targetKeys, context);
    validateScreenLookups(value, { screens, shapes, targets: targetKeys }, context);
    validatePersonaCallers(value, context);
    validateAgents(value, context, true);
    validatePlatform(value, context, true);
    validateCommandApprovals(value, context, true);
    value = validateDependencyDeclarations(value, context);
    DeclaredDependencies.validate(value, context);
    for (const diagnostic of productionDestinationDiagnostics(value)) context.information(diagnostic.code, diagnostic.message, diagnostic.location);
    for (const diagnostic of timelineOrderDiagnostics(value)) context.information(diagnostic.code, diagnostic.message, diagnostic.location);
    return value;
}

/** Checks public boundaries on programmatically authored or decoded assembled syntax. */
export function publicEventDiagnostics(application: ApplicationSyntax): readonly Diagnostic[] {
    const context = sourceContext([], application.location.path);
    validatePublicEventUsage(application, context);
    return context.diagnostics;
}

// Parses a document and hands its syntax tree to a visitor - the counterpart of the C#
// ScreenplayCompiler.Compile<T>(source, visitor). The visitor runs even when there are errors, over
// everything that could be read.
export function compile<T>(source: string, visitor: ApplicationSyntaxVisitor<T>, path?: string): CompilationResult<T> {
    const parsed = parse(source, path);
    return { value: visitor.visit(parsed.value), diagnostics: parsed.diagnostics, success: parsed.success };
}

// Finds the files a document imports and where in it each import is written - each import with the module
// and feature names around it, outermost first. Diagnostics are not collected; parsing the document reports them.
export function discoverImports(source: string, path?: string, languages?: ReadonlySet<string>): DiscoveredImport[] {
    const lines = splitLines(source, false, path);
    return discoverImportsIn(sourceContext(lines, path, languages));
}

// Additive entry points preserve the caller's registry; none can select numeric mode externally.
export function parseWithLanguages(source: string, languages: ReadonlySet<string>, path?: string, placement: PlayPlacement = documentPlacement): CompilationResult<ApplicationSyntax> {
    const { value, diagnostics, success } = parseForAuthoring(source, path, placement, true, undefined, languages);
    return { value, diagnostics, success };
}

export function parseProjectionSource(source: string, path?: string, languages?: ReadonlySet<string>): CompilationResult<readonly ProjectionSyntax[]> {
    return parseSourceFamily(source, 'projection', parseProjection, path, languages);
}

export function parseCaptureSource(source: string, path?: string, languages?: ReadonlySet<string>): CompilationResult<readonly CaptureSyntax[]> {
    return parseSourceFamily(source, 'capture', parseCapture, path, languages);
}

/** Parses the contract.play of an extension package, the TypeScript counterpart of the C# ExtensionContractParser.Parse. */
export function parseExtensionContract(source: string, path?: string): CompilationResult<ExtensionContract | null> {
    const context = sourceContext(splitLines(source, false, path), path);
    const value = parseExtensionContractDocument(context, path);
    return { value, diagnostics: context.diagnostics, success: value !== null && !context.diagnostics.some(diagnostic => diagnostic.severity === 'error') };
}

export function parseSpecificationSource(source: string, path?: string, languages?: ReadonlySet<string>): CompilationResult<readonly SpecificationSyntax[]> {
    return parseSourceFamily(source, 'specification', parseSpecification, path, languages);
}

function parseSourceFamily<T extends SyntaxNode>(source: string, keyword: string, read: (context: ParserContext, line: SourceLine) => T, path?: string, languages?: ReadonlySet<string>): CompilationResult<readonly T[]> {
    const context = sourceContext(splitLines(source, true, path), path, languages, true);
    const { value, examples } = readSourceFamily(context, keyword, read);
    const isEmptyExactDocument = context.sourceOptions.numericMode === 'exact' && value.length === 0 && context.diagnostics.length === 0;
    if (isEmptyExactDocument) {
        context.error(emptySourceFamilyDiagnosticCode(keyword), `Document must contain at least one ${keyword}`, context.start);
    }
    const roots = keyword === 'specification' && examples.length > 0 ? value.map(node => ({ ...node, examples })) : value;
    if (keyword === 'specification') {
        const application = parseApplication(sourceContext([], path, languages), [], documentPlacement);
        validateSpecificationCases({ ...application, examples }, context, roots as unknown as SpecificationSyntax[]);
    }
    return { value: roots, diagnostics: context.diagnostics, success: !context.diagnostics.some(diagnostic => diagnostic.severity === 'error') };
}

function readSourceFamily<T extends SyntaxNode>(context: ParserContext, keyword: string, read: (context: ParserContext, line: SourceLine) => T): { value: T[]; examples: SpecificationExampleSyntax[] } {
    const value: T[] = [];
    const examples: SpecificationExampleSyntax[] = [];
    for (let line = context.reader.peekSignificant(); line !== undefined; line = context.reader.peekSignificant()) {
        context.reader.takeSignificant();
        if (keyword === 'specification' && firstWord(line.content) === 'example') examples.push(parseExample(context, line));
        else if (line.content.startsWith(keyword)) value.push(read(context, line));
        else {
            context.error(expectedSourceFamilyDiagnosticCode(keyword), `Expected '${keyword}', got '${firstWord(line.content)}'`, locationOf(line));
            context.skipOpaqueBlock(line.indent);
        }
    }
    return { value, examples };
}

function expectedSourceFamilyDiagnosticCode(keyword: string): string {
    switch (keyword) {
        case 'projection': return DiagnosticCodes.ExpectedProjection;
        case 'capture': return DiagnosticCodes.ExpectedCapture;
        default: return DiagnosticCodes.ExpectedSpecification;
    }
}

function emptySourceFamilyDiagnosticCode(keyword: string): string {
    switch (keyword) {
        case 'projection': return DiagnosticCodes.ProjectionDocumentWithoutProjection;
        case 'capture': return DiagnosticCodes.CaptureDocumentWithoutCapture;
        default: return DiagnosticCodes.SpecificationDocumentWithoutSpecification;
    }
}
