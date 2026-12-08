// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Diagnostics;

/// <summary>
/// Supplies a valid form for the author to use for a diagnostic code.
/// </summary>
/// <param name="text">The guidance text.</param>
[AttributeUsage(AttributeTargets.Field)]
internal sealed class DiagnosticExampleAttribute(string text) : Attribute
{
    /// <summary>
    /// Gets the guidance text.
    /// </summary>
    public string Text { get; } = text;
}
