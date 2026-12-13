// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>Declares the version pairs of ESM schema v76, which adds workflow and workflow node identities.</summary>
public static class EsmSchemaV76Support
{
    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV75Support.LanguageVersions, LanguageVersion.V76];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV75Support.SemanticVersions, SemanticVersion.V76];

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV75Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == LanguageVersion.V76 && semanticVersion == SemanticVersion.V76);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (!Supports(languageVersion, semanticVersion)) throw new InvalidSemanticContract($"The ESM schema-v76 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        application.Workflows.IsDefaultOrEmpty
            ? EsmSchemaV75Support.SelectBoundVersions(application)
            : (LanguageVersion.V76, SemanticVersion.V76);
}
