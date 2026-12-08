// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings;

/// <summary>
/// Represents a full-line comment in a <see cref="StringsFile"/>.
/// </summary>
/// <param name="Text">The text following the <c>//</c> marker, without line breaks.</param>
public record StringsComment(string Text) : StringsLine
{
    /// <summary>
    /// Gets the comment text, including any space following the marker.
    /// </summary>
    public string Text
    {
        get;
        init => field = WithoutLineBreak(value);
    }
    = WithoutLineBreak(Text);

    static string WithoutLineBreak(string text) => text.AsSpan().ContainsAny('\r', '\n')
        ? throw new ArgumentException("A strings comment cannot contain a line break.", nameof(text))
        : text;
}
