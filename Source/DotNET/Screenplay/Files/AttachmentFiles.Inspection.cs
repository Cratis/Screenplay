// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Microsoft.Win32.SafeHandles;

namespace Cratis.Screenplay.Files;

public static partial class AttachmentFiles
{
    // The parsed asset key has no rooted, dot or decoded segments. Enumerate each directory so an
    // exact spelling is required even on filesystems that otherwise resolve a name case-insensitively.
    internal static string? AssetRefusal(string root, string key, long maximumBytes)
    {
        try
        {
            var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
            var refusal = InspectSegment(path);
            if (refusal is not null) return refusal.Reason;

            foreach (var segment in key.Split('/'))
            {
                if (!Directory.Exists(path)) return "is missing";
                var entry = ExactEntry(path, segment, out var caseMismatch);
                if (entry is null) return caseMismatch ? "does not match the file or directory name's case" : "is missing";
                path = entry;
                refusal = InspectSegment(path);
                if (refusal is not null) return refusal.Reason;
            }

            return AssetFileRefusal(path, maximumBytes);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Refusal.CannotInspect.Reason;
        }
    }

    static string? ExactEntry(string directory, string segment, out bool caseMismatch)
    {
        caseMismatch = false;
        foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
        {
            var name = Path.GetFileName(entry);
            if (string.Equals(name, segment, StringComparison.Ordinal)) return entry;
            caseMismatch |= string.Equals(name, segment, StringComparison.OrdinalIgnoreCase);
        }
        return null;
    }

    static string? AssetFileRefusal(string path, long maximumBytes)
    {
        var file = new FileInfo(path);
        var attributes = file.Attributes;
        if (attributes.HasFlag(FileAttributes.Directory) || attributes.HasFlag(FileAttributes.Device) || attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return Refusal.NotRegularFile.Reason;
        }

        return IsRegularFile(path) switch
        {
            null => "cannot verify the file type on this platform",
            false => Refusal.NotRegularFile.Reason,
            true when file.Length > maximumBytes => "exceeds the 5 MiB per-file limit",
            _ => null
        };
    }

    static string? InspectPath(AttachmentRoot root, string key, out Refusal? refusal)
    {
        refusal = root.Inspect();
        if (refusal is not null) return null;

        var path = root.FullPath;
        foreach (var segment in key.Split('/'))
        {
            path = Path.Combine(path, segment);
            refusal = InspectSegment(path);
            if (refusal is not null) return null;
        }

        path = Path.GetFullPath(path);
        if (IsWithinRoot(root, path)) return path;

        refusal = new(DiagnosticCodes.AttachmentPathRefused, "is outside the model root");
        return null;
    }

    static bool IsWithinRoot(AttachmentRoot root, string path) =>
        path.StartsWith(root.FullPath.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    static Refusal? InspectSegment(string path)
    {
        try
        {
            return File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)
                ? new(DiagnosticCodes.AttachmentLinkRefused, "crosses a symbolic link or reparse point")
                : null;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new(DiagnosticCodes.AttachmentMissing, "is missing");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Refusal.CannotInspect;
        }
    }

    static bool HasLink(string root, string key)
    {
        if (File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint))
        {
            return true;
        }

        var current = root;
        foreach (var segment in key.Split('/'))
        {
            current = Path.Combine(current, segment);
            if (File.GetAttributes(current).HasFlag(FileAttributes.ReparsePoint))
            {
                return true;
            }
        }

        return false;
    }

    sealed record WindowsAttachmentRoot(SafeFileHandle? Handle, string? FinalPath, bool IsLink);

    sealed record AttachmentRoot(string FullPath, SafeFileHandle? UnixHandle, WindowsAttachmentRoot Windows)
    {
        public Refusal? Inspect()
        {
            try
            {
                if (Windows.IsLink || File.GetAttributes(FullPath).HasFlag(FileAttributes.ReparsePoint))
                {
                    return new(DiagnosticCodes.AttachmentLinkRefused, "has a symbolic-link or reparse-point model root");
                }

                return OperatingSystem.IsWindows() && Windows.Handle is null ? Refusal.CannotInspect : null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return Refusal.CannotInspect;
            }
        }
    }
}
