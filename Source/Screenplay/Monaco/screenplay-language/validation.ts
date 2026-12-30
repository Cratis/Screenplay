// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes, legacyOptionalTypeLength, nameSuggestionSuffix } from '@cratis/screenplay-compiler';
import { ResponseAnalysis } from './ResponseAnalysis';
import { AnalysisDiagnostic, responseAnalysis } from './response-analysis';
import { validateInlineEvents } from './inline-event-validation';
import { causedByProperties, contextRoots, identityProperties, primitiveTypes, primitiveTypesFor, sliceTypes } from './language';
import { DiagnosticCode, diagnosticCodes } from './diagnostic-codes';
import { enclosingChain, fenceMap, indentOf } from './document-context';
import { providedValueAt } from './provided-values';
import { eventAnalysisSource } from './event-analysis-source';
import { resolveEventContextPath } from './event-context';
import {
    DocumentSymbols,
    PropertySymbol,
    propertyTypeReference,
    knownEventNames,
    knownTypeNames,
    mergeSymbols,
    scanDocument,
    symbolsForBuffer,
} from './symbols';
import { fileImportOn, isFileImportLine } from './file-imports';

export type ValidationSeverity = 'error' | 'warning' | 'information';

export interface ValidationIssue {
    line: number;
    startColumn: number;
    endColumn: number;
    message: string;
    severity: ValidationSeverity;

    // The compiler code for this condition, absent on the structural checks the editor makes and the
    // compiler does not. See ./diagnostic-codes.ts.
    code?: DiagnosticCode;
}

// What a document is validated against beyond itself.
export interface ValidationContext {
    // What the rest of the application declares - the other .play files of a folder, or the files an import
    // brings in - so a name declared in another file is not reported unknown. Merge the scanned symbols of
    // those files with mergeSymbols. The document's own declarations are always known.
    application?: DocumentSymbols;
    placement?: readonly string[];
    path?: string;
    compilerDiagnostics?: readonly AnalysisDiagnostic[];
}

function issue(
    severity: ValidationSeverity,
    line: number,
    startColumn: number,
    length: number,
    message: string,
    code: DiagnosticCode,
): ValidationIssue {
    return { severity, message, line, startColumn, endColumn: startColumn + length, code };
}

function tokenIssue(
    severity: ValidationSeverity,
    line: number,
    text: string,
    token: string,
    message: string,
    code: DiagnosticCode,
): ValidationIssue {
    const column = text.indexOf(token) + 1;
    return issue(severity, line, column, token.length, message, code);
}

// Reports every property whose type reference names nothing the document declares, and
// every command that marks more than one property as its identifier.
function validateDeclarations(lines: string[], symbols: DocumentSymbols, application: DocumentSymbols): ValidationIssue[] {
    const issues: ValidationIssue[] = [];
    const types = new Set([...knownTypeNames(symbols, primitiveTypes), ...knownTypeNames(application, [])]);

    const checkProperties = (properties: PropertySymbol[], owner: string) => {
        for (const property of properties.filter(
            (candidate) => !types.has(propertyTypeReference(candidate).name),
        )) {
            const bare = propertyTypeReference(property).name;
            issues.push(
                issue(
                    'warning',
                    property.line,
                    property.sourceType!.startColumn,
                    property.sourceType!.text.length,
                    bare === 'optional'
                        ? `Unknown type 'optional' on '${property.name}' of ${owner} — did you forget the type before 'optional'?`
                        : `Unknown type '${bare}' on '${property.name}' of ${owner} — declare it with 'concept ${bare} : <Primitive>' or 'type ${bare}'${nameSuggestionSuffix(bare, types) || '.'}`,
                    diagnosticCodes.unknownType,
                ),
            );
        }
    };

    for (const type of symbols.types) checkProperties(type.properties, `type '${type.name}'`);
    for (const event of symbols.events) checkProperties(event.properties, `event '${event.name}'`);
    for (const query of symbols.queries) checkProperties(query.parameters, `query '${query.name}'`);
    for (const command of symbols.commands) {
        checkProperties(command.properties, `command '${command.name}'`);
        const identifiers = command.properties.filter((property) => property.isIdentifier);
        for (const extra of identifiers.slice(1)) {
            issues.push(
                tokenIssue(
                    'error',
                    extra.line,
                    lines[extra.line],
                    'identifier',
                    `Command '${command.name}' already marks '${identifiers[0].name}' as identifier — only one property can be the identifier.`,
                    diagnosticCodes.duplicateCommandIdentifier,
                ),
            );
        }
    }

    const declared = new Map<string, number>();
    for (const declaration of [...symbols.concepts, ...symbols.types]) {
        const first = declared.get(declaration.name);
        if (first === undefined) {
            declared.set(declaration.name, declaration.line);
            continue;
        }
        issues.push(
            tokenIssue(
                'error',
                declaration.line,
                lines[declaration.line],
                declaration.name,
                `Duplicate declaration of '${declaration.name}' — concept and type names must be unique.`,
                diagnosticCodes.duplicateDeclaration,
            ),
        );
    }

    return issues;
}

// Validates a Screenplay document without any editor dependency — both the Monaco
// service and the VSCode extension adapt these issues to their marker/diagnostic APIs.
//
// The checks read the document line by line, never as a whole document's top level, so a file an import
// places in a module or feature - holding slices or features at its top level - validates as it is written.
// Where it is placed, and whether its imports resolve, is the compiler's to say.
// A policy expression joins policy names with `and` and `or`, groups them with parentheses, and may put `not` before a
// name. Only the names are policies: the operators and the parentheses are not.
const policyOperators = new Set(['and', 'or', 'not']);

// A line that continues an `authorize` expression: names, operators and parentheses, and nothing else.
const policyContinuation = /^(?:(?:and|or|not)\s+|\()*[A-Z]\w*\)*(?:\s+(?:(?:and|or|not)\s+|\()*[A-Z]\w*\)*)*$/;

function policyNames(expression: string): string[] {
    return (expression.match(/[A-Za-z_]\w*/g) ?? []).filter((token) => !policyOperators.has(token));
}

const reactionAndReferenceCodes = new Set<string>([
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
]);

