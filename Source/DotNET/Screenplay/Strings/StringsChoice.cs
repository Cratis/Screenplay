// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings;

/// <summary>
/// Represents a plural, select, or selectordinal argument in a strings value.
/// </summary>
/// <param name="Name">The argument name or number, without surrounding whitespace.</param>
/// <param name="Kind">The rule for selecting a branch.</param>
/// <param name="Branches">The parsed branch messages keyed by selector, including <c>other</c>.</param>
public record StringsChoice(string Name, StringsChoiceKind Kind, IReadOnlyDictionary<string, IReadOnlyList<StringsPart>> Branches) : StringsPart;
