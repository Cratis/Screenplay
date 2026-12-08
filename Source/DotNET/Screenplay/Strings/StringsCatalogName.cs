// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings;

/// <summary>
/// Splits the file name shared by discovered strings files and in-memory catalogs.
/// </summary>
internal static class StringsCatalogName
{
    internal static (string BaseName, string? Locale) Split(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        var separator = name.LastIndexOf('.');
        return separator == -1 ? (name, null) : (name[..separator], name[(separator + 1)..]);
    }
}
