// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Parsing;

/// <summary>Classifies the URL without altering the authored logo image.</summary>
static class NavigationLogoImage
{
    const string AssetPrefix = "/assets/";
    const string Guidance = "Use '/assets/<path>' for a file under the model root's assets folder, or a data: URI.";

    static readonly HashSet<string> _imageExtensions = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".gif", ".svg", ".webp" };

    internal static string? AssetPath(string image, out string? warning)
    {
        warning = null;
        var suffix = image.IndexOfAny(['?', '#']);
        var path = suffix < 0 ? image : image[..suffix];
        if (path.Length == 0 || path.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || path.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!path.StartsWith(AssetPrefix, StringComparison.Ordinal))
        {
            warning = $"This navigation logo image form is not served. {Guidance}";
            return null;
        }

        var segments = path[AssetPrefix.Length..].Split('/');
        if (segments.Any(segment => segment.Length == 0 || segment.StartsWith('.') || segment.Any(IsUnsafe)))
        {
            warning = $"The navigation logo asset path is unsafe. {Guidance}";
            return null;
        }

        var extensionStart = segments[^1].LastIndexOf('.');
        if (extensionStart < 0 || !_imageExtensions.Contains(segments[^1][extensionStart..]))
        {
            warning = $"The navigation logo asset must have a png, jpg, jpeg, gif, svg or webp extension. {Guidance}";
            return null;
        }

        return path[1..];
    }

    static bool IsUnsafe(char character) => character is '\\' or ':' or '%' || char.IsControl(character);
}
