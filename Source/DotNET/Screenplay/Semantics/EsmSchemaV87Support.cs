// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>Declares the version pairs of ESM schema v87, which admits stream id prefixes.</summary>
public static class EsmSchemaV87Support
{
    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV86Support.LanguageVersions, Language];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV86Support.SemanticVersions, Semantic];

    internal static LanguageVersion Language => LanguageVersion.V87;

    internal static SemanticVersion Semantic => SemanticVersion.V87;

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV86Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == Language && semanticVersion == Semantic);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (languageVersion == Language && semanticVersion == Semantic) return;
        if (languageVersion.Major < Language.Major && semanticVersion.Major < Semantic.Major)
        {
            EsmSchemaV86Support.EnsureSupported(languageVersion, semanticVersion);
            return;
        }

        throw new InvalidSemanticContract($"The ESM schema-v87 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        UsesStreamIdPrefixes(application) ? (Language, Semantic) : EsmSchemaV86Support.SelectBoundVersions(application);

    internal static bool UsesStreamIdPrefixes(SemanticApplication application) =>
        application.EventSources.Any(source => source.Streams.Any(stream => stream.StreamIdPrefix is not null));
}
