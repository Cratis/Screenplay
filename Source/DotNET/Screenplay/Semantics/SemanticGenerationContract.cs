// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticGenerationContract
{
    internal static string DefaultAlphabet => GenerationStrategyCatalog.OptionFor("nanoid", "alphabet").Default!;

    internal static double? Bits(SemanticGeneration? generation) =>
        GenerationEntropy.Bits(generation?.Kind, generation?.Size, generation?.Alphabet, generation?.Count);

    internal static void Validate(SemanticConcept concept, int? utcAssessmentYear = null)
    {
        if (concept.Generation is not { } generation) return;
        if (!AdmitsStrategy(concept, generation.Kind))
        {
            throw new InvalidSemanticContract("Generation requires an admitted strategy and a compatible scalar concept primitive.");
        }

        if (concept.Compliance is not null)
        {
            throw new InvalidSemanticContract("Generation does not admit compliance markers until #616 phase 4.");
        }

        ValidatePhase3Members(generation, utcAssessmentYear ?? DateTimeOffset.UtcNow.Year);
        if (IsPhase3(generation)) return;
        ValidateModifiers(concept.Primitive, generation);
        if (generation.Kind == "uuid" && concept.Primitive == SemanticPrimitiveType.Uuid)
        {
            throw new InvalidSemanticContract("An unmodified Uuid uuid generation must omit the generation member.");
        }
    }

    static bool AdmitsStrategy(SemanticConcept concept, string kind) =>
        GenerationStrategyCatalog.FindEsm(kind) is { Status: GenerationStrategyStatus.Admitted } strategy &&
        concept.Values.IsEmpty && strategy.Primitives.Contains(CatalogPrimitive(concept.Primitive), StringComparer.Ordinal);

    static string CatalogPrimitive(SemanticPrimitiveType primitive) => primitive switch
    {
        SemanticPrimitiveType.Text => "String",
        SemanticPrimitiveType.Uuid => "Uuid",
        SemanticPrimitiveType.WholeNumber => "Int",
        _ => string.Empty
    };

    static void ValidateModifiers(SemanticPrimitiveType primitive, SemanticGeneration generation)
    {
        if (generation.Prefix is { } prefix && !ValidPrefix(generation.Kind, prefix))
        {
            throw new InvalidSemanticContract("Generation prefix is invalid.");
        }

        if (!ModifiersMatch(primitive, generation))
        {
            throw new InvalidSemanticContract("Generation modifiers do not match their strategy or primitive.");
        }

        ValidateStrategyOptions(generation);
    }

    static bool ValidPrefix(string kind, string prefix) =>
        GenerationStrategyCatalog.ValidText(GenerationStrategyCatalog.OptionFor(kind == "typeid" ? "typeid" : "uuid", "prefix"), prefix);

    static bool ModifiersMatch(SemanticPrimitiveType primitive, SemanticGeneration generation) =>
        (generation.Prefix is null || primitive == SemanticPrimitiveType.Text) &&
        CaseMatches(primitive, generation) &&
        (generation.Kind == "nanoid" || generation is { Size: null, Alphabet: null }) &&
        (generation.Kind == "bytes" || generation is { Count: null, Encoding: null });

    static bool CaseMatches(SemanticPrimitiveType primitive, SemanticGeneration generation) =>
        generation.Case is null ||
        (GenerationStrategyCatalog.OptionFor("uuid", "case").Choices.Contains(generation.Case, StringComparer.Ordinal) &&
            GenerationStrategyCatalog.AllowsModifier(generation.Kind, primitive == SemanticPrimitiveType.Text ? "String" : "Uuid", generation.Encoding, "case"));

    static void ValidateStrategyOptions(SemanticGeneration generation)
    {
        switch (generation.Kind)
        {
            case "typeid" when generation.Prefix is null:
                throw new InvalidSemanticContract("TypeID requires its prefix argument (which may be empty).");
            case "nanoid" when !ValidNanoId(generation):
                throw new InvalidSemanticContract("NanoID requires a size of 1..256 and a non-default distinct printable ASCII alphabet when supplied.");
            case "bytes" when !ValidBytes(generation):
                throw new InvalidSemanticContract("Bytes requires a count of 1..512 and base64url, hex or base32 encoding.");
        }
    }

    static bool ValidNanoId(SemanticGeneration generation) =>
        generation.Size is { } size && GenerationStrategyCatalog.InRange(GenerationStrategyCatalog.OptionFor("nanoid", "size"), size) &&
        ValidNanoIdAlphabet(generation.Alphabet);

    static bool ValidNanoIdAlphabet(string? alphabet) =>
        alphabet is null || (alphabet != DefaultAlphabet && GenerationStrategyCatalog.ValidText(GenerationStrategyCatalog.OptionFor("nanoid", "alphabet"), alphabet));

    static bool ValidBytes(SemanticGeneration generation) =>
        generation.Count is { } count && GenerationStrategyCatalog.InRange(GenerationStrategyCatalog.OptionFor("bytes", "count"), count) &&
        generation.Encoding is { } encoding && GenerationStrategyCatalog.OptionFor("bytes", "encoding").Choices.Contains(encoding, StringComparer.Ordinal);

    static bool OneOf(string? value, params string[] choices) => choices.Contains(value, StringComparer.Ordinal);
}
