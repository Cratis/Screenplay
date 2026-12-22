// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Represents the immutable, versioned executable semantic model.
/// </summary>
public sealed record ExecutableSemanticModel
{
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ExecutableSemanticModel, CachedDeprecations> _deprecations = [];

    ExecutableSemanticModel(
        LanguageVersion languageVersion,
        SemanticVersion semanticVersion,
        SemanticRevision revision,
        SemanticApplication application)
    {
        LanguageVersion = languageVersion;
        SemanticVersion = semanticVersion;
        Revision = revision;
        Application = application;
    }

    /// <summary>
    /// Gets the source language version.
    /// </summary>
    public LanguageVersion LanguageVersion { get; }

    /// <summary>
    /// Gets the portable execution semantic version.
    /// </summary>
    public SemanticVersion SemanticVersion { get; }

    /// <summary>
    /// Gets the deterministic revision over canonical semantic content, excluding this revision field.
    /// </summary>
    public SemanticRevision Revision { get; }

    /// <summary>
    /// Gets the semantic application graph.
    /// </summary>
    public SemanticApplication Application { get; }

    /// <summary>
    /// Gets deprecation warnings for legacy projection transition cardinalities. ESM has no source locations;
    /// these model-level diagnostics point at the beginning of the document.
    /// </summary>
    /// <remarks>Only flat projection transitions carry these cardinalities. Query cardinality is unaffected.</remarks>
    public ImmutableArray<Diagnostic> DeprecationDiagnostics => _deprecations.GetValue(this, static model => new CachedDeprecations(
    [
        .. model.Application.Modules.SelectMany(module => module.Features).SelectMany(AllSlices)
            .SelectMany(slice => slice.Projections)
            .SelectMany(projection => projection.Transitions
                .Where(transition => transition.AffectedInstance.Cardinality is AffectedInstanceCardinality.ZeroOrOne or AffectedInstanceCardinality.Many)
                .Select(transition => Diagnostic.Warning(
                    DiagnosticCodes.DeprecatedProjectionTransitionCardinality,
                    $"Projection '{projection.Name}' event contract '{transition.EventContract}' uses deprecated affected-instance cardinality '{transition.AffectedInstance.Cardinality}' on a transition; Chronicle routes one key per transition. Use a join for many affected instances.",
                    SourceLocation.Start)))
    ])).Values;

    /// <summary>
    /// Creates a validated model and computes its deterministic revision.
    /// </summary>
    /// <param name="languageVersion">The source language version.</param>
    /// <param name="semanticVersion">The portable execution semantic version.</param>
    /// <param name="application">The application graph.</param>
    /// <returns>The validated executable semantic model.</returns>
    /// <exception cref="InvalidSemanticContract">The model is malformed or contains unresolved references.</exception>
    public static ExecutableSemanticModel Create(
        LanguageVersion languageVersion,
        SemanticVersion semanticVersion,
        SemanticApplication application) => Create(languageVersion, semanticVersion, application, DateTimeOffset.UtcNow.Year);

    /// <summary>
    /// Creates a model using an explicit UTC year for generation support assessment; the year is not serialized.
    /// </summary>
    /// <param name="languageVersion">The source language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <param name="application">The application graph.</param>
    /// <param name="utcAssessmentYear">The UTC year whose complete 100-year horizon is assessed.</param>
    /// <returns>The validated model.</returns>
    public static ExecutableSemanticModel Create(LanguageVersion languageVersion, SemanticVersion semanticVersion, SemanticApplication application, int utcAssessmentYear)
    {
        EsmSchemaV87Support.EnsureSupported(languageVersion, semanticVersion);
        SemanticModelValidator.Validate(application, semanticVersion, utcAssessmentYear);
        return CreateValidated(languageVersion, semanticVersion, application);
    }

    internal static ExecutableSemanticModel CreateValidated(LanguageVersion languageVersion, SemanticVersion semanticVersion, SemanticApplication application)
    {
        var withoutRevision = SemanticModelCanonicalJson.SerializeWithoutRevision(languageVersion, semanticVersion, application);
        var revision = SemanticRevision.Compute(withoutRevision);
        return new(languageVersion, semanticVersion, revision, application);
    }

    static IEnumerable<SemanticSlice> AllSlices(SemanticFeature feature) =>
        feature.Slices.Concat(feature.Features.SelectMany(AllSlices));

    sealed record CachedDeprecations(ImmutableArray<Diagnostic> Values);
}

internal static partial class SemanticModelValidator
{
    static readonly Action<SemanticApplication, SemanticVersion>[] _behaviourValidations =
    [
        ValidateEventSourceVersion,
        ValidateEventLineageVersion,
        ValidateReadModelAbsenceVersion,
        ValidateAutomationVersion,
        ValidateResponseVersion,
        ValidateImplementationAttachmentVersion,
        ValidateLifecycleVersion,
        ValidateClockVersion,
        ValidateGraphVersion,
        ValidateGraphQueryVersion,
        ValidateGraphForEachVersion,
        ValidateGraphCollectVersion,
        ValidateGraphProjectionDeclaringSlices,
    ];

