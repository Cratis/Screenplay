// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings;

/// <summary>
/// Represents a <c>{name}</c> placeholder in a strings value, for the consumer to substitute.
/// </summary>
/// <param name="Name">The name of the placeholder, without its braces or surrounding whitespace.</param>
public record StringsPlaceholder(string Name) : StringsPart;
