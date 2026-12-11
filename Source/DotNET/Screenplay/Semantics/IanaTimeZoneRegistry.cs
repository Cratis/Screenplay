// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// The embedded, versioned set of IANA time zone ids (canonical zones and backward-compatible links), generated from tzdata.
/// </summary>
internal static class IanaTimeZoneRegistry
{
    const string ResourceName = "Cratis.Screenplay.iana-time-zones.txt";

    static readonly Lazy<(HashSet<string> Ids, string Version)> _registry = new(Load);

    /// <summary>
    /// Gets the tzdata release the registry was generated from.
    /// </summary>
    internal static string Version => _registry.Value.Version;

    /// <summary>
    /// Gets whether an id is in the registry. The match is ordinal and case-sensitive.
    /// </summary>
    /// <param name="id">The candidate id.</param>
    /// <returns><c>true</c> when the registry lists the id.</returns>
    internal static bool Contains(string id) => _registry.Value.Ids.Contains(id);

    static (HashSet<string> Ids, string Version) Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded resource '{ResourceName}' is missing.");
        using var reader = new StreamReader(stream);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var version = string.Empty;
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith("# IANA tzdata ", StringComparison.Ordinal)) version = line["# IANA tzdata ".Length..].Split(':')[0];
            if (line.Length == 0 || line[0] == '#') continue;
            ids.Add(line);
        }

        return (ids, version);
    }
}
