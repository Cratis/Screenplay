// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class QueryComputedFieldParser
{
    internal const string QueryShape = "A computed query field needs a declarative read-model collection query or a keyed query with an optional result";

    internal static QueryComputedFieldSyntax? Parse(ParserContext context, SourceLine line)
    {
        var match = Declaration().Match(line.Content);
        var hasBody = context.TryPeekChild(line.Indent, out _);
        context.SkipBlock(line.Indent);
        if (!match.Success || hasBody)
        {
            context.Error(DiagnosticCodes.InvalidQueryComputedField, "Expected 'compute <field> = days from <date> to <date>' without an indented body", line.Location);
            return null;
        }

        return new(match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value, line.Location);
    }

    [GeneratedRegex(@"^compute\s+([a-z_]\w*)\s*=\s*days\s+from\s+([A-Za-z_]\w*)\s+to\s+([A-Za-z_]\w*)$", RegexOptions.NonBacktracking)]
    private static partial Regex Declaration();
}
