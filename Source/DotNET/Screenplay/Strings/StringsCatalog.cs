// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings;

/// <summary>
/// Represents a <c>.strings</c> catalog supplied by a caller, without reading the file system.
/// </summary>
/// <param name="Path">The path used to identify the catalog and group it with its translations.</param>
/// <param name="Content">The text of the catalog.</param>
public record StringsCatalog(string Path, string Content)
{
    /// <summary>
    /// Gets the file name without its locale segment and <c>.strings</c> extension.
    /// </summary>
    public string BaseName => StringsCatalogName.Split(NormalizedPath).BaseName;

    /// <summary>
    /// Gets the locale from the catalog name, or <c>null</c> when it has no locale segment.
    /// </summary>
    public string? Locale => StringsCatalogName.Split(NormalizedPath).Locale;

    internal string Directory
    {
        get
        {
            var path = NormalizedPath;
            return path[..(path.LastIndexOf('/') + 1)];
        }
    }

    string NormalizedPath => Path.Replace('\\', '/');
}
