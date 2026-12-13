// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Ui;

/// <summary>
/// A toolbar control's picker for a command input.
/// </summary>
/// <param name="Property">The command input supplied by the selected row key.</param>
/// <param name="Query">The list query providing rows.</param>
/// <param name="Show">The row field shown to the user.</param>
public sealed record UiPropertyChoice(string Property, string Query, string Show)
{
    internal static IReadOnlyList<UiPropertyChoice>? Read(IEnumerable<PropertyChoiceSyntax> choices) =>
        choices.Select(choice => new UiPropertyChoice(choice.Property, choice.Query, choice.Show)).ToArray() is { Length: > 0 } authored ? authored : null;
}
