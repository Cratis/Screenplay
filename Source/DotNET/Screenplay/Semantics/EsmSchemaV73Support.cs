// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>Declares the version pairs of ESM schema v73, which adds interval constraints.</summary>
public static class EsmSchemaV73Support
{
    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV72Support.LanguageVersions, LanguageVersion.V73];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV72Support.SemanticVersions, SemanticVersion.V73];

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV72Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == LanguageVersion.V73 && semanticVersion == SemanticVersion.V73);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <exception cref="InvalidSemanticContract"></exception>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (!Supports(languageVersion, semanticVersion)) throw new InvalidSemanticContract($"The ESM schema-v73 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        UsesIntervalConstraints(application)
            ? (LanguageVersion.V73, SemanticVersion.V73)
            : EsmSchemaV72Support.SelectBoundVersions(application);

    internal static bool UsesIntervalConstraints(SemanticApplication application) =>
        application.Modules.SelectMany(module => module.Features).Any(HasIntervalConstraint);

    static bool HasIntervalConstraint(SemanticFeature feature) =>
        feature.Slices.Any(slice => slice.Constraints.Any(constraint => constraint.Kind == SemanticConstraintKind.NonOverlappingInterval)) || feature.Features.Any(HasIntervalConstraint);
}