    static readonly Action<SemanticApplication, SemanticVersion>[] _surfaceValidations =
    [
        ValidateAgents,
        ValidateSystems,
        ValidateScreenVersion,
        ValidateFreeScreenVersion,
        ValidateExtensionComponentVersion,
        ValidateAvailabilityVersion,
        ValidateRoleVersion,
        ValidateOperationIdentityVersion,
        ValidateGroupVersion,
        ValidateIdentityVersion,
        ValidateUpdateOnlyVersion,
        ValidateCallerQueryKeysVersion,
        ValidateScreenDialogVersion,
        ValidateSpecificationIdentityVersion,
        ValidateTimeOfDayVersion,
        ValidateStreamIdPrefixVersion,
        ValidateExpectedTagsVersion,
        ValidateProjectionParityVersion,
        ValidateStatePolicyVersion,
        ValidateTextOperatorVersion,
        ValidatePolicyInputVersion,
        ValidateNarrowingVersion,
        ValidateCallerIdentityVersion,
    ];

    public static void Validate(SemanticApplication application, SemanticVersion semanticVersion = default, int? utcAssessmentYear = null) =>
        Validate(application, semanticVersion, utcAssessmentYear, null);

    internal static ImmutableArray<SemanticValidationFailure> Collect(SemanticApplication application, SemanticVersion semanticVersion = default, int? utcAssessmentYear = null)
    {
        var failures = new List<SemanticValidationFailure>();
        try
        {
            Validate(application, semanticVersion, utcAssessmentYear, failures);
        }
        catch (InvalidSemanticContract exception)
        {
            failures.Add(new([], exception.Message));
        }

        return [.. failures];
    }

    static void Validate(SemanticApplication application, SemanticVersion semanticVersion, int? utcAssessmentYear, List<SemanticValidationFailure>? failures)
    {
        if (application is null)
        {
            throw new InvalidSemanticContract("The semantic application cannot be null.");
        }

        var assessmentYear = utcAssessmentYear ?? DateTimeOffset.UtcNow.Year;
        var context = new ValidationContext(semanticVersion == default ? SemanticVersion.V1 : semanticVersion, application, assessmentYear, failures);
        context.RegisterApplication(application);
        if (IsInvalidReactionProductionMode(application, semanticVersion))
        {
            throw new InvalidSemanticContract("Reaction production mode must be atomic and requires ESM v22 or later.");
        }

        ValidateCoreVersions(application, semanticVersion, assessmentYear);
        ValidateFeatureGates(application, semanticVersion);
        ValidateRoutingVersions(application, semanticVersion);
        context.ValidateReferences(application);
        ValidateNumberLiteralsVersion(semanticVersion, context.UsesExactNumberLiterals);
        ValidateBehaviourVersions(application, semanticVersion);
        ValidateSurfaceVersions(application, semanticVersion);
    }

    static void ValidateCoreVersions(SemanticApplication application, SemanticVersion semanticVersion, int assessmentYear)
    {
        SemanticReadModelPropertyOrder.ValidateVersion(application, semanticVersion, assessmentYear);
        ValidateCompositeReadModelKeyVersion(application, semanticVersion);
        ValidateDecisionReadVersion(application, semanticVersion);
        ValidateDateComparisonVersion(application, semanticVersion);
        ValidateUuidComparisonVersion(application, semanticVersion);
        ValidateAcmeAdmissionVersion(application, semanticVersion);
        ValidateAcmeSecondAdmissionVersion(application, semanticVersion);
        ValidateAnonymousPolicyVersion(application, semanticVersion);
        ValidateTypedCaptureKeyVersion(application, semanticVersion);
        ValidateEventSourceCaptureKeyVersion(application, semanticVersion);
        ValidateThenInvocationVersion(application, semanticVersion);
        ValidateHandlerResultV2Version(application, semanticVersion);
        ValidateDescribedHandlerVersion(application, semanticVersion);
        ValidateTextRuleVersion(application, semanticVersion);
        ValidateQueryRejectionVersion(application, semanticVersion);
        ValidateRefusalVersion(application, semanticVersion);
        ValidateRecoverySpecificationVersion(application, semanticVersion);
        ValidateStoredEventNames(application, semanticVersion);
        ValidateGenerationVersion(application, semanticVersion, assessmentYear);
        ValidateComplianceVersion(application, semanticVersion);
        ValidateQueryFilterVersion(application, semanticVersion);
    }

