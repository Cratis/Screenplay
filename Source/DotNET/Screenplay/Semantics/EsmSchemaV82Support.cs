// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>Declares the version pairs of ESM schema v82, which admits update-only projection handlers.</summary>
public static class EsmSchemaV82Support
{
    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV81Support.LanguageVersions, LanguageVersion.V82];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV81Support.SemanticVersions, SemanticVersion.V82];

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV81Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == LanguageVersion.V82 && semanticVersion == SemanticVersion.V82);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (!Supports(languageVersion, semanticVersion)) throw new InvalidSemanticContract($"The ESM schema-v82 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        UsesUpdateOnlyHandlers(application)
            ? (LanguageVersion.V82, SemanticVersion.V82)
            : EsmSchemaV81Support.SelectBoundVersions(application);

    internal static bool UsesUpdateOnlyHandlers(SemanticApplication application) =>
        SemanticModelValidator.SlicesOf(application)
            .Any(slice => slice.Projections.Any(projection => projection.Scope is { } scope && scope.From.Any(from => from.UpdateOnly)));
}
