// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>Declares the version pairs of ESM schema v83, which admits caller-sourced query keys and graph query authorization fixtures.</summary>
public static class EsmSchemaV83Support
{
    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV82Support.LanguageVersions, LanguageVersion.V83];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV82Support.SemanticVersions, SemanticVersion.V83];

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV82Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == LanguageVersion.V83 && semanticVersion == SemanticVersion.V83);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (!Supports(languageVersion, semanticVersion)) throw new InvalidSemanticContract($"The ESM schema-v83 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        UsesCallerQueryKeys(application)
            ? (LanguageVersion.V83, SemanticVersion.V83)
            : EsmSchemaV82Support.SelectBoundVersions(application);

    internal static bool UsesCallerQueryKeys(SemanticApplication application) =>
        SemanticModelValidator.SlicesOf(application).Any(slice => slice.Queries.Any(SemanticCallerQueryKeys.HasSource) ||
            slice.Specifications.Any(specification => specification.GivenCaller?.UserName is not null)) ||
        application.GraphSpecifications.Any(specification => specification.GivenCaller is not null || specification.ThenDenied);
}