const individuallyForwardedCodes = new Set<string>([DiagnosticCodes.ContinuationOnNonFailableAction, DiagnosticCodes.UnknownDialogScreen, DiagnosticCodes.DialogScreenNotFitted, DiagnosticCodes.UnknownDialogScreenParameter, DiagnosticCodes.MissingDialogScreenParameter, DiagnosticCodes.DialogTemplateParameterNotExported, DiagnosticCodes.DuplicateForm, DiagnosticCodes.DoubtfulReadModelIdentifier, DiagnosticCodes.DialogScreenReturnsPayload, DiagnosticCodes.UnsupportedCallerSourcedQueryPart, DiagnosticCodes.CallerSourcedQueryPartType, DiagnosticCodes.ExpectedComparisonOperator, DiagnosticCodes.ExpectedComparisonValue, DiagnosticCodes.UnknownRequirementOperandSource, DiagnosticCodes.UnknownRequirementOperand, DiagnosticCodes.ReducerIdentityMismatch, DiagnosticCodes.InvalidSpecificationExampleBody, DiagnosticCodes.UnknownRuleImplementationDirective, DiagnosticCodes.InvalidValidationRule, DiagnosticCodes.RepeatedDeclarationAcrossFiles, DiagnosticCodes.ClockMappingTypeMismatch, DiagnosticCodes.InvalidQueryTone, DiagnosticCodes.InvalidQueryComputedField, DiagnosticCodes.InvalidQueryCalendar, DiagnosticCodes.InvalidIntervalConstraint, DiagnosticCodes.InvalidRehearsalDeclaration, DiagnosticCodes.InvalidRehearsalName, DiagnosticCodes.ReservedRehearsalName, DiagnosticCodes.DuplicateRehearsal, DiagnosticCodes.UnknownRehearsalAudience, DiagnosticCodes.UnknownRehearsalPart, DiagnosticCodes.UnknownRehearsal, DiagnosticCodes.UnknownRehearsalPolicy, DiagnosticCodes.RehearsalPolicyRequiresArtifact, DiagnosticCodes.RehearsalNotSelectable, DiagnosticCodes.InvalidRoleDeclaration, DiagnosticCodes.DuplicateRole, DiagnosticCodes.RoleCarriesItself, DiagnosticCodes.UndeclaredRole, DiagnosticCodes.AssignableRoleCarriesOperatorOnlyRole, DiagnosticCodes.RehearsalPolicyRequiresCommandOrQuery, DiagnosticCodes.ExpectedGroupName, DiagnosticCodes.InvalidGroupDeclaration, DiagnosticCodes.DuplicateGroup, DiagnosticCodes.UndeclaredGroup, DiagnosticCodes.TonedTableWithoutStatusColumn, DiagnosticCodes.LocalizedQueryToneLabelUnsupported, DiagnosticCodes.HostLanguageExpression, DiagnosticCodes.UnknownChosenInput, DiagnosticCodes.ConflictingInputChoice, DiagnosticCodes.GraphQueryNameClash, DiagnosticCodes.InvalidCommandApproval, DiagnosticCodes.DuplicateCommandApproval, DiagnosticCodes.UnknownCommandApprover, DiagnosticCodes.CommandApproverRequiresRole, DiagnosticCodes.CommandApprovalNotAdmitted, DiagnosticCodes.InvalidPlatformDeclaration, DiagnosticCodes.PlatformRequiresPersonalAgentTokens, DiagnosticCodes.UnsupportedPlatformPreset, DiagnosticCodes.PerformedQueryAvailabilityNotSupported, DiagnosticCodes.InvalidStreamIdPrefix]);
const forwardedCodePattern = /^PLAY049[0-9]$|^PLAY050[0-7]$|^PLAY054[7-9]$|^PLAY055[01]$|^PLAY048[2-9]$|^PLAY004[56]$|^PLAY053[0-9]$|^PLAY054[0-6]$|^PLAY034[1-8]$|^PLAY0351$|^PLAY0557$|^PLAY060[7-9]$|^PLAY061[0-9]$|^PLAY0620$|^PLAY062[1-9]$|^PLAY063[0-9]$|^PLAY064[0-9]$|^PLAY065[0-2]$|^PLAY065[4-6]$|^PLAY066[0-6]$|^PLAY072[0-2]$|^PLAY089[0-9]$|^PLAY090[0-9]$|^PLAY091[0-9]$|^PLAY092[0-9]$|^PLAY093[0-9]$|^PLAY095[013-5]$|^PLAY096[4-9]$|^PLAY097[0-9]$|^PLAY098[0-2]$|^PLAY1142$|^PLAY1167$|^PLAY074[14]$|^PLAY127[7-9]$|^PLAY128[0-8]$|^PLAY129[0-9]$|^PLAY1300$/;

function isMemberTypeDiagnostic(diagnostic: AnalysisDiagnostic): boolean {
    return diagnostic.code === DiagnosticCodes.InvalidSemanticBinding && diagnostic.message.startsWith("Read model '") && diagnostic.message.includes("' references unsupported type '");
}

// Whether the code alone is not enough: the message or the line decides that the diagnostic is one the editor forwards.
function isForwardedByContent(diagnostic: AnalysisDiagnostic, identityDetails: readonly { readonly line: number }[] | undefined): boolean {
    switch (diagnostic.code) {
        case 'PLAY0268':
            return diagnostic.message.startsWith('Query tone cases admit');
        case DiagnosticCodes.UnknownType:
            return (identityDetails ?? []).some(detail => detail.line === diagnostic.location.line - 1);
        case DiagnosticCodes.RepeatedSingularDeclarationAcrossFiles:
            return diagnostic.message.includes('identity block') || diagnostic.message.includes('context block');
        case DiagnosticCodes.DuplicateDeclaration:
            return diagnostic.message.startsWith('Duplicate declaration of policy ');
        default:
            return false;
    }
}

