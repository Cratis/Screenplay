// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp;

static class McpDiskPaths
{
    internal static bool SameEntry(McpRoot root, string first, string second)
    {
        if (!File.Exists(first) || !File.Exists(second))
        {
            return false;
        }

        var firstName = ActualPath(root, first);
        var secondName = ActualPath(root, second);
        return firstName is not null && string.Equals(firstName, secondName, StringComparison.Ordinal);
    }

    internal static string? ActualPath(McpRoot root, string path)
    {
        var current = root.DirectoryPath;
        if (path == current) return current;

        foreach (var segment in Path.GetRelativePath(current, path).Split(Path.DirectorySeparatorChar))
        {
            var entry = FindEntry(current, segment);
            if (entry is null) return null;
            current = entry;
        }

        return current;
    }

    static string? FindEntry(string parent, string segment)
    {
        McpManagedFiles.CheckExisting(parent);
        if (!Directory.Exists(parent)) return null;

        var name = segment.Normalize();
        var matches = Directory.EnumerateFileSystemEntries(parent)
            .Select(path => (Path: path, Name: Path.GetFileName(path).Normalize()))
            .Where(entry => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToArray();
        var exact = matches.Where(entry => entry.Name == name).Take(2).ToArray();
        if (exact.Length > 1) throw new McpFailure($"RecoveryConflict: entries in '{parent}' normalize to the same name '{segment}'.");
        if (exact.Length == 1) return exact[0].Path;

        return matches.Length == 1 && Path.Exists(Path.Combine(parent, segment)) ? matches[0].Path : null;
    }
}
