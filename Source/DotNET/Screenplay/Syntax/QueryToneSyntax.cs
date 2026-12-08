// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>The status and row emphasis the query returns when a tone case matches.</summary>
public enum QueryTone
{
    /// <summary>A positive outcome.</summary>
    Success,

    /// <summary>An outcome that needs attention.</summary>
    Warning,

    /// <summary>A critical outcome.</summary>
    Danger
}

/// <summary>A query's server-computed status words and row tone.</summary>
/// <param name="Field">The status field name. The companion tone field appends <c>Tone</c>.</param>
/// <param name="Cases">The conditions in first-match order.</param>
/// <param name="Otherwise">The fallback when none of the conditions holds, if authored.</param>
/// <param name="Location">The directive location.</param>
public record QueryToneSyntax(string Field, IEnumerable<QueryToneCaseSyntax> Cases, QueryToneCaseSyntax? Otherwise, SourceLocation Location) : SyntaxNode(Location)
{
    /// <summary>Gets the companion tone field name.</summary>
    public string ToneField => Field + "Tone";
}

/// <summary>One outcome of a query tone.</summary>
/// <param name="Tone">The status severity.</param>
/// <param name="Label">The status words or a <c>$strings</c> reference.</param>
/// <param name="Condition">The condition over the row, or null for the fallback.</param>
/// <param name="Location">The case location.</param>
public record QueryToneCaseSyntax(QueryTone Tone, string Label, ConditionSyntax? Condition, SourceLocation Location) : SyntaxNode(Location);
