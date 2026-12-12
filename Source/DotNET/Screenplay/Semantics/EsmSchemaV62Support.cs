// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Declares the language and semantic version pairs of ESM schema v62, which adds clock mapping sources.
/// </summary>
public static class EsmSchemaV62Support
{
    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV61Support.LanguageVersions, LanguageVersion.V62];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV61Support.SemanticVersions, SemanticVersion.V62];

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV61Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == LanguageVersion.V62 && semanticVersion == SemanticVersion.V62);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <exception cref="InvalidSemanticContract"></exception>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (!Supports(languageVersion, semanticVersion)) throw new InvalidSemanticContract($"The ESM schema-v62 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        SemanticClockUsage.UsesMappings(application)
            ? (LanguageVersion.V62, SemanticVersion.V62)
            : EsmSchemaV61Support.SelectBoundVersions(application);
}
