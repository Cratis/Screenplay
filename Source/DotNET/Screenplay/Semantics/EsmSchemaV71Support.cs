// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>Declares the version pairs of ESM schema v71, which adds fixed query row filters.</summary>
public static class EsmSchemaV71Support
{
    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV70Support.LanguageVersions, LanguageVersion.V71];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV70Support.SemanticVersions, SemanticVersion.V71];

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV70Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == LanguageVersion.V71 && semanticVersion == SemanticVersion.V71);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <exception cref="InvalidSemanticContract"></exception>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (!Supports(languageVersion, semanticVersion)) throw new InvalidSemanticContract($"The ESM schema-v71 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        UsesRowFilters(application)
            ? (LanguageVersion.V71, SemanticVersion.V71)
            : EsmSchemaV70Support.SelectBoundVersions(application);

    internal static bool UsesRowFilters(SemanticApplication application) =>
        application.Modules.SelectMany(module => module.Features).Any(HasFilter);

    static bool HasFilter(SemanticFeature feature) =>
        feature.Slices.Any(slice => slice.Queries.Any(query => query.Where is not null)) || feature.Features.Any(HasFilter);
}
