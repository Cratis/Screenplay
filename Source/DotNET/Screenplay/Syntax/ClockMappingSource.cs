// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

internal sealed record ClockMappingSource(ClockOffsetExpressionSyntax Offset, bool DateOf)
{
    internal bool HasSupportedUnit => Offset.Clock != "today" || Offset.Unit == "day" || Offset.Unit == "days";

    internal string ExpectedType => Offset.Clock == "today" || DateOf ? "Date" : "DateTime";

    internal static ClockMappingSource? Read(ExpressionSyntax expression, Func<string, bool> hasProperty)
    {
        if (expression is DateOfExpressionSyntax date)
        {
            return OffsetOf(date.Operand, hasProperty) is { } instant && instant.Clock == "now" ? new(instant, true) : null;
        }
        return OffsetOf(expression, hasProperty) is { } offset ? new(offset, false) : null;
    }

    static ClockOffsetExpressionSyntax? OffsetOf(ExpressionSyntax expression, Func<string, bool> hasProperty) => expression switch
    {
        ClockOffsetExpressionSyntax clock => clock,
        PathExpressionSyntax { Path: "today" or "now" } path when !hasProperty(path.Path) => new ClockOffsetExpressionSyntax(path.Path, 0, "day", path.Location),
        _ => null
    };
}
