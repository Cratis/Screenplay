// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { ApplicationCompilation, compileApplication, Diagnostic, DiagnosticCodes, normalizePlayPath, PlayFileSource, PlayPlacement } from '@cratis/screenplay-compiler';
import { eventModelPresentationRoot } from '@cratis/screenplay-event-models';
import { analyzeOperations, DeclarationHeader, declarationHeaders, DocumentSymbols, importablePaths, mergeSymbols, shareAuthoringApplication } from '@cratis/screenplay-language';
import { ScanSymbols, scanText } from './SymbolStore';

// What the compiler says about a file of the application that the editor's own checks cannot: whether its
// imports resolve, and whether it holds what the module or feature it is placed in can. An import with the
// wrong shape is left out - the editor reports that itself, as it is typed.
const surfacedCodes = new Set<string>([
    DiagnosticCodes.UnknownActionCommand,
    DiagnosticCodes.UnknownActionScreen,
    DiagnosticCodes.UnknownActionQuery,
    DiagnosticCodes.UnknownActionDialogTemplate,
    DiagnosticCodes.UnknownActionTrigger,
    DiagnosticCodes.UnknownInteractionEvent,
    DiagnosticCodes.UnknownUsedBehavior,
    DiagnosticCodes.UnknownBehaviorArgument,
    DiagnosticCodes.MissingBehaviorArgument,
    DiagnosticCodes.UnreachableInteractionContinuation,
    DiagnosticCodes.UnknownCommand,
    DiagnosticCodes.InvalidTriggerDeclaration,
    DiagnosticCodes.DuplicateTrigger,
    DiagnosticCodes.UnknownTrigger,
    DiagnosticCodes.UnknownTriggerData,
    DiagnosticCodes.DuplicateReactionCondition,
    DiagnosticCodes.RedundantImport,
    DiagnosticCodes.ApplicationTriggerCollidesWithInteractionKind,
    DiagnosticCodes.UnknownReactionReadsKey,
    DiagnosticCodes.ClockTriggerReadsKey,
    DiagnosticCodes.AmbiguousReactionReadsValue,
    DiagnosticCodes.ClockTriggerValue,
    DiagnosticCodes.DuplicateUser,
    DiagnosticCodes.UnknownUserPersona,
    DiagnosticCodes.DuplicateStoryline,
    DiagnosticCodes.UnknownStorylineElement,
    DiagnosticCodes.InvalidActionSubjectClause,
    DiagnosticCodes.InferredActionSubject,
    DiagnosticCodes.ChangedActionSubject,
    DiagnosticCodes.AmbiguousActionInputBinding,
    DiagnosticCodes.UnsupportedActionSubjectContext,
    DiagnosticCodes.InvalidEventDeclaration,
    DiagnosticCodes.InvalidImportDeclaration,
    DiagnosticCodes.InvalidSliceDeclaration,
    DiagnosticCodes.CommandProducesPublicEvent,
    DiagnosticCodes.PublicEventRequiresOutboundTranslation,
    DiagnosticCodes.OutboundPublicEventCount,
    DiagnosticCodes.ForeignPublicEventConsumer,
    DiagnosticCodes.OutboundTranslationInput,
    DiagnosticCodes.InboundTranslationOutput,
    DiagnosticCodes.ForeignPublicEventProduced,
    DiagnosticCodes.PublicTranslationRequiresDirection,
    DiagnosticCodes.TranslationConstructDirection,
    DiagnosticCodes.InboundTranslationInput,
    DiagnosticCodes.OutboundTranslationOutput,
    DiagnosticCodes.EventTargetOutsideOutboundTranslation,
    DiagnosticCodes.EventsSourceOutsideInboundTranslation,
    DiagnosticCodes.InvalidCaptureEventsSource,
    DiagnosticCodes.CaptureEventsFromSeveralOrigins,
    DiagnosticCodes.CaptureEventsKeyNotRequired,
    DiagnosticCodes.CaptureEventsRecordFixture,
    DiagnosticCodes.DirectionlessTranslationReactsToOwnCapture,
    DiagnosticCodes.InvalidAbsentReadModelStep,
    DiagnosticCodes.UnknownConstraintProperty,
    DiagnosticCodes.OmittedProductionDestination,
    DiagnosticCodes.InvalidSpecificationExample,
    DiagnosticCodes.InvalidBehaviorDeclaration,
    DiagnosticCodes.DuplicateBehavior,
    DiagnosticCodes.UnknownBehaviorDirective,
    DiagnosticCodes.InvalidBehaviorParameter,
    DiagnosticCodes.DuplicateBehaviorParameter,
    DiagnosticCodes.InvalidBehaviorOrder,
    DiagnosticCodes.BehaviorWithoutBindings,
    DiagnosticCodes.InteractionBindingWithoutActions,
    DiagnosticCodes.RepeatedInteractionCondition,
    DiagnosticCodes.UnknownInteractionAction,
    DiagnosticCodes.InvalidExecuteAction,
    DiagnosticCodes.InvalidNavigateAction,
    DiagnosticCodes.InvalidOpenDialogAction,
    DiagnosticCodes.InvalidRefreshAction,
    DiagnosticCodes.InvalidSetAction,
    DiagnosticCodes.InvalidNotifyAction,
    DiagnosticCodes.InvalidConfirmAction,
    DiagnosticCodes.InvalidRaiseAction,
    DiagnosticCodes.ResultContinuationOnNonDialogAction,
    DiagnosticCodes.InvalidBehaviorArgument,
    DiagnosticCodes.IntervalBelowFloor,
    DiagnosticCodes.DuplicateSpecificationAssignment,
    DiagnosticCodes.InvalidActionAlternative,
    DiagnosticCodes.DuplicateShape,
    DiagnosticCodes.DuplicateScreen,
    DiagnosticCodes.DuplicateScreenNeed,
    DiagnosticCodes.DuplicateScreenAdoption,
    DiagnosticCodes.UnprovidedScreenNeed,
    DiagnosticCodes.UnknownScreenNeed,
    DiagnosticCodes.ProvisionOverridesScreenSource,
    DiagnosticCodes.DuplicateScreenProvision,
    DiagnosticCodes.ScreenNeedCardinalityMismatch,
    DiagnosticCodes.ProvisionFieldMissing,
    DiagnosticCodes.ProvisionFieldTypeMismatch,
    DiagnosticCodes.UnknownProvisionParameter,
    DiagnosticCodes.UnknownProvisionMapping,
    DiagnosticCodes.DesignOnlyScreen,
    DiagnosticCodes.UnknownDialogScreen,
    DiagnosticCodes.DialogScreenNotFitted,
    DiagnosticCodes.UnknownDialogScreenParameter,
    DiagnosticCodes.MissingDialogScreenParameter,
    DiagnosticCodes.DialogTemplateParameterNotExported,
    DiagnosticCodes.DuplicateForm,
    DiagnosticCodes.DoubtfulReadModelIdentifier,
    DiagnosticCodes.GuardedActionWithoutAlternatives,
    DiagnosticCodes.MisplacedActionOtherwise,
    DiagnosticCodes.UnsupportedActionConditionOperand,
    DiagnosticCodes.InvalidRefusalBranch,
    DiagnosticCodes.InvalidRefusalBranchBody,
    DiagnosticCodes.UnreachableRefusalBranch,
    DiagnosticCodes.InvalidRefusalValue,
    DiagnosticCodes.UnknownRefusalConstraint,
    DiagnosticCodes.UnknownRedeliveryReaction,
    DiagnosticCodes.UnmatchedRedeliveredOccurrence,
    DiagnosticCodes.InvalidNoEventsExpectation,
    DiagnosticCodes.MismatchedSpecificationQueryResult,
    DiagnosticCodes.UnknownSpecificationQueryArgument,
    DiagnosticCodes.UnknownActionSubjectField,
    DiagnosticCodes.UnresolvedActionSubject,
    DiagnosticCodes.UnreachableActionAlternative,
    DiagnosticCodes.UnknownActionArgumentProperty,
    DiagnosticCodes.InvalidConcurrencyDeclaration,
    DiagnosticCodes.DuplicateConcurrencyBlock,
    DiagnosticCodes.UnknownConcurrencyDimension,
    DiagnosticCodes.InvalidConcurrencyDimension,
    DiagnosticCodes.DuplicateConcurrencyDimension,
    DiagnosticCodes.UnknownValidationRule,
    DiagnosticCodes.EmptyConcurrency,
    DiagnosticCodes.InvalidReadsDeclaration,
    DiagnosticCodes.UnknownReadModel,
    DiagnosticCodes.UnknownReadsKey,
    DiagnosticCodes.InvalidRequirement,
    DiagnosticCodes.UnknownRequirementDirective,
    DiagnosticCodes.UnknownValidationTarget,
    DiagnosticCodes.IncompatibleReadsKey,
    DiagnosticCodes.InvalidRequirementSeverity,
    DiagnosticCodes.MissingReadsAlias,
    DiagnosticCodes.DuplicateReadsAlias,
    DiagnosticCodes.ReadsAliasConflictsWithProperty,
    DiagnosticCodes.ExpectedProjection,
    DiagnosticCodes.UnknownCausedByProperty,
    DiagnosticCodes.DuplicateProjectionKey,
    DiagnosticCodes.DuplicateFromKey,
    DiagnosticCodes.ExpectedCapture,
    DiagnosticCodes.ExpectedSpecification,
    DiagnosticCodes.ReadModelBuiltMoreThanOnce,
    DiagnosticCodes.DuplicateReadModel,
    DiagnosticCodes.IncompleteReadModelKey,
    DiagnosticCodes.InvalidReadModelKeyLookup,
    DiagnosticCodes.MissingSpecificationReadModelIdentifier,
    DiagnosticCodes.UnpopulatedProjectionField,
    DiagnosticCodes.UnknownEventField,
    DiagnosticCodes.UnusedProjectionKey,
    DiagnosticCodes.GlobalHandlerPropertyNotOnVariant,
    DiagnosticCodes.DuplicateEventGeneration,
    DiagnosticCodes.MissingEventGeneration,
    DiagnosticCodes.RepeatedProjectionAutoMap,
    DiagnosticCodes.UnreachableSpecificationOutcome,
    DiagnosticCodes.UnknownSpecificationEnumMember,
    DiagnosticCodes.UnknownStructuredValueMember,
    DiagnosticCodes.IncompatibleStructuredValue,
    DiagnosticCodes.UnknownSpecificationTrigger,
    DiagnosticCodes.UnknownSpecificationCapture,
    DiagnosticCodes.UnreachableSpecificationInvocation,
    DiagnosticCodes.PassiveReadModelObserved,
    DiagnosticCodes.PassiveReadModelNotRead,
    DiagnosticCodes.InvalidStateMachineDeclaration,
    DiagnosticCodes.StateMachineInitialState,
    DiagnosticCodes.UnreachableState,
    DiagnosticCodes.StateWithNoWayOut,
    DiagnosticCodes.FinalStateWithTransitions,
    DiagnosticCodes.UnknownState,
    DiagnosticCodes.UnknownStateMachineReference,
    DiagnosticCodes.UnknownConditionProperty,
    DiagnosticCodes.AmbiguousStateTransitions,
    DiagnosticCodes.WorkflowStartWithoutTrigger,
    DiagnosticCodes.InvalidWorkflowDeclaration,
    DiagnosticCodes.WorkflowWithoutTrigger,
    DiagnosticCodes.UnreachableWorkflowNode,
    DiagnosticCodes.UnknownWorkflowNode,
    DiagnosticCodes.UnknownWorkflowOutlet,
    DiagnosticCodes.WorkflowDecisionOutletWithoutTarget,
    DiagnosticCodes.WorkflowWithoutExpiry,
    DiagnosticCodes.WorkflowJoinWithOneBranch,
    DiagnosticCodes.UnknownWorkflowReference,
    DiagnosticCodes.RehearsalPolicyRequiresCommandOrQuery,
    DiagnosticCodes.PerformedQueryAvailabilityNotSupported,
    // Not produced by compileApplication: retain the C# catalogue explicitly rather than implying
    // TypeScript runs semantic binding or opt-in completeness checks.
    // See Documentation/screenplay/editor-diagnostics.md.
    DiagnosticCodes.IndeterminateNegatedClaimTarget,
    DiagnosticCodes.EventIdPinNotCarriedToRenderers,
    DiagnosticCodes.ConflictingScreenDataBinding,
    DiagnosticCodes.ScreenDataQueryMismatch,
    DiagnosticCodes.ActionWithoutInputSurface,
    DiagnosticCodes.CommandWithoutInputSurface,
    DiagnosticCodes.ReadModelFieldWithoutOrigin,
    DiagnosticCodes.QueryParameterNotHeldByView,
    DiagnosticCodes.UnconsumedEvent,
    DiagnosticCodes.UnreachableScreen,
    DiagnosticCodes.UnknownEvent,
    DiagnosticCodes.UnknownReadModelProperty,
    DiagnosticCodes.PiiNotSupportedOnIdentifier,
    DiagnosticCodes.AuthorizationRefusalWithoutIdentity,
    DiagnosticCodes.InvalidEventSourceDeclaration,
    DiagnosticCodes.ObserverFilterExcludesEveryProducer,
    DiagnosticCodes.InvalidCommandStream,
    DiagnosticCodes.InvalidSpecificationStream,
    DiagnosticCodes.SpecificationStreamOnCommand,
    DiagnosticCodes.InvalidSpecificationStreamRoute,
    DiagnosticCodes.InvalidSpecificationStreamEventSource,
    DiagnosticCodes.SpecificationStreamContradictsCommand,
    DiagnosticCodes.AmbiguousCommandStream,
    DiagnosticCodes.UnsupportedStreamIdType,
    DiagnosticCodes.InvalidStreamIdPrefix,
    DiagnosticCodes.RedundantSourceStreamId,
    DiagnosticCodes.InvalidSystemDeclaration,
    DiagnosticCodes.InvalidOperationDeclaration,
    DiagnosticCodes.InvalidProductionReference,
    DiagnosticCodes.ProductionDeclarationCollision,
    DiagnosticCodes.OperationOutsideCommand,
    DiagnosticCodes.InvalidSystemReference,
    DiagnosticCodes.InvalidOperationMapping,
    DiagnosticCodes.InvalidOperationSpecification,
    DiagnosticCodes.LegacyOptionalSuffix,
    DiagnosticCodes.InvalidOptionalModifierOrder,
    DiagnosticCodes.OptionalReadsNotSupported,
    DiagnosticCodes.GeneratedPropertyOutsideCommand,
    DiagnosticCodes.InvalidGeneratedType,
    DiagnosticCodes.InvalidGeneratedModifierOrder,
    DiagnosticCodes.GeneratedPropertySuppliedAsInput,
    DiagnosticCodes.InvalidCommandResponse,
    DiagnosticCodes.InvalidResponseSource,
    DiagnosticCodes.DuplicateResponseField,
    DiagnosticCodes.InvalidResponseShape,
    DiagnosticCodes.InvalidGeneratedFixture,
    DiagnosticCodes.InvalidReturnExpectation,
    DiagnosticCodes.InvalidProducesDeclaration,
    DiagnosticCodes.ProducesWhenWithoutEvent,
    DiagnosticCodes.InvalidPropertyMapping,
    DiagnosticCodes.DuplicateProducesTarget,
    DiagnosticCodes.DuplicateDeclaration,
    DiagnosticCodes.InvalidDescription,
    DiagnosticCodes.DuplicateDescription,
    DiagnosticCodes.EmptyDescription,
    DiagnosticCodes.ExpectedCodeFence,
    DiagnosticCodes.EventSourceIdInPayload,
    DiagnosticCodes.ExplicitProducesTargetsRequired,
    DiagnosticCodes.RedundantEventId,
    DiagnosticCodes.InvalidEventId,
    DiagnosticCodes.InlineEventCollision,
    DiagnosticCodes.InlineEventOutsideCommand,
    DiagnosticCodes.InlineEventGeneration,
    DiagnosticCodes.ReservedProductionMetadata,
    DiagnosticCodes.InvalidEventDocumentation,
    DiagnosticCodes.FileImportMatchesNothing,
    DiagnosticCodes.ImportedFileNotFound,
    DiagnosticCodes.ConflictingImportPlacement,
    DiagnosticCodes.ImportCycle,
    DiagnosticCodes.ModuleInPlacedFile,
    DiagnosticCodes.UnexpectedInPlacedFile,
    DiagnosticCodes.EventFromLaterSlice,
    DiagnosticCodes.TimelineCycleGroup,
    DiagnosticCodes.UndeclaredDependency,
    DiagnosticCodes.UnusedDependencyDeclaration,
    DiagnosticCodes.InvalidDependencyTarget,
    DiagnosticCodes.RepeatedDependencyDeclaration,
    DiagnosticCodes.MutualDependencyDeclarations,
    DiagnosticCodes.AmbiguousReference,
]);

