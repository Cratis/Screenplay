// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Declares the language and semantic version pairs of ESM schema v63, which adds server-computed query tones.
/// </summary>
public static class EsmSchemaV63Support
{
    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV62Support.LanguageVersions, LanguageVersion.V63];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV62Support.SemanticVersions, SemanticVersion.V63];

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV62Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == LanguageVersion.V63 && semanticVersion == SemanticVersion.V63);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <exception cref="InvalidSemanticContract"></exception>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (!Supports(languageVersion, semanticVersion)) throw new InvalidSemanticContract($"The ESM schema-v63 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        UsesQueryTones(application)
            ? (LanguageVersion.V63, SemanticVersion.V63)
            : EsmSchemaV62Support.SelectBoundVersions(application);

    internal static bool UsesQueryTones(SemanticApplication application) =>
        application.Modules.SelectMany(module => module.Features).Any(HasTone);

    static bool HasTone(SemanticFeature feature) => feature.Slices.Any(slice => slice.Queries.Any(query => query.Tones is not null)) || feature.Features.Any(HasTone);
}
