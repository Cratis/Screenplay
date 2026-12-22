// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Collections.Immutable;
using System.Reflection;

namespace Cratis.Screenplay.Semantics;

/// <summary>Declares the version pairs of ESM schema v86, which admits the Time of day primitive.</summary>
public static class EsmSchemaV86Support
{
    // The one place that states which version admits the Time primitive.
    internal static LanguageVersion Language => LanguageVersion.V86;

    internal static SemanticVersion Semantic => SemanticVersion.V86;

    /// <summary>Gets the language versions the schema declares.</summary>
    public static ImmutableArray<LanguageVersion> LanguageVersions { get; } = [.. EsmSchemaV85Support.LanguageVersions, Language];

    /// <summary>Gets the semantic versions the schema declares.</summary>
    public static ImmutableArray<SemanticVersion> SemanticVersions { get; } = [.. EsmSchemaV85Support.SemanticVersions, Semantic];

    /// <summary>Gets whether the schema declares a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <returns><c>true</c> when the pair is declared.</returns>
    public static bool Supports(LanguageVersion languageVersion, SemanticVersion semanticVersion) =>
        EsmSchemaV85Support.Supports(languageVersion, semanticVersion) ||
        (languageVersion == Language && semanticVersion == Semantic);

    /// <summary>Throws when the schema does not declare a pair of versions.</summary>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    public static void EnsureSupported(LanguageVersion languageVersion, SemanticVersion semanticVersion)
    {
        if (languageVersion == Language && semanticVersion == Semantic) return;
        if (languageVersion.Major < Language.Major && semanticVersion.Major < Semantic.Major)
        {
            EsmSchemaV85Support.EnsureSupported(languageVersion, semanticVersion);
            return;
        }

        throw new InvalidSemanticContract($"The ESM schema-v86 contract does not declare language version '{languageVersion}' and semantic version '{semanticVersion}'.");
    }

    internal static (LanguageVersion Language, SemanticVersion Semantic)? SelectBoundVersions(SemanticApplication application) =>
        UsesTimeOfDay(application)
            ? (Language, Semantic)
            : EsmSchemaV85Support.SelectBoundVersions(application);

    // A type can be stated in very many places, and a new one must not be able to escape the version gate, so this
    // walks the stored state of the whole application rather than naming positions. Fields, not properties: computed
    // members are not part of the contract.
    internal static bool UsesTimeOfDay(object? node) => node switch
    {
        null or string => false,
        SemanticTypeReference type => type is { Kind: SemanticTypeReferenceKind.Primitive, Primitive: SemanticPrimitiveType.Time },
        SemanticConcept concept => concept.Primitive == SemanticPrimitiveType.Time,
        IEnumerable items => !IsDefaultArray(items) && items.Cast<object?>().Any(UsesTimeOfDay),
        _ => IsContractShape(node.GetType()) && StoredValues(node).Any(UsesTimeOfDay)
    };

    static bool IsDefaultArray(IEnumerable items)
    {
        var type = items.GetType();
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ImmutableArray<>) &&
            (bool)type.GetProperty(nameof(ImmutableArray<object>.IsDefault))!.GetValue(items)!;
    }

    static bool IsContractShape(Type type) =>
        !type.IsEnum && (type.Assembly == typeof(SemanticApplication).Assembly ||
        (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>)));

    static IEnumerable<object?> StoredValues(object node)
    {
        for (var type = node.GetType(); type is not null && type != typeof(object) && type != typeof(ValueType); type = type.BaseType)
        {
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                yield return field.GetValue(node);
            }
        }
    }
}
