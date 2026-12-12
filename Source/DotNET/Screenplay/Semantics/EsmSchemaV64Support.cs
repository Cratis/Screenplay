// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Declares the language and semantic version pairs of ESM schema v64, which adds the refusal message of a protected command read.
/// </summary>
public static class EsmSchemaV64Support
{
    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV63Support.LanguageVersions, LanguageVersion.V64];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV63Support.SemanticVersions, SemanticVersion.V64];

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV63Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == LanguageVersion.V64 && semanticVersion == SemanticVersion.V64);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <exception cref="InvalidSemanticContract"></exception>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (!Supports(languageVersion, semanticVersion)) throw new InvalidSemanticContract($"The ESM schema-v63 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        UsesReadMessages(application)
            ? (LanguageVersion.V64, SemanticVersion.V64)
            : EsmSchemaV63Support.SelectBoundVersions(application);

    internal static bool UsesReadMessages(SemanticApplication application) =>
        application.Modules.SelectMany(module => module.Features).Any(HasReadMessage);

    static bool HasReadMessage(SemanticFeature feature) =>
        feature.Slices.Any(slice => slice.Commands.Any(command => !command.Reads.IsDefaultOrEmpty && command.Reads.Any(read => read.Message is not null))) ||
        feature.Features.Any(HasReadMessage);
}