// Forwards the compiler diagnostics that reach the markers into `issues`, in the order the compiler reported them. The lines of an
// unknown event and of a read-model member type that the compiler reported are returned, because the heuristic checks must not repeat them.
function forwardCompilerDiagnostics(lines: string[], diagnostics: readonly AnalysisDiagnostic[], identityDetails: readonly { readonly line: number }[] | undefined, issues: ValidationIssue[]): { unknownEventLines: Set<number>; memberTypeLines: Set<number> } {
    // One parser pass covers committed types, including query results and trigger data, without
    // speculative property scans mistaking tags, paths, strings or code for optionality.
    const generationCodes = new Set<string>([DiagnosticCodes.UnknownGenerationStrategy, DiagnosticCodes.InvalidGenerationArgument, DiagnosticCodes.InvalidGenerationModifier, DiagnosticCodes.DuplicateGenerationModifier, DiagnosticCodes.DuplicateGeneration, DiagnosticCodes.InvalidGenerationPrimitive, DiagnosticCodes.InvalidGenerationPrefix, DiagnosticCodes.InvalidGenerationAlphabet, DiagnosticCodes.InvalidTypeIdPrefix, DiagnosticCodes.GenerationSizeOutsideRange, DiagnosticCodes.ReservedSequenceGeneration, DiagnosticCodes.LowGenerationEntropy, DiagnosticCodes.LowGeneratedIdentifierEntropy, DiagnosticCodes.RefutedGeneratedConceptRule, DiagnosticCodes.UnprovenGeneratedConceptRule, DiagnosticCodes.GenerationSupportBudgetExceeded, DiagnosticCodes.EmptyGenerationSupport]);
    const enumerationCodes = new Set<string>([DiagnosticCodes.MixedEnumerationNumbering, DiagnosticCodes.DuplicateEnumerationNumber, DiagnosticCodes.EnumerationNumberOutsideInt32, DiagnosticCodes.MalformedEnumerationNumber, DiagnosticCodes.UnpinnedStoredEnumeration]);
    const optionalCodes = new Set<string>([DiagnosticCodes.LegacyOptionalSuffix, DiagnosticCodes.InvalidOptionalModifierOrder, DiagnosticCodes.OptionalReadsNotSupported]);
    const policyCodes = new Set<string>([DiagnosticCodes.ConditionDepthExceeded, DiagnosticCodes.UnexpectedTokenInPolicyCondition, DiagnosticCodes.ExpectedPolicyCondition, DiagnosticCodes.UnclosedPolicyConditionGroup, DiagnosticCodes.ExpectedRoleName, DiagnosticCodes.ExpectedClaimName, DiagnosticCodes.ExpectedClaimMatches, DiagnosticCodes.ExpectedClaimMatchTarget, DiagnosticCodes.AnonymousPolicyCombined, DiagnosticCodes.NegatedAnonymousPolicy, DiagnosticCodes.IdentityDetailInAuthorization]);
    const consistencyCodes = new Set<string>([DiagnosticCodes.UnknownEvent, DiagnosticCodes.UnknownReadModelProperty, DiagnosticCodes.PiiNotSupportedOnIdentifier]);
    const expectedConstructCodes = new Set<string>([DiagnosticCodes.UnknownSliceDirective, DiagnosticCodes.UnknownSpecificationDirective, DiagnosticCodes.UnknownProjectionDirective, DiagnosticCodes.UnknownScreenDirective, DiagnosticCodes.UnknownQuery, DiagnosticCodes.UnknownScreen]);
    const timelineCodes = new Set<string>([DiagnosticCodes.EventFromLaterSlice, DiagnosticCodes.TimelineCycleGroup]);
    const dependencyCodes = new Set<string>([DiagnosticCodes.UndeclaredDependency, DiagnosticCodes.UnusedDependencyDeclaration, DiagnosticCodes.InvalidDependencyTarget, DiagnosticCodes.RepeatedDependencyDeclaration, DiagnosticCodes.MutualDependencyDeclarations, DiagnosticCodes.AmbiguousReference]);
    // These parser diagnostics must reach the marker adapter. C#-only completeness and reference
    // checks are not synthesized here, but are preserved when a caller supplies compiler diagnostics.
    const authoringCodes = new Set<string>([DiagnosticCodes.InvalidScenarioDeclaration, DiagnosticCodes.DuplicateScenarioName, DiagnosticCodes.ScenarioNeedsStep, DiagnosticCodes.ScenarioStepNeedsOneAction, DiagnosticCodes.DuplicateAbility, DiagnosticCodes.InvalidAbilityEffectClass, DiagnosticCodes.ReservedAbilityOutcomeName, DiagnosticCodes.UnknownAbilityType, DiagnosticCodes.InvalidContextDeclaration, DiagnosticCodes.UnknownContextMemberType, DiagnosticCodes.DuplicateContextMember, DiagnosticCodes.ReservedContextMemberName, DiagnosticCodes.InvalidSpecificationInvocation, DiagnosticCodes.InvalidActionSubjectClause, DiagnosticCodes.InvalidActionPresentation, DiagnosticCodes.InferredActionSubject, DiagnosticCodes.ChangedActionSubject, DiagnosticCodes.AmbiguousActionInputBinding, DiagnosticCodes.UnsupportedActionSubjectContext, DiagnosticCodes.InvalidTimeZoneDeclaration, DiagnosticCodes.InvalidCommandCalendar, DiagnosticCodes.InvalidSpecificationTimeZone, DiagnosticCodes.InvalidCommandReadsDeclaration, DiagnosticCodes.UnknownMatchPattern, DiagnosticCodes.InvalidMatchPattern, DiagnosticCodes.PatternOutsidePortableMatchDialect, DiagnosticCodes.AmbiguousMatchPattern, DiagnosticCodes.DeprecatedStudioTextRulePattern, DiagnosticCodes.MismatchedSpecificationQueryResult, DiagnosticCodes.UnknownSpecificationQueryArgument, DiagnosticCodes.DirectionlessTranslationReactsToOwnCapture, DiagnosticCodes.CaptureEventsFromSeveralOrigins, DiagnosticCodes.CaptureEventsKeyNotRequired, DiagnosticCodes.CaptureEventsRecordFixture, DiagnosticCodes.CaptureEventSourceKeyOutsideEvents, DiagnosticCodes.EventIdPinNotCarriedToRenderers, DiagnosticCodes.ResponseNameUsedOnFailure, DiagnosticCodes.InvalidEventDeclaration, DiagnosticCodes.InvalidImportDeclaration, DiagnosticCodes.InvalidSliceDeclaration, DiagnosticCodes.InvalidDescription, DiagnosticCodes.DuplicateDescription, DiagnosticCodes.EmptyDescription, DiagnosticCodes.DuplicateEventSubject, DiagnosticCodes.InvalidSubjectType, DiagnosticCodes.ProtectedSubjectType, DiagnosticCodes.InvalidSubjectOwner, DiagnosticCodes.ReadModelSubjectNotSupported, DiagnosticCodes.ReservedReadModelSubjectProperty, DiagnosticCodes.InvalidSubjectModifierOrder, DiagnosticCodes.UnsupportedInteractionAlternatives, DiagnosticCodes.MixedInteractionAlternatives, DiagnosticCodes.InteractionAlternativeWithoutActions, DiagnosticCodes.InlineInteractionAlternative, DiagnosticCodes.LegacyInteractionWhere, DiagnosticCodes.InvalidSpecificationParameter, DiagnosticCodes.InvalidSpecificationCase, DiagnosticCodes.DuplicateSpecificationParameter, DiagnosticCodes.DuplicateSpecificationCase, DiagnosticCodes.IncompleteSpecificationTable, DiagnosticCodes.InvalidSpecificationCaseAssignment, DiagnosticCodes.InvalidSpecificationCaseValue, DiagnosticCodes.InvalidSpecificationCaseReference, DiagnosticCodes.OptionalSpecificationParameterTarget, DiagnosticCodes.SpecificationCaseNameCollision, DiagnosticCodes.IncompatibleSpecificationParameterType, DiagnosticCodes.UnusedSpecificationParameter, DiagnosticCodes.SingularSpecificationTableExpansion, DiagnosticCodes.InvalidSpecificationCallerPersona, DiagnosticCodes.UnsynthesizablePersonaCaller, DiagnosticCodes.PersonaWithoutGate, DiagnosticCodes.GateWithoutPersona, DiagnosticCodes.AmbiguousPersonaCaller, DiagnosticCodes.ScreenWithoutPersona, DiagnosticCodes.InvalidDocumentation, DiagnosticCodes.ConflictingDocumentationAcrossFiles, DiagnosticCodes.InvalidAbsentReadModelStep, DiagnosticCodes.UnknownConstraintProperty, DiagnosticCodes.InvalidIntervalConstraintType, DiagnosticCodes.IntervalScopeIsEventSource, DiagnosticCodes.OmittedProductionDestination, DiagnosticCodes.InvalidSpecificationExample, DiagnosticCodes.DuplicateSpecificationAssignment, DiagnosticCodes.InvalidReactionBatchesDeclaration, DiagnosticCodes.DescribedCommandNotImplemented, DiagnosticCodes.DescribedCommandWithoutProductions, DiagnosticCodes.DescribedCommandCardinalityNotAdmitted, DiagnosticCodes.CommandHandlerRequiresAttachment, DiagnosticCodes.PendingIntentWithOtherHandler, DiagnosticCodes.DuplicateEventInProjectionScope, DiagnosticCodes.InvalidUpdateOnlyHandler, DiagnosticCodes.UpdateOnlyOutsideProjectionRoot, DiagnosticCodes.ReservedStoredName, DiagnosticCodes.ContextSourcedPerformedQueryArgument, DiagnosticCodes.RedundantCompositeKeyBraces, DiagnosticCodes.ImplicitAuthorizationConjunction, DiagnosticCodes.RepeatedPassiveDirective, DiagnosticCodes.InvalidEventTagExpectation]);
    const graphCollectCodes = new Set<string>([DiagnosticCodes.InvalidGraphCollect, DiagnosticCodes.GraphCollectTargetMismatch, DiagnosticCodes.NestedGraphCollect, DiagnosticCodes.GraphCollectQueryShape]);
    // Let the compiler report malformed shapes, screen adoptions and provision errors against the whole application.
    const freeScreenCodes = new Set<string>([
        DiagnosticCodes.NavigationParameterMissesScreenKey,
        DiagnosticCodes.ScreenSelectionMissingKey,
        DiagnosticCodes.UnknownScreenLookupParameter,
        DiagnosticCodes.InvalidShapeDeclaration,
        DiagnosticCodes.InvalidScreenAdoption,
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
        DiagnosticCodes.InvalidInvocationMapping,
        DiagnosticCodes.UnknownNavigationScreen,
        DiagnosticCodes.AmbiguousNavigationScreen,
        DiagnosticCodes.NonPageNavigationScreen,
        DiagnosticCodes.UnsupportedNavigationLogoImage,
    ]);
    const complianceCodes = new Set<string>([DiagnosticCodes.InvalidPurposeDeclaration, DiagnosticCodes.InvalidPurposeVocabulary, DiagnosticCodes.DuplicatePurposeField, DiagnosticCodes.DuplicatePurposeDeclaration, DiagnosticCodes.UnknownPurpose, DiagnosticCodes.PurposeInterestMismatch, DiagnosticCodes.PersonalDataWithoutPurpose, DiagnosticCodes.SpecialDataWithoutCondition, DiagnosticCodes.CriminalDataWithoutAuthorization, DiagnosticCodes.PurposeWithoutBasis, DiagnosticCodes.UnusedPurpose, DiagnosticCodes.UnknownConceptDirective, DiagnosticCodes.AttributeReasonWithoutAttribute, DiagnosticCodes.DuplicateAttributeReason, DiagnosticCodes.LegacyComplianceMarker, DiagnosticCodes.DuplicateComplianceMarker, DiagnosticCodes.UnknownComplianceMarker, DiagnosticCodes.InvalidSecretScope, DiagnosticCodes.DuplicateSecretScope, DiagnosticCodes.SecretScopeIgnoredForPii, DiagnosticCodes.InvalidPersonalDataQualifier, DiagnosticCodes.DuplicateSpecialCategory]);
    const screenTitleCodes = new Set<string>([
        DiagnosticCodes.TitleBindingSourceNotScreenData, DiagnosticCodes.TitleBindingUnknownProperty, DiagnosticCodes.TitleBindingNeedsSingleItem,
        DiagnosticCodes.ScreenDataFilterUnknown, DiagnosticCodes.ScreenDataFilterValueMismatch, DiagnosticCodes.ScreenDataFilterRepeated,
        DiagnosticCodes.QueryFilterTargetsChildCollection, DiagnosticCodes.MatchingFilterMembershipUnsupported, DiagnosticCodes.TableSearchFilterUnknown,
        DiagnosticCodes.ProjectionTemplateTargetNotText, DiagnosticCodes.ProjectionTemplateInKey, DiagnosticCodes.ProjectionTemplateInGraphMapping,
        DiagnosticCodes.ProjectionTemplateInEveryBlock, DiagnosticCodes.ProjectionTemplatePartNotAdmitted, DiagnosticCodes.LiteralTemplateInterpolationOpener,
    ]);
    const interactionCodes = new Set<string>([
        DiagnosticCodes.InvalidInteractionTrigger, DiagnosticCodes.InvalidUsesDeclaration, DiagnosticCodes.InteractionNestingTooDeep,
        DiagnosticCodes.UnknownActionCommand, DiagnosticCodes.UnknownActionScreen, DiagnosticCodes.UnknownActionQuery,
        DiagnosticCodes.UnknownActionDialogTemplate, DiagnosticCodes.UnknownActionTrigger, DiagnosticCodes.UnknownInteractionEvent,
        DiagnosticCodes.UnknownUsedBehavior, DiagnosticCodes.UnknownBehaviorArgument, DiagnosticCodes.MissingBehaviorArgument,
        DiagnosticCodes.UnreachableInteractionContinuation,
    ]);
    const interactionSyntaxCodes = new Set<string>([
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
    ]);
    const lifecycleCodes = new Set<string>([
        DiagnosticCodes.InvalidStateMachineDeclaration, DiagnosticCodes.StateMachineInitialState, DiagnosticCodes.UnreachableState,
        DiagnosticCodes.StateWithNoWayOut, DiagnosticCodes.FinalStateWithTransitions, DiagnosticCodes.UnknownState,
        DiagnosticCodes.UnknownStateMachineReference, DiagnosticCodes.UnknownConditionProperty, DiagnosticCodes.AmbiguousStateTransitions,
        DiagnosticCodes.InvalidWorkflowDeclaration, DiagnosticCodes.WorkflowWithoutTrigger, DiagnosticCodes.UnreachableWorkflowNode,
        DiagnosticCodes.UnknownWorkflowNode, DiagnosticCodes.UnknownWorkflowOutlet, DiagnosticCodes.WorkflowDecisionOutletWithoutTarget,
        DiagnosticCodes.WorkflowWithoutExpiry, DiagnosticCodes.WorkflowJoinWithOneBranch, DiagnosticCodes.UnknownWorkflowReference,
        DiagnosticCodes.WorkflowStartWithoutTrigger,
    ]);
    const commandDeclarationCodes = new Set<string>([
        DiagnosticCodes.InvalidConcurrencyDeclaration, DiagnosticCodes.DuplicateConcurrencyBlock, DiagnosticCodes.UnknownConcurrencyDimension,
        DiagnosticCodes.InvalidConcurrencyDimension, DiagnosticCodes.DuplicateConcurrencyDimension, DiagnosticCodes.UnknownValidationRule,
        DiagnosticCodes.EmptyConcurrency, DiagnosticCodes.InvalidReadsDeclaration, DiagnosticCodes.UnknownReadModel,
        DiagnosticCodes.UnknownReadsKey, DiagnosticCodes.InvalidRequirement, DiagnosticCodes.UnknownRequirementDirective,
        DiagnosticCodes.UnknownValidationTarget, DiagnosticCodes.IncompatibleReadsKey, DiagnosticCodes.InvalidRequirementSeverity,
        DiagnosticCodes.MissingReadsAlias, DiagnosticCodes.DuplicateReadsAlias, DiagnosticCodes.ReadsAliasConflictsWithProperty,
    ]);
    const projectionDeclarationCodes = new Set<string>([
        DiagnosticCodes.ExpectedProjection, DiagnosticCodes.DuplicateProjectionKey, DiagnosticCodes.DuplicateFromKey,
        DiagnosticCodes.UnknownCausedByProperty,
        DiagnosticCodes.ExpectedCapture, DiagnosticCodes.ExpectedSpecification, DiagnosticCodes.ReadModelBuiltMoreThanOnce,
        DiagnosticCodes.DuplicateReadModel, DiagnosticCodes.UnpopulatedProjectionField, DiagnosticCodes.UnknownEventField,
        DiagnosticCodes.UnusedProjectionKey, DiagnosticCodes.GlobalHandlerPropertyNotOnVariant, DiagnosticCodes.DuplicateEventGeneration,
        DiagnosticCodes.MissingEventGeneration, DiagnosticCodes.RepeatedProjectionAutoMap, DiagnosticCodes.PassiveReadModelObserved,
        DiagnosticCodes.UnreachableSpecificationOutcome, DiagnosticCodes.UnknownSpecificationEnumMember, DiagnosticCodes.UnknownStructuredValueMember,
        DiagnosticCodes.IncompatibleStructuredValue, DiagnosticCodes.UnknownSpecificationTrigger, DiagnosticCodes.UnknownSpecificationCapture, DiagnosticCodes.UnreachableSpecificationInvocation,
        DiagnosticCodes.PassiveReadModelNotRead, DiagnosticCodes.InvalidIncludeUnmatchedJoins,
    ]);
    const forwardedCodeSets = [reactionAndReferenceCodes, generationCodes, enumerationCodes, complianceCodes, optionalCodes, policyCodes, consistencyCodes, expectedConstructCodes, timelineCodes, dependencyCodes, authoringCodes, graphCollectCodes, freeScreenCodes, screenTitleCodes, interactionCodes, interactionSyntaxCodes, lifecycleCodes, projectionDeclarationCodes, commandDeclarationCodes, individuallyForwardedCodes];
    const unknownEventLines = new Set<number>();
    const memberTypeLines = new Set<number>();
    for (const diagnostic of diagnostics) {
        const line = diagnostic.location.line - 1;
        // A compiler may place a finding past the editor's lines (a trailing recovery); there is no line to mark.
        if (line < 0 || line >= lines.length) continue;
        const memberType = isMemberTypeDiagnostic(diagnostic);
        if (memberType) memberTypeLines.add(line);
        const forwarded = memberType
            || (/^\s*choose\b/.test(lines[line]) && [DiagnosticCodes.InvalidToolbarButton, DiagnosticCodes.UnknownScreenDirective, DiagnosticCodes.UnknownQuery].some(code => code === diagnostic.code))
            || isForwardedByContent(diagnostic, identityDetails)
            || forwardedCodeSets.some(codes => codes.has(diagnostic.code))
            || forwardedCodePattern.test(diagnostic.code);
        if (!forwarded) continue;
        if (diagnostic.code === DiagnosticCodes.OmittedProductionDestination && issues.some(existing => existing.code === diagnostic.code && existing.line === line)) continue;
        if (diagnostic.code === DiagnosticCodes.UnknownEvent) {
            if (unknownEventLines.has(line)) continue;
            unknownEventLines.add(line);
        }
        if (diagnostic.code === DiagnosticCodes.UnknownActionTrigger) unknownEventLines.add(line);
        const length = legacyOptionalTypeLength(lines[line], diagnostic) || lines[line].length - diagnostic.location.column + 1;
        issues.push(issue(diagnostic.severity, line, diagnostic.location.column, length, diagnostic.message, diagnostic.code as DiagnosticCode));
    }

    return { unknownEventLines, memberTypeLines };
}

