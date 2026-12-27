// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>Declares the version pairs of ESM schema v94, which admits recorded read-model property order.</summary>
public static class EsmSchemaV94Support
{
    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV91Support.LanguageVersions, Language];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV91Support.SemanticVersions, Semantic];

    // The one place that states which version admits recorded read-model property order.
    internal static LanguageVersion Language => LanguageVersion.V94;

    internal static SemanticVersion Semantic => SemanticVersion.V94;

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV91Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == Language && semanticVersion == Semantic);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (languageVersion == Language && semanticVersion == Semantic) return;
        if (languageVersion.Major < Language.Major && semanticVersion.Major < Semantic.Major)
        {
            EsmSchemaV91Support.EnsureSupported(languageVersion, semanticVersion);
            return;
        }

        throw new InvalidSemanticContract($"The ESM schema-v94 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        SemanticReadModelPropertyOrder.IsUsed(application)
            ? (Language, Semantic)
            : EsmSchemaV91Support.SelectBoundVersions(application);
}