    static void ValidateFeatureGates(SemanticApplication application, SemanticVersion semanticVersion)
    {
        ValidateFeatureVersion(
            SemanticClockUsage.UsesMappings(application),
            semanticVersion,
            SemanticVersion.V62,
            "An ESM v62 model must use a clock mapping source.",
            "Clock mappings require ESM v62 or later.");
        ValidateFeatureVersion(
            EsmSchemaV63Support.UsesQueryTones(application),
            semanticVersion,
            SemanticVersion.V63,
            "An ESM v63 model must use a query tone.",
            "Query tones require ESM v63 or later.");
        ValidateFeatureVersion(
            EsmSchemaV64Support.UsesReadMessages(application),
            semanticVersion,
            SemanticVersion.V64,
            "An ESM v64 model must use a read message.",
            "A reads message requires ESM v64 or later.");
        ValidateFeatureVersion(
            UsesScreenTitleBindings(application),
            semanticVersion,
            SemanticVersion.V65,
            "An ESM v65 model must use a data-bound screen title.",
            "A data-bound screen title requires ESM v65 or later.");
        ValidateFeatureVersion(
            UsesScreenDataFilters(application),
            semanticVersion,
            SemanticVersion.V66,
            "An ESM v66 model must use a constant screen data filter.",
            "Constant screen data filters require ESM v66 or later.");
        ValidateFeatureVersion(
            UsesMembershipQueryFilters(application),
            semanticVersion,
            SemanticVersion.V67,
            "An ESM v67 model must use a query membership filter.",
            "Query membership filters require ESM v67 or later.");
        ValidateLaterFeatureGates(application, semanticVersion);
    }

    static void ValidateLaterFeatureGates(SemanticApplication application, SemanticVersion semanticVersion)
    {
        ValidateFeatureVersion(
            UsesProjectionTemplates(application),
            semanticVersion,
            SemanticVersion.V68,
            "An ESM v68 model must use a projection template.",
            "Projection templates require ESM v68 or later.");
        ValidateFeatureVersion(
            UsesClockValueOffsets(application),
            semanticVersion,
            SemanticVersion.V69,
            "An ESM v69 model must use a clock value offset.",
            "Clock value offsets require ESM v69 or later.");
        ValidateFeatureVersion(
            UsesConditionArithmetic(application),
            semanticVersion,
            SemanticVersion.V70,
            "An ESM v70 model must use condition arithmetic.",
            "Condition arithmetic requires ESM v70 or later.");
        ValidateFeatureVersion(
            EsmSchemaV71Support.UsesRowFilters(application),
            semanticVersion,
            SemanticVersion.V71,
            "An ESM v71 model must use a query row filter.",
            "Query row filters need ESM v71 or later.");
        ValidateFeatureVersion(
            EsmSchemaV72Support.UsesQueryCalendars(application),
            semanticVersion,
            SemanticVersion.V72,
            "An ESM v72 model must use a query calendar.",
            "Query calendars need ESM v72 or later.");
        ValidateFeatureVersion(
            EsmSchemaV73Support.UsesIntervalConstraints(application),
            semanticVersion,
            SemanticVersion.V73,
            "An ESM v73 model must use an interval constraint.",
            "Interval constraints need ESM v73 or later.");
    }

    static void ValidateRoutingVersions(SemanticApplication application, SemanticVersion semanticVersion)
    {
        ValidateEnumMemberNumbersVersion(application, semanticVersion);
        ValidateEventRoutesVersion(application, semanticVersion);
        ValidatePublicEventsVersion(application, semanticVersion);
        ValidateReactionIdentityVersion(application, semanticVersion);
    }

    static void ValidateBehaviourVersions(SemanticApplication application, SemanticVersion semanticVersion) =>
        RunValidations(_behaviourValidations, application, semanticVersion);

    static void ValidateSurfaceVersions(SemanticApplication application, SemanticVersion semanticVersion) =>
        RunValidations(_surfaceValidations, application, semanticVersion);

    static bool IsInvalidReactionProductionMode(SemanticApplication application, SemanticVersion semanticVersion) =>
        application.ReactionProductionMode is { } mode &&
        (mode != SemanticReactionProductionMode.Atomic || !semanticVersion.IsAtLeast(SemanticVersion.V22));

    static void RunValidations(Action<SemanticApplication, SemanticVersion>[] validations, SemanticApplication application, SemanticVersion semanticVersion)
    {
        foreach (var validation in validations)
        {
            validation(application, semanticVersion);
        }
    }

    static void RejectDuplicateRequirementIds(IEnumerable<string?> requirementIds, string owner)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var requirementId in requirementIds.Where(id => id is not null))
        {
            if (!seen.Add(requirementId!))
            {
                throw new InvalidSemanticContract($"{owner} has duplicate validation requirement identities.");
            }
        }
    }

    static IEnumerable<SemanticSlice> AllSlices(SemanticFeature feature) =>
        feature.Slices.Concat(feature.Features.SelectMany(AllSlices));
}