function validateCalendarContext(lines: string[], calendar: ResponseAnalysis['calendarContext']): ValidationIssue[] {
    if (!calendar) return [];
    return [...calendar.reads].flatMap(([index, member]) => {
        if (member === null || calendar.members.includes(member)) return [];
        return [tokenIssue('warning', index, lines[index], `$context.${member}`,
            `Unknown calendar context member '${member}' — expected one of ${calendar.members.join(', ')}.`,
            diagnosticCodes.unknownContextPath)];
    });
}

export function validateLines(lines: string[], context: ValidationContext = {}): ValidationIssue[] {
    const fences = fenceMap(lines);
    const scanned = scanDocument(lines);
    const application = context.application ?? mergeSymbols();
    const input = symbolsForBuffer(lines, { ...application, authoringPath: context.path ?? application.authoringPath, authoringPlacement: context.placement ?? application.authoringPlacement });
    const analysis = responseAnalysis(lines, input.authoringDocuments ?? input.authoringSources?.filter(source => source !== lines.join('\n')), input.authoringPlacement, input.authoringPath, input.authoringPlacementResolved);
    const routeLines = new Set(analysis.eventSources.routes.map(route => route.location.line - 1));
    const symbols = { ...scanned, commands: scanned.commands.map(command => ({ ...command,
        properties: command.properties.filter(property => !routeLines.has(property.line)),
        produces: command.produces?.filter(production => !analysis.operationProductionLines?.has(production.line)),
        productionHeaders: command.productionHeaders?.filter(line => !analysis.operationProductionLines?.has(line)),
    })) };
    const events = new Set([...knownEventNames(symbols), ...knownEventNames(application)]);
    const policies = new Set([...symbols.policies, ...application.policies].map((policy) => policy.name));
    const issues: ValidationIssue[] = validateDeclarations(lines, symbols, application);
    issues.push(...validateProductionDestinations(lines, symbols));
    const { unknownEventLines: compilerUnknownEventLines, memberTypeLines: compilerMemberTypeLines } = forwardCompilerDiagnostics(lines, context.compilerDiagnostics ?? analysis.diagnostics, analysis.identityDetails, issues);

    const checkEvent = (line: number, text: string, name: string) => {
        if (!events.has(name) && !compilerUnknownEventLines.has(line)) {
            issues.push(
                tokenIssue(
                    'warning',
                    line,
                    text,
                    name,
                    `Unknown event type '${name}' — declare it in a slice or import it${nameSuggestionSuffix(name, events) || '.'}`,
                    diagnosticCodes.unknownEvent,
                ),
            );
        }
    };

    let authorizeIndent = -1;
    const calendar = analysis.calendarContext;
    issues.push(...validateCalendarContext(lines, calendar));

    const available = primitiveTypesFor({
        concepts: [...symbols.concepts, ...application.concepts],
        types: [...symbols.types, ...application.types],
        imports: [...symbols.imports, ...application.imports],
    });

    for (let index = 0; index < lines.length; index++) {
        const line = lines[index];
        const trimmed = line.trim();

        if (fences[index] || trimmed.length === 0) continue;

        const leading = line.match(/^[ ]*(\t+)/);
        if (leading) {
            issues.push(
                issue(
                    'warning',
                    index,
                    leading[0].length - leading[1].length + 1,
                    leading[1].length,
                    'Screenplay is indentation-based — use spaces, not tabs.',
                    diagnosticCodes.tabIndentation,
                ),
            );
        }

        // Policy references continue on indented lines below an authorize clause.
        if (authorizeIndent >= 0) {
            if (
                indentOf(line) > authorizeIndent &&
                policyContinuation.test(trimmed)
            ) {
                for (const name of policyNames(trimmed)) {
                    if (!policies.has(name)) {
                        issues.push(
                            tokenIssue(
                                'warning',
                                index,
                                line,
                                name,
                                `Unknown policy '${name}' — declare it with 'policy ${name}'${nameSuggestionSuffix(name, policies) || '.'}`,
                                diagnosticCodes.unknownPolicy,
                            ),
                        );
                    }
                }
                continue;
            }
            authorizeIndent = -1;
        }

        const fileImportIssue = validateImport(lines, fences, index);
        if (fileImportIssue) issues.push(fileImportIssue);

        const slice = trimmed.match(/^slice\s+(\w+)/);
        if (slice && !sliceTypes.includes(slice[1])) {
            issues.push(
                tokenIssue(
                    'error',
                    index,
                    line,
                    slice[1],
                    `Unknown slice type '${slice[1]}' — expected ${sliceTypes.join(', ')}.`,
                    diagnosticCodes.unknownSliceType,
                ),
            );
        }

        const concept = trimmed.match(/^concept\s+\w+\s*:\s*(\w+)/);
        if (concept && concept[1] !== 'Enum' && !available.includes(concept[1])) {
            issues.push(
                tokenIssue(
                    'error',
                    index,
                    line,
                    concept[1],
                    `Unknown primitive type '${concept[1]}' — expected ${available.join(', ')} or Enum${nameSuggestionSuffix(concept[1], available) || '.'}`,
                    diagnosticCodes.unknownPrimitiveType,
                ),
            );
        }

        const authorize = trimmed.match(/^authorize\s+(.*)$/);
        if (authorize) {
            authorizeIndent = indentOf(line);
            for (const name of policyNames(authorize[1])) {
                if (!policies.has(name)) {
                    issues.push(
                        tokenIssue(
                            'warning',
                            index,
                            line,
                            name,
                            `Unknown policy '${name}' — declare it with 'policy ${name}'${nameSuggestionSuffix(name, policies) || '.'}`,
                            diagnosticCodes.unknownPolicy,
                        ),
                    );
                }
            }
        }

        const reactsOn = trimmed.match(/^on\s+([A-Z]\w*)\s*$/);
        if (reactsOn) checkEvent(index, line, reactsOn[1]);

        const produces = trimmed.match(/^produces\s+([A-Z]\w*)\s*$/);
        if (produces && !analysis.operationProductionLines?.has(index)) checkEvent(index, line, produces[1]);

        if (/^produces\s+when\b/.test(trimmed) && !analysis.operationProductionLines?.has(index)) {
            for (let next = index + 1; next < lines.length; next++) {
                const candidate = lines[next];
                if (fences[next] || candidate.trim().length === 0) continue;
                if (indentOf(candidate) > indentOf(line)) {
                    const name = candidate.trim().match(/^([A-Z]\w*)\s*$/);
                    if (name) checkEvent(next, candidate, name[1]);
                }
                break;
            }
        }

        const uniqueEvent = trimmed.match(/^unique\s+event\s+([A-Z]\w*)/);
        if (uniqueEvent) checkEvent(index, line, uniqueEvent[1]);

        const uniqueProperty = trimmed.match(/^unique\s+[a-z_]\w*\s+on\s+([A-Z]\w*)/);
        if (uniqueProperty) checkEvent(index, line, uniqueProperty[1]);

        // Every $identity. path must name a member of the caller; anything after 'claims.' is a claim name.
        // A bare $identity is left to the compilers, which see it only where an expression is expected.
        for (const path of line.match(/\$identity\.[\w.]+/g) ?? []) {
            const member = path.substring('$identity.'.length).split('.')[0];
            const knownIdentity = [...identityProperties, ...(analysis.identityDetails ?? []).map(detail => detail.name)];
            if (!knownIdentity.includes(member)) {
                issues.push(tokenIssue('warning', index, line, path,
                    `Unknown $identity property '${member}' — expected ${knownIdentity.join(', ')}.`,
                    diagnosticCodes.unknownContextIdentityProperty));
            }
        }

        // Other $context. paths name values CommandContext or QueryContext carries, not calendar members.
        for (const path of calendar?.reads.has(index) ? [] : line.match(/\$context\.[\w.]+/g) ?? []) {
            const segments = path.substring('$context.'.length).split('.');
            // A provide in scope (or the reserved audiences) names the root, so it is not unknown.
            if (!contextRoots.includes(segments[0]) && segments[0] !== 'audiences' && !providedValueAt(lines, index, segments[0])) {
                issues.push(
                    tokenIssue(
                        'warning',
                        index,
                        line,
                        path,
                        `Unknown $context path '${segments.join('.')}' — expected one of ${contextRoots.join(', ')}.`,
                        diagnosticCodes.unknownContextPath,
                    ),
                );
            } else if (
                segments[0] === 'causedBy' &&
                segments.length > 1 &&
                !causedByProperties.includes(segments[1])
            ) {
                issues.push(
                    tokenIssue(
                        'warning',
                        index,
                        line,
                        path,
                        `Unknown $context.causedBy property '${segments[1]}' — expected ${causedByProperties.join(', ')}.`,
                        diagnosticCodes.unknownContextCausedByProperty,
                    ),
                );
            } else if (
                segments[0] === 'identity' &&
                segments.length > 1 &&
                !identityProperties.includes(segments[1])
            ) {
                issues.push(
                    tokenIssue(
                        'warning',
                        index,
                        line,
                        path,
                        `Unknown $context.identity property '${segments[1]}' — expected ${identityProperties.join(', ')}.`,
                        diagnosticCodes.unknownContextIdentityProperty,
                    ),
                );
            }
        }
    }

    issues.push(...validateEventContextPaths(lines, fences));
    issues.push(...validateInlineEvents(lines, symbols, application, analysis.operationProductionLines));

    const fenceLines = lines
        .map((line, index) => ({ line, index }))
        .filter(({ line }) => /^\s*```(?:[a-z]+)?\s*$/.test(line));
    if (fenceLines.length % 2 === 1) {
        const last = fenceLines[fenceLines.length - 1];
        issues.push(
            issue(
                'error',
                last.index,
                1,
                last.line.length + 1,
                'Unclosed inline code block — expected a closing ``` line.',
                diagnosticCodes.unclosedCodeBlock,
            ),
        );
    }

    return issues.filter(issue => issue.code !== diagnosticCodes.unknownType || !compilerMemberTypeLines.has(issue.line));
}

