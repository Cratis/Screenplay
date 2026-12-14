// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class QueryRowFilterParser
{
    internal static bool IsPredicate(string text) => PredicateStart().IsMatch(text);

    internal static QueryRowFilterSyntax? Parse(ParserContext context, SourceLine line, string text)
    {
        var temporary = ParserContext.ForDiagnostics();
        temporary.SourceOptions = context.SourceOptions;
        temporary.DeferIdentityValidation = true;
        var condition = ConditionParser.ParseQueryRowFilter(temporary, text, line.Location);

        // A caller detail is resolved after composition; keep the condition for identity validation.
        if (condition is not null && temporary.Diagnostics.All(diagnostic => diagnostic.Code == DiagnosticCodes.UnknownContextIdentityProperty))
            return new(condition, line.Location);

        var arithmetic = temporary.Diagnostics.Any(diagnostic => diagnostic.Message.StartsWith("Only the left side of a comparison may add or subtract", StringComparison.Ordinal));
        context.Error(
            arithmetic ? DiagnosticCodes.UnsupportedSemanticSyntax : DiagnosticCodes.InvalidQueryRowFilter,
            arithmetic ? QueryRowFilterValidator.UnsupportedOperands : "Expected 'filter <field> <op> <value>' with ==, !=, <, <=, > or >=",
            line.Location);
        return null;
    }

    [GeneratedRegex(@"^(?:\(|date\s+of\s|[\w.$]+\s*(?:[=!<>+-]|\s+(?:contains|starts\s+with)\s+""))", RegexOptions.NonBacktracking)]
    private static partial Regex PredicateStart();
}
