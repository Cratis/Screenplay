// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses the application root <c>default locale</c> declaration (decision 0172).
/// </summary>
internal static partial class DefaultLocaleParser
{
    const string DeclarationPrefix = @"^default\s+locale";
    const string Language = "(?:[A-Za-z]{2,3}(?:-[A-Za-z]{3}){0,3}|[A-Za-z]{4,8})";
    const string Script = "(?:-[A-Za-z]{4})?";
    const string Region = "(?:-(?:[A-Za-z]{2}|[0-9]{3}))?";
    const string Variants = "(?<variants>(?:-(?:[A-Za-z0-9]{5,8}|[0-9][A-Za-z0-9]{3}))*)";
    const string Extensions = "(?<extensions>(?:-[0-9A-WY-Za-wy-z](?:-[A-Za-z0-9]{2,8})+)*)";
    const string PrivateUse = "[Xx](?:-[A-Za-z0-9]{1,8})+";
    const string TagPattern = "(?:" + Language + Script + Region + Variants + Extensions + "(?:-" + PrivateUse + ")?|" + PrivateUse + ")";

    // The irregular grandfathered tags already fail the grammar. Refuse its regular grandfathered subset too.
    static readonly HashSet<string> _grandfathered = new(StringComparer.OrdinalIgnoreCase)
    {
        "art-lojban", "cel-gaulish", "no-bok", "no-nyn", "zh-guoyu", "zh-hakka", "zh-min", "zh-min-nan", "zh-xiang"
    };

    internal static bool IsDeclaration(string content) =>
        content.StartsWith("default", StringComparison.Ordinal) && DeclarationPrefixRegex().IsMatch(content);

    internal static DefaultLocaleSyntax? Parse(SourceLine line)
    {
        var match = DeclarationRegex().Match(line.Content);
        var tag = match.Groups["tag"].Value;
        return match.Success && !_grandfathered.Contains(tag) && HasUniqueSubtags(match)
            ? new(tag, line.Location)
            : null;
    }

    static bool HasUniqueSubtags(Match match) =>
        AreUnique(Subtags(match.Groups["variants"])) &&
        AreUnique(Subtags(match.Groups["extensions"]).Where(subtag => subtag.Length == 1));

    static string[] Subtags(Group group) => group.Value.Split('-', StringSplitOptions.RemoveEmptyEntries);

    static bool AreUnique(IEnumerable<string> subtags)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return subtags.All(seen.Add);
    }

    [GeneratedRegex(DeclarationPrefix + @"(?:\s|\z)", RegexOptions.NonBacktracking)]
    private static partial Regex DeclarationPrefixRegex();

    [GeneratedRegex(DeclarationPrefix + @"\s+(?<tag>" + TagPattern + @")\z", RegexOptions.NonBacktracking)]
    private static partial Regex DeclarationRegex();
}
