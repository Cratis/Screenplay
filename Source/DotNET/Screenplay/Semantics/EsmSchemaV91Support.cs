// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>Declares the version pairs of ESM schema v91, which admits day differences computed for query results.</summary>
public static class EsmSchemaV91Support
{
    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV90Support.LanguageVersions, Language];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV90Support.SemanticVersions, Semantic];

    // The one place that states which version admits computed query fields.
    internal static LanguageVersion Language => LanguageVersion.V91;

    internal static SemanticVersion Semantic => SemanticVersion.V91;

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV90Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == Language && semanticVersion == Semantic);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (languageVersion == Language && semanticVersion == Semantic) return;
        if (languageVersion.Major < Language.Major && semanticVersion.Major < Semantic.Major)
        {
            EsmSchemaV90Support.EnsureSupported(languageVersion, semanticVersion);
            return;
        }

        throw new InvalidSemanticContract($"The ESM schema-v91 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        UsesQueryComputedFields(application)
            ? (Language, Semantic)
            : EsmSchemaV90Support.SelectBoundVersions(application);

    internal static bool UsesQueryComputedFields(SemanticApplication application) =>
        application.Modules.SelectMany(module => module.Features).Any(HasComputedField);

    static bool HasComputedField(SemanticFeature feature) =>
        feature.Slices.Any(slice => slice.Queries.Any(query => !query.ComputedFields.IsDefaultOrEmpty)) || feature.Features.Any(HasComputedField);
}