// Each context contains most of the application; keep the cache bounded even in workspaces with many files.
const authoringContextLimit = 16;

// The .play files of one workspace folder as one application, keyed by portable path relative to the folder.
// Each file's names are scanned when its text changes; the application is compiled - imports followed, every
// file parsed where it is placed - the first time it is asked about after a change, so a burst of edits costs
// one compilation. The event model board draws the same compilation, so an edit is compiled once for both.
export class WorkspaceApplication {
    readonly #texts = new Map<string, string>();
    readonly #symbols = new Map<string, DocumentSymbols>();
    readonly #headers = new Map<string, readonly DeclarationHeader[]>();
    readonly #otherSymbols = new Map<string, DocumentSymbols>();
    readonly #compilations = new Map<string | null | undefined, ApplicationCompilation>();

    get paths(): string[] {
        return [...this.#texts.keys()];
    }

    // The text of every file, keyed by portable path.
    get sources(): PlayFileSource[] {
        return [...this.#texts].map(([path, source]) => ({ path, source }));
    }

    // The application as the event model board compiles it - see compileEventModelApplication.
    eventModelCompilation(): ApplicationCompilation {
        return this.#compile(eventModelPresentationRoot(this.#texts));
    }

    // Sets the text of a file; false when it is what the application already holds. Its names are scanned by
    // scan, which a load passes to reuse what an earlier session scanned.
    set(path: string, text: string, scan: ScanSymbols = scanText): boolean {
        const key = normalizePlayPath(path);
        if (this.#texts.get(key) === text) return false;
        this.#texts.set(key, text);
        this.#symbols.set(key, scan(text));
        this.#headers.set(key, declarationHeaders(text.split(/\r?\n/)));
        this.#clearDerivedState();
        return true;
    }

    // Removes a file; false when the application does not hold it.
    delete(path: string): boolean {
        const key = normalizePlayPath(path);
        if (!this.#texts.delete(key)) return false;
        this.#symbols.delete(key);
        this.#headers.delete(key);
        this.#clearDerivedState();
        return true;
    }

    // What every other file of the application declares - the file's own names are its own to scan.
    symbolsExcept(path: string): DocumentSymbols {
        const key = normalizePlayPath(path);
        const cached = this.#otherSymbols.get(key);
        if (cached !== undefined) return cached;
        const symbols = mergeSymbols(...[...this.#symbols].filter(([other]) => other !== key).map(([, symbols]) => symbols));
        const documents = this.#compiled().documents;
        const current = documents.find(document => document.path === key);
        const context = {
            ...symbols,
            authoringDocuments: documents.filter(document => document.path !== key),
            authoringPath: key,
            authoringPlacement: current?.placement,
            authoringPlacementResolved: current?.isPlacementResolved,
        };
        if (this.#otherSymbols.size >= authoringContextLimit) {
            const oldest = this.#otherSymbols.keys().next().value;
            if (oldest !== undefined) this.#otherSymbols.delete(oldest);
        }
        this.#otherSymbols.set(key, context);
        return context;
    }

    // Inline events are scanned with their slice-owned declarations, so navigation is independent of syntax form.
    eventDeclarations(name: string): { path: string; line: number }[] {
        return [...this.#symbols].flatMap(([path, symbols]) => symbols.events.filter(event => event.name === name).map(event => ({ path, line: event.line })));
    }

    // Every place the application declares a construct of this name, whatever the construct is: a concept, a policy, a
    // command, a read model, a screen, a template, a behavior. The files are searched in path order.
    declarationsOf(name: string): { path: string; line: number; column: number; keyword: string }[] {
        return this.findDeclarations(candidate => candidate === name).map(({ path, line, column, keyword }) => ({ path, line, column, keyword }));
    }

    findDeclarations(matches: (name: string) => boolean): (DeclarationHeader & { path: string })[] {
        return [...this.#headers].sort(([left], [right]) => left.localeCompare(right)).flatMap(([path, headers]) =>
            headers.filter(header => matches(header.name)).map(header => ({ ...header, path })));
    }

    headersFor({ path, source }: PlayFileSource): readonly DeclarationHeader[] | undefined {
        const key = normalizePlayPath(path);
        return this.#texts.get(key) === source ? this.#headers.get(key) : undefined;
    }

    operationDeclarations(path: string): ReturnType<typeof analyzeOperations> {
        const key = normalizePlayPath(path);
        return analyzeOperations((this.#texts.get(key) ?? '').split(/\r?\n/), this.symbolsExcept(key));
    }

    // What compiling the application reports in a file about its imports and its placement.
    diagnosticsFor(path: string): Diagnostic[] {
        const key = normalizePlayPath(path);
        const unknownEventLines = new Set<number>();
        return this.#compiled().diagnostics.filter(diagnostic => {
            const memberType = diagnostic.code === DiagnosticCodes.InvalidSemanticBinding && diagnostic.message.startsWith("Read model '") && diagnostic.message.includes("' references unsupported type '");
            if (diagnostic.location.path !== key || (!surfacedCodes.has(diagnostic.code) && !memberType)) return false;
            // Contract classification and legacy capture validation can flag the same unresolved append.
            // Keep one editor finding without altering either compiler's diagnostic stream.
            if (diagnostic.code === 'PLAY0166') {
                if (unknownEventLines.has(diagnostic.location.line)) return false;
                unknownEventLines.add(diagnostic.location.line);
            }
            return true;
        });
    }

    // Where the imports of the application place a file - undefined when the application does not hold it.
    placementOf(path: string): PlayPlacement | undefined {
        const key = normalizePlayPath(path);
        return this.#compiled().documents.find(document => document.path === key)?.placement;
    }

    // What an import written in a file can name, relative to the file's folder.
    importablePathsFor(path: string): string[] {
        return importablePaths(normalizePlayPath(path), this.paths);
    }

    #clearDerivedState(): void {
        this.#compilations.clear();
        this.#otherSymbols.clear();
    }

    // Every file is a root and the compiler chooses the presentation root. When application.play imports
    // anything the compiler chooses it, which is what the board compiles with, so both share one compilation.
    #compiled(): ApplicationCompilation {
        return this.#compile(eventModelPresentationRoot(this.#texts) === 'application.play' ? 'application.play' : undefined);
    }

    #compile(presentationRoot: string | null | undefined): ApplicationCompilation {
        let compilation = this.#compilations.get(presentationRoot);
        if (compilation === undefined) {
            compilation = compileApplication(this.#texts, undefined, undefined, presentationRoot);
            shareAuthoringApplication(compilation.documents);
            this.#compilations.set(presentationRoot, compilation);
        }
        return compilation;
    }
}
