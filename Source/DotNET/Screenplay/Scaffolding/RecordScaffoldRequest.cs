// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace Cratis.Screenplay.Scaffolding;

/// <summary>
/// What <c language="text">cratis screenplay scaffold records</c> was asked to write.
/// </summary>
/// <param name="Name">The record name.</param>
/// <param name="Properties">The record's properties, in order.</param>
/// <param name="Module">The module that receives the declarations.</param>
/// <param name="Feature">The feature that receives the slices.</param>
/// <param name="Plural">The plural of the record name.</param>
/// <param name="Slices">The slices to write, from <see cref="RecordScaffoldRequest.AllSlices"/>.</param>
/// <param name="Search">The properties the optional search query filters on.</param>
/// <param name="References">The existing records this one points at.</param>
public sealed partial record RecordScaffoldRequest(
    string Name,
    IReadOnlyList<RecordScaffoldProperty> Properties,
    string Module,
    string Feature,
    string Plural,
    IReadOnlyCollection<string> Slices,
    IReadOnlyList<string> Search,
    IReadOnlyList<string> References)
{
    /// <summary>
    /// The primitive types a property can have.
    /// </summary>
    public static ImmutableArray<string> Primitives { get; } = ["String", "Int", "Decimal", "Bool", "Date", "DateTime", "Uuid"];

    /// <summary>
    /// The slices that can be written, in the order they are generated.
    /// </summary>
    public static ImmutableArray<string> AllSlices { get; } = ["add", "edit", "remove", "list", "screen"];

    [GeneratedRegex("^[A-Z][A-Za-z0-9]*$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex RecordName { get; }

    [GeneratedRegex("^[a-z][A-Za-z0-9]*$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex PropertyName { get; }

    /// <summary>
    /// Gets the camel-case name of the identifier property each reference adds.
    /// </summary>
    /// <param name="reference">The referenced record.</param>
    /// <returns>The property name, such as <c language="text">roomTypeId</c>.</returns>
    public static string ReferenceProperty(string reference) => $"{char.ToLowerInvariant(reference[0])}{reference[1..]}Id";

    /// <summary>
    /// Creates a request from author input, refusing anything the generator cannot write.
    /// </summary>
    /// <param name="name">The Pascal-case record name.</param>
    /// <param name="properties">The properties as <c>name:Type</c> tokens.</param>
    /// <param name="references">The existing records to point at.</param>
    /// <param name="search">The properties to filter on.</param>
    /// <param name="slices">The slices to generate, or an empty list to generate all slices.</param>
    /// <param name="module">The module name, or <see langword="null"/> to use the plural.</param>
    /// <param name="feature">The feature name, or <see langword="null"/> to use the plural.</param>
    /// <param name="plural">The plural, or <see langword="null"/> to derive it from the record name.</param>
    /// <param name="request">The request when the input is valid.</param>
    /// <param name="error">The first thing wrong with the input otherwise.</param>
    /// <returns><see langword="true"/> when the input is valid.</returns>
    public static bool TryCreate(
        string name,
        IReadOnlyList<string> properties,
        IReadOnlyList<string> references,
        IReadOnlyList<string> search,
        IReadOnlyList<string> slices,
        string? module,
        string? feature,
        string? plural,
        out RecordScaffoldRequest request,
        out string error)
    {
        request = null!;
        if (!RecordName.IsMatch(name))
        {
            error = $"'{name}' is not a record name: use PascalCase letters and digits, such as Room.";
            return false;
        }

        var members = new List<RecordScaffoldProperty>();
        foreach (var token in properties)
        {
            var parts = token.Split(':');
            if (parts.Length != 2 || parts[1].Length == 0 || !PropertyName.IsMatch(parts[0]))
            {
                error = $"'{token}' is not name:Type; the name starts with a lowercase letter, such as capacity:Int.";
                return false;
            }

            if (parts[0].EndsWith('?') || parts[1].EndsWith('?'))
            {
                error = $"'{token}' is optional; optional properties are not scaffolded yet. Add the property by hand afterwards.";
                return false;
            }

            if (string.Equals(parts[0], "id", StringComparison.Ordinal))
            {
                error = "'id' is reserved for the identifier the scaffold generates.";
                return false;
            }

            if (members.Exists(property => string.Equals(property.Name, parts[0], StringComparison.Ordinal)))
            {
                error = $"Property '{parts[0]}' is listed twice.";
                return false;
            }

            members.Add(new(parts[0], parts[1]));
        }

        if (members.Count == 0)
        {
            error = "At least one property is required, such as name:String.";
            return false;
        }

        foreach (var reference in references)
        {
            var property = reference.Length == 0 ? string.Empty : ReferenceProperty(reference);
            if (!RecordName.IsMatch(reference) || members.Exists(existing => string.Equals(existing.Name, property, StringComparison.Ordinal)))
            {
                error = $"'{reference}' is not a record name, or its property '{property}' is already listed.";
                return false;
            }
        }

        plural ??= Pluralize(name);
        if (slices.Count == 0) slices = AllSlices;
        var unknownSlice = slices.FirstOrDefault(slice => !AllSlices.Contains(slice, StringComparer.Ordinal));
        if (unknownSlice is not null || !slices.Contains("add", StringComparer.Ordinal) || !slices.Contains("list", StringComparer.Ordinal) || !slices.Contains("screen", StringComparer.Ordinal))
        {
            error = unknownSlice is null
                ? "--slices must include add, list and screen; a command with no screen action has no UI issuer."
                : $"'{unknownSlice}' is not a slice; choose from {string.Join(", ", AllSlices)}.";
            return false;
        }

        var searchable = members.Select(property => property.Name).Concat(references.Select(ReferenceProperty)).ToArray();
        var unknownSearch = search.FirstOrDefault(property => !searchable.Contains(property, StringComparer.Ordinal));
        if (unknownSearch is not null)
        {
            error = $"--search names '{unknownSearch}', which is not a property of {name}.";
            return false;
        }

        request = new(name, members, module ?? plural, feature ?? plural, plural, new HashSet<string>(slices, StringComparer.Ordinal), search, references);
        error = string.Empty;
        return true;
    }

    /// <summary>
    /// Gets the plural of a record name with a simple English rule.
    /// </summary>
    /// <param name="name">The record name.</param>
    /// <returns>The plural.</returns>
    public static string Pluralize(string name)
    {
        if (name.EndsWith('y') && name.Length > 1 && !"aeiou".Contains(char.ToLowerInvariant(name[^2]), StringComparison.Ordinal)) return $"{name[..^1]}ies";
        if (name.EndsWith('s') || name.EndsWith('x') || name.EndsWith("ch", StringComparison.Ordinal) || name.EndsWith("sh", StringComparison.Ordinal)) return $"{name}es";
        return $"{name}s";
    }
}
