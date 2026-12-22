// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>Parses the application root <c>platform</c> declaration.</summary>
internal static partial class PlatformParser
{
    internal static bool IsDeclaration(string content) =>
        content.StartsWith("platform", StringComparison.Ordinal) && DeclarationPrefixRegex().IsMatch(content);

    internal static PlatformSyntax? Parse(SourceLine line) => DeclarationRegex().Match(line.Content).Groups["preset"].Value switch
    {
        "standard" => new(PlatformPreset.Standard, line.Location),
        "standard-oauth" => new(PlatformPreset.StandardOAuth, line.Location),
        _ => null
    };

    [GeneratedRegex(@"^platform(?:\s|:|\z)", RegexOptions.NonBacktracking)]
    private static partial Regex DeclarationPrefixRegex();

    [GeneratedRegex(@"^platform\s+(?<preset>standard(?:-oauth)?)\z", RegexOptions.NonBacktracking)]
    private static partial Regex DeclarationRegex();
}
