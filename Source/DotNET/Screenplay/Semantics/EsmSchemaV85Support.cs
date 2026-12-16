// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>Declares the version pairs of ESM schema v85, which admits explicit specification audit identity fixtures.</summary>
public static class EsmSchemaV85Support
{
    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV84Support.LanguageVersions, LanguageVersion.V85];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV84Support.SemanticVersions, SemanticVersion.V85];

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV84Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == LanguageVersion.V85 && semanticVersion == SemanticVersion.V85);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (languageVersion == LanguageVersion.V85 && semanticVersion == SemanticVersion.V85) return;
        if (languageVersion.Major < 85 && semanticVersion.Major < 85)
        {
            EsmSchemaV84Support.EnsureSupported(languageVersion, semanticVersion);
            return;
        }

        throw new InvalidSemanticContract($"The ESM schema-v85 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        UsesAuditIdentityFixtures(application)
            ? (LanguageVersion.V85, SemanticVersion.V85)
            : EsmSchemaV84Support.SelectBoundVersions(application);

    internal static bool UsesAuditIdentityFixtures(SemanticApplication application) =>
        SemanticModelValidator.SlicesOf(application).SelectMany(slice => slice.Specifications)
            .Any(specification => specification.GivenIdentity is not null);
}
