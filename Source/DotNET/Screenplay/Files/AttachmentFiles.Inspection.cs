// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Microsoft.Win32.SafeHandles;

namespace Cratis.Screenplay.Files;

public static partial class AttachmentFiles
{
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
