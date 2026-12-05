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
    /// <summary>
    /// The shape of a language tag a <c>.strings</c> file name can carry: a language subtag followed by
    /// hyphen separated subtags. It is the shape a renderer accepts for a catalog locale.
    /// </summary>
    internal const string TagPattern = "[A-Za-z]{2,8}(?:-[A-Za-z0-9]{2,8})*";

    internal static bool IsDeclaration(string content) =>
        content.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Take(2).SequenceEqual(["default", "locale"], StringComparer.Ordinal);

    internal static DefaultLocaleSyntax? Parse(ParserContext context, SourceLine line)
    {
        var match = DeclarationRegex().Match(line.Content);
        context.SkipBlock(line.Indent);
        return match.Success ? new(match.Groups[1].Value, line.Location) : null;
    }

    [GeneratedRegex(@"^default\s+locale\s+(" + TagPattern + ")$", RegexOptions.NonBacktracking)]
    private static partial Regex DeclarationRegex();
}
