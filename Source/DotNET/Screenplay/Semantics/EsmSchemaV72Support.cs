// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>Declares the version pairs of ESM schema v72, which adds query calendars.</summary>
public static class EsmSchemaV72Support
{
    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV71Support.LanguageVersions, LanguageVersion.V72];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV71Support.SemanticVersions, SemanticVersion.V72];

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV71Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == LanguageVersion.V72 && semanticVersion == SemanticVersion.V72);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <exception cref="InvalidSemanticContract"></exception>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (!Supports(languageVersion, semanticVersion)) throw new InvalidSemanticContract($"The ESM schema-v72 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        UsesQueryCalendars(application)
            ? (LanguageVersion.V72, SemanticVersion.V72)
            : EsmSchemaV71Support.SelectBoundVersions(application);

    internal static bool UsesQueryCalendars(SemanticApplication application) =>
        application.Modules.SelectMany(module => module.Features).Any(HasCalendar);

    static bool HasCalendar(SemanticFeature feature) =>
        feature.Slices.Any(slice => slice.Queries.Any(query => query.Calendar is not null)) || feature.Features.Any(HasCalendar);
}
