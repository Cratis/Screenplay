// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;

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
    /// <param name="expectedRevision">The SHA-256 of the source bytes, when replacing a scanned input.</param>
    /// <param name="operation">The operation the caller can rerun if the scanned input changed.</param>
    /// <exception cref="IOException"></exception>
    internal static void Replace(string path, byte[] bytes, byte[]? expectedRevision = null, string operation = "migration")
    {
        if (expectedRevision is null && IsIdentical(path, bytes)) return;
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

            if (expectedRevision is not null && !HasRevision(path, expectedRevision))
            {
                throw new IOException($"The source changed after it was scanned. Run the {operation} again to use the current source.");
            }

            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (created && File.Exists(temporary)) File.Delete(temporary);
        }
    }

    static bool IsIdentical(string path, byte[] bytes) => File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes);

    static bool HasRevision(string path, byte[] expectedRevision)
    {
        try
        {
            using var source = File.OpenRead(path);
            return SHA256.HashData(source).AsSpan().SequenceEqual(expectedRevision);
        }
        catch (IOException exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
    }
}
