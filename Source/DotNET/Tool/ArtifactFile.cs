// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool;

/// <summary>
/// Writes a command's output file so a failed write never leaves half a file in place of the previous one.
/// </summary>
static class ArtifactFile
{
    /// <summary>
    /// Replaces the file with the bytes by writing a uniquely named sibling and moving it over the file; an identical file is left untouched.
    /// </summary>
    /// <param name="path">The file to replace or create.</param>
    /// <param name="bytes">The exact bytes to write.</param>
    internal static void Replace(string path, byte[] bytes)
    {
        if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) return;
        var temporary = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        var created = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (created && File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
