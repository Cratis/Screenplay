// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Diagnostics;

/// <summary>
/// A valid form or a hint that helps an author resolve a diagnostic.
/// </summary>
/// <param name="Example">The valid form, when available.</param>
/// <param name="Hint">The explanatory hint, when available.</param>
public sealed record DiagnosticGuidance(string? Example, string? Hint)
{
    static readonly Lazy<IReadOnlyDictionary<string, DiagnosticGuidance>> _guidance = new(() => CompilerContractCatalog.Diagnostics
        .Where(fact => fact.Example is not null || fact.Hint is not null)
        .ToDictionary(fact => fact.Code, fact => new DiagnosticGuidance(fact.Example, fact.Hint), StringComparer.Ordinal));

    internal static DiagnosticGuidance IndentedRequirementMessage { get; } = new("require quantity > 0\n  message \"Quantity must be positive\"", null);

    /// <summary>
    /// Looks up the guidance for a diagnostic code.
    /// </summary>
    /// <param name="code">The diagnostic code.</param>
    /// <returns>The guidance, or null if none is published for the code.</returns>
    public static DiagnosticGuidance? For(string code) => _guidance.Value.GetValueOrDefault(code);

    internal static DiagnosticGuidance PrimitiveMemberType(string member, string type) => new(
        $"{member} {type}",
        "Primitive types are Uuid, String, Int, Decimal, Bool, Date, DateTime and Time; declare other types with 'concept <Name> : <Primitive>' or a top-level 'type'.");
}