// This is advice, not a semantic default: accepting the typed workspace repair changes routing.
function validateProductionDestinations(lines: string[], symbols: DocumentSymbols): ValidationIssue[] {
    const issues: ValidationIssue[] = [];
    lines = eventAnalysisSource(lines);
    for (const command of symbols.commands) {
        const identifiers = command.properties.filter(property => property.isIdentifier && !propertyTypeReference(property).isOptional && !propertyTypeReference(property).isCollection);
        if (identifiers.length !== 1) continue;
        for (const production of command.produces ?? []) {
            if (production.inline || production.conditional || production.target !== undefined) continue;
            const line = production.line;
            issues.push(issue('information', line, indentOf(lines[line]) + 1, lines[line].trim().length,
                `Plain 'produces ${production.name}' omits its destination — use 'for ${identifiers[0].name}' to explicitly select the command's identifier.`,
                diagnosticCodes.omittedProductionDestination));
        }
    }
    return issues;
}

// Inside a module or feature an import names files, and a quoted import anywhere has the compiler's shape.
function validateImport(lines: string[], fences: boolean[], index: number): ValidationIssue | undefined {
    const line = lines[index];
    const trimmed = line.trim().replace(/\s*\/\/.*$/, '');
    if (!/^import\b/.test(trimmed) || fileImportOn(line, index)) return undefined;
    const indent = indentOf(line);
    const inBody = indent > 0 && ['module', 'feature'].includes(enclosingChain(lines, fences, index, indent)[0]);
    if (!inBody && !isFileImportLine(line)) return undefined;
    return issue(
        'error',
        index,
        indent + 1,
        trimmed.length,
        `Invalid import '${trimmed}' — inside a module or feature, import names files: 'import "<path or glob>"'.`,
        diagnosticCodes.invalidFileImport,
    );
}

