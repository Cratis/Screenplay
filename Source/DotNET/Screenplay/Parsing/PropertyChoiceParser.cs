// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

internal static partial class PropertyChoiceParser
{
    internal static bool Read(ParserContext context, SourceLine line, List<PropertyChoiceSyntax> choices, (string Code, bool Allowed) host)
    {
        if (LineText.FirstWord(line.Content) != "choose") return false;

        var match = Choice().Match(line.Content);
        if (!host.Allowed)
        {
            context.Error(host.Code, "Only a command action item can choose an input", line.Location);
        }
        else if (!match.Success)
        {
            context.Error(host.Code, $"Invalid choice '{line.Content}' - expected 'choose <input> from query <Query> show <field>'", line.Location);
        }
        else if (choices.Exists(choice => choice.Property == match.Groups[1].Value))
        {
            context.Error(host.Code, $"Input '{match.Groups[1].Value}' is already chosen on this host", line.Location);
        }
        else
        {
            choices.Add(new(match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value, line.Location));
        }

        context.SkipBlock(line.Indent);
        return true;
    }

    [GeneratedRegex(@"^choose\s+([A-Za-z_]\w*)\s+from\s+query\s+([A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)\s+show\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex Choice();
}
