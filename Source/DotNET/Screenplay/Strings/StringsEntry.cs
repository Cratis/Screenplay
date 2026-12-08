// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings;

/// <summary>
/// Represents a single localized string in a <see cref="StringsFile"/>.
/// </summary>
/// <param name="Key">The dotted key of the string, such as <c>invoices.title</c>.</param>
/// <param name="Value">The value of the string, with <c>{placeholder}</c> tokens kept verbatim.</param>
public record StringsEntry(string Key, string Value) : StringsLine
{
    /// <summary>
    /// Reads the value into its ordered message parts.
    /// </summary>
    /// <returns>The parts of the value; see <see cref="StringsValue.Parse"/>.</returns>
    /// <exception cref="InvalidStringsValue">The value has unbalanced braces, an invalid argument, or an apostrophe directly before an angle bracket.</exception>
    public IReadOnlyList<StringsPart> Parts() => StringsValue.Parse(Value);
}
