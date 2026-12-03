// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings;

/// <summary>
/// Represents literal text in a strings value, with its apostrophe quoting removed.
/// </summary>
/// <param name="Text">The text as a reader sees it, such as <c>{</c> for the quoted <c>'{'</c>.</param>
public record StringsText(string Text) : StringsPart;
