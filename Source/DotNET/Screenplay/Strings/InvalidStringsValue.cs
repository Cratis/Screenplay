// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings;

/// <summary>
/// The exception that is thrown when a strings value has unbalanced braces, an invalid argument or an ambiguous apostrophe.
/// </summary>
/// <param name="value">The invalid value.</param>
/// <param name="position">The 0-based position of the error in the value.</param>
/// <param name="reason">What is wrong at that position.</param>
public class InvalidStringsValue(string value, int position, string reason)
    : Exception($"Invalid strings value '{value}' at position {position}: {reason}. Write a literal brace as '{{' or '}}' in apostrophes, and a literal apostrophe as two apostrophes.")
{
    /// <summary>
    /// Gets the 0-based position of the error in the value.
    /// </summary>
    public int Position { get; } = position;

    /// <summary>
    /// Gets what is wrong at <see cref="Position"/>.
    /// </summary>
    public string Reason { get; } = reason;
}
