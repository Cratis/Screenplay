// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Files;

public static partial class AttachmentFiles
{
    /// <summary>Normalizes an authored path for host keys and binder lookup, without accessing the file system.</summary>
    /// <param name="path">The authored file path.</param>
    /// <param name="normalized">The normalized repository-relative key, if valid.</param>
    /// <param name="reason">The reason for refusal, if invalid.</param>
    /// <returns>Whether the path stays within the root.</returns>
    public static bool TryNormalize(string path, out string normalized, out string reason)
    {
        normalized = string.Empty;
        reason = string.Empty;
        var portable = path.Replace('\\', '/');
        if (IsRootedPath(portable))
        {
            reason = "absolute or drive-qualified";
            return false;
        }

        var segments = new List<string>();
        foreach (var segment in portable.Split('/'))
        {
            reason = ApplySegment(segments, segment);
            if (reason.Length != 0) return false;
        }

        if (segments.Count == 0)
        {
            reason = "not a file path";
            return false;
        }

        normalized = string.Join('/', segments);
        return true;
    }

    static string ApplySegment(List<string> segments, string segment)
    {
        if (segment.Length == 0 || string.Equals(segment, ".", StringComparison.Ordinal)) return string.Empty;
        if (segment == "..") return RemoveParentSegment(segments);
        if (!IsPortableSegment(segment)) return "not a portable path";

        segments.Add(segment);
        return string.Empty;
    }

    static string RemoveParentSegment(List<string> segments)
    {
        if (segments.Count == 0) return "outside the model root";

        segments.RemoveAt(segments.Count - 1);
        return string.Empty;
    }

    static bool IsRootedPath(string path) => path.StartsWith('/') || path.StartsWith("~/", StringComparison.Ordinal) ||
        (path.Length >= 2 && char.IsAsciiLetter(path[0]) && path[1] == ':');

    static bool IsPortableSegment(string segment) => !segment.Contains(':') && !segment.Any(char.IsControl) && !IsReservedDeviceName(segment);

    static bool IsReservedDeviceName(string segment)
    {
        var stem = segment.Split('.')[0].TrimEnd(' ');
        return stem.Equals("CON", StringComparison.OrdinalIgnoreCase) || stem.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
            stem.Equals("AUX", StringComparison.OrdinalIgnoreCase) || stem.Equals("NUL", StringComparison.OrdinalIgnoreCase) ||
            (stem.Length == 4 && stem[3] is >= '1' and <= '9' &&
             (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)));
    }
}
