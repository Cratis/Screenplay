// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses <c>reaction</c> declarations with the triggers that set them off.
/// </summary>
/// <remarks>
/// A trigger states intent on its own - a clause with no body says the reaction runs when that happens. A
/// <c>file</c> reference or an inline code block is realization metadata a slice gains once it is
/// implemented, never something the author must invent to make the document parse.
/// </remarks>
internal static partial class ReactionParser
{
    /// <summary>
    /// Parses a reaction from its already consumed header line.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to parse in.</param>
    /// <param name="header">The consumed <see cref="SourceLine"/> holding the <c>reaction</c> header.</param>
    /// <returns>The parsed <see cref="ReactionSyntax"/>.</returns>
    public static ReactionSyntax Parse(ParserContext context, SourceLine header)
    {
        var match = HeaderRegex().Match(header.Content);
        if (!match.Success)
        {
            context.Error(DiagnosticCodes.InvalidReactionDeclaration, $"Invalid reaction declaration '{header.Content}' - expected 'reaction <Name>'", header.Location);
        }

        return new ReactionBody(context, match.Groups[1].Value).Parse(header);
    }

    static void RejectMisplacedRefusal(ParserContext context, SourceLine line)
    {
        context.Error(DiagnosticCodes.InvalidRefusalBranch, "A refusal branch belongs inside 'invokes <Command>'.", line.Location);
        context.SkipBlock(line.Indent);
    }

    [GeneratedRegex(@"^reaction\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"^on\s+refused\b(?:$|\s+by\b)", RegexOptions.NonBacktracking)]
    private static partial Regex RefusalPrefixRegex();
}