// A mapping target: the first word of a mapping line, after the keyword that opens it if there is one.
const mappingTarget = /^(?:(?:increment|decrement|count|clear|remove|add|subtract|set\s+once|set)\s+)?@?([$\w.]+)(?=\s|=|$)/;

// The dynamic key sources Chronicle resolves in a mapping target; any other is kept as the literal key text.
const resolvedKeySources = new Set(['eventContext', 'eventContent', 'causedBy']);
const causedByMembers = new Set(['subject', 'name', 'userName']);

// Every $eventContext.<path> - in an expression or as the dynamic key of a mapping target - checked against the
// event-context catalog the way the compiler checks it (Parsing/EventContextPathValidator.cs).
export function validateEventContextPaths(lines: string[], fences: boolean[]): ValidationIssue[] {
    const issues: ValidationIssue[] = [];
    const names = (members: readonly { name: string }[]) => members.map((member) => member.name).join(', ');

    for (let index = 0; index < lines.length; index++) {
        const line = lines[index];
        if (fences[index]) continue;

        for (const match of line.matchAll(/(\.)?\$eventContext((?:\.(?:\w+(?:\(\))?)?)*)/g)) {
            const token = match[0].substring(match[1]?.length ?? 0);
            const written = match[2];
            if (written.length === 0) {
                // A bare $eventContext names nothing only as a dynamic key; in an expression the compiler rejects it as invalid.
                if (match[1]) {
                    issues.push(issue('error', index, (match.index ?? 0) + 2, token.length, `'$eventContext' names no member - expected one of ${names(resolveEventContextPath('').expected)}.`, diagnosticCodes.missingEventContextPath));
                }
                continue;
            }

            const path = written.substring(1);
            const resolution = resolveEventContextPath(path);
            const column = (match.index ?? 0) + (match[1]?.length ?? 0) + 1;
            switch (resolution.status) {
                case 'missing':
                    issues.push(issue('error', index, column, token.length, `'$eventContext.${path}' names no member - expected one of ${names(resolution.expected)}.`, diagnosticCodes.missingEventContextPath));
                    break;
                case 'unknownMember':
                    issues.push(issue('warning', index, column, token.length, `Unknown event context member '${resolution.segment}' in '$eventContext.${path}' - expected one of ${names(resolution.expected)}.`, diagnosticCodes.unknownEventContextMember));
                    break;
                case 'unknownSubPath': {
                    const has = resolution.expected.length === 0 ? 'no members to address' : `members ${names(resolution.expected)}`;
                    issues.push(issue('warning', index, column, token.length, `Unknown event context path '$eventContext.${path}' - '${resolution.member?.name}' (${resolution.member?.type}) has ${has}.`, diagnosticCodes.unknownEventContextPath));
                    break;
                }
                case 'belowCollection':
                    issues.push(issue('error', index, column, token.length, `'$eventContext.${path}' cannot resolve - '${resolution.member?.name}' is a collection (${resolution.member?.type}) and cannot be addressed below.`, diagnosticCodes.eventContextPathBelowCollection));
                    break;
            }
        }

        // $eventContext, $eventContent and $causedBy resolve in a dynamic key; any other $ source is kept as the literal key text.
        const target = line.trim().match(mappingTarget)?.[1];
        const key = target?.match(/\.\$(\w+)((?:\.[\w.]*)?)$/);
        const source = key?.[1];
        if (target && source && !resolvedKeySources.has(source)) {
            issues.push(tokenIssue('warning', index, line, target, `Dynamic dictionary key '$${source}' in '${target}' is never resolved - only '$eventContext.<path>', '$eventContent.<path>' and '$causedBy.<member>' are, so the literal text '$${source}' becomes the key.`, diagnosticCodes.unresolvedDynamicKeySource));
        } else if (target && source === 'eventContent' && (key![2].length < 2 || key![2].split('.').slice(1).some((segment) => segment.length === 0))) {
            issues.push(tokenIssue('error', index, line, target, `'$eventContent' in '${target}' names no event property - write '<property>.$eventContent.<event property>'.`, diagnosticCodes.invalidDynamicKey));
        } else if (target && source === 'causedBy' && !causedByMembers.has(key![2].substring(1))) {
            issues.push(tokenIssue('error', index, line, target, `'$causedBy' in '${target}' must name one of subject, name, userName - write '<property>.$causedBy.subject'.`, diagnosticCodes.invalidDynamicKey));
        }
        if (target && /^remove\s/.test(line.trim()) && !/^remove\s+(?:with|via)\b/.test(line.trim()) && !target.includes('.$')) {
            issues.push(tokenIssue('error', index, line, target, `'remove ${target}' names no dictionary entry - the target must end in a dynamic key, such as '${target}.$eventContent.<event property>'.`, diagnosticCodes.removeKeyWithoutDynamicKey));
        }
        if (target && /^clear\s/.test(line.trim()) && !/^clear\s+with\b/.test(line.trim()) && target.includes('.$')) {
            issues.push(tokenIssue('error', index, line, target, `'clear ${target}' would keep the dictionary entry with no value - write 'remove ${target}' to delete the entry.`, diagnosticCodes.clearDynamicKey));
        }
    }

    return issues;
}
