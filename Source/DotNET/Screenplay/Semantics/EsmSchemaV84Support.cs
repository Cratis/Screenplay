// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>Declares the version pairs of ESM schema v84, which admits screens opened as dialogs with open-time parameters.</summary>
public static class EsmSchemaV84Support
{
    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV83Support.LanguageVersions, LanguageVersion.V84];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV83Support.SemanticVersions, SemanticVersion.V84];

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV83Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == LanguageVersion.V84 && semanticVersion == SemanticVersion.V84);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (languageVersion == LanguageVersion.V84 && semanticVersion == SemanticVersion.V84) return;
        if (languageVersion.Major < 84 && semanticVersion.Major < 84)
        {
            EsmSchemaV83Support.EnsureSupported(languageVersion, semanticVersion);
            return;
        }

        throw new InvalidSemanticContract($"The ESM schema-v84 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        UsesScreenDialogs(application)
            ? (LanguageVersion.V84, SemanticVersion.V84)
            : EsmSchemaV83Support.SelectBoundVersions(application);

    internal static bool UsesScreenDialogs(SemanticApplication application) =>
        SemanticModelValidator.SlicesOf(application).SelectMany(slice => slice.Screens).Concat(application.Screens)
            .Any(screen => !screen.Navigation.IsDefaultOrEmpty && screen.Navigation.Any(navigation => navigation.Opens == "screen-dialog" || !navigation.Parameters.IsDefaultOrEmpty));
}
