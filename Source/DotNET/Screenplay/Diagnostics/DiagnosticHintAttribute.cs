// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Diagnostics;

/// <summary>
/// Supplies an explanation that helps the author resolve the diagnostic for a diagnostic code.
/// </summary>
/// <param name="text">The guidance text.</param>
[AttributeUsage(AttributeTargets.Field)]
internal sealed class DiagnosticHintAttribute(string text) : Attribute
{
    /// <summary>
    /// Gets the guidance text.
    /// </summary>
    public string Text { get; } = text;
}
