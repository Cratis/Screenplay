// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Diagnostics;

internal static class NameSuggestions
{
    static readonly Dictionary<string, string> _aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Boolean"] = "Bool",
        ["Integer"] = "Int",
        ["Int32"] = "Int",
        ["Guid"] = "Uuid",
        ["Double"] = "Decimal",
        ["Float"] = "Decimal",
        ["Text"] = "String",
        ["Timestamp"] = "DateTime"
    };

    internal static string? Suggest(string name, IEnumerable<string> candidates)
    {
        var available = candidates.ToHashSet(StringComparer.Ordinal);
        if (available.Contains(name)) return null;
        if (_aliases.TryGetValue(name, out var alias) && available.Contains(alias)) return alias;

        var closest = available.Where(candidate => Math.Abs(candidate.Length - name.Length) <= 2)
            .Select(candidate => (Candidate: candidate, Distance: Distance(name, candidate)))
            .Where(entry => entry.Distance <= 2 && entry.Distance * 2 < name.Length)
            .OrderBy(entry => entry.Distance)
            .Take(2)
            .ToArray();
        return closest.Length == 0 || (closest.Length == 2 && closest[0].Distance == closest[1].Distance)
            ? null
            : closest[0].Candidate;
    }

    internal static string Suffix(string name, IEnumerable<string> candidates) =>
        Suggest(name, candidates) is { } replacement ? $"; did you mean '{replacement}'?" : string.Empty;

    static int Distance(string name, string candidate)
    {
        var left = name.ToUpperInvariant();
        var right = candidate.ToUpperInvariant();
        var previous = Enumerable.Range(0, right.Length + 1).ToArray();
        var current = new int[previous.Length];
        for (var row = 0; row < left.Length; row++)
        {
            current[0] = row + 1;
            for (var column = 0; column < right.Length; column++)
            {
                current[column + 1] = Math.Min(Math.Min(current[column] + 1, previous[column + 1] + 1), previous[column] + (left[row] == right[column] ? 0 : 1));
            }

            (current, previous) = (previous, current);
        }

        return previous[^1];
    }
}
