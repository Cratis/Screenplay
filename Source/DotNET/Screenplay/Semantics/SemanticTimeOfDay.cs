// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// The one reading of a time of day: authored <c>HH:mm</c>, <c>HH:mm:ss</c> or <c>HH:mm:ss.f</c> to seven fraction
/// digits, and the canonical <c>HH:mm:ss.fffffff</c>, whose ordinal order is the order of the day.
/// </summary>
internal static partial class SemanticTimeOfDay
{
    internal static bool TryCanonical(string text, out string canonical)
    {
        canonical = string.Empty;
        var match = Authored().Match(text);
        if (!match.Success) return false;

        var seconds = match.Groups["seconds"].Success ? match.Groups["seconds"].Value : "00";
        canonical = $"{match.Groups["hours"].Value}:{match.Groups["minutes"].Value}:{seconds}.{match.Groups["fraction"].Value.PadRight(7, '0')}";
        return true;
    }

    internal static bool IsCanonical(string text) => TryCanonical(text, out var canonical) && canonical == text;

    // [0-9] rather than \d, which takes any Unicode digit; \z rather than $, which takes a trailing newline.
    [GeneratedRegex(@"\A(?<hours>[01][0-9]|2[0-3]):(?<minutes>[0-5][0-9])(:(?<seconds>[0-5][0-9])(\.(?<fraction>[0-9]{1,7}))?)?\z", RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Authored();
}
