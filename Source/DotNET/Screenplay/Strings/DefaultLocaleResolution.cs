// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Strings;

/// <summary>
/// Represents the default locale of a model and what stood in the way of deciding it.
/// </summary>
/// <param name="Locale">
/// The default locale, spelled as its <c>.strings</c> files spell it when the model declares one, or as the
/// host supplied it when the model is silent. <c>null</c> when neither names one or the declaration is refused.
/// </param>
/// <param name="Diagnostics">The <see cref="Diagnostic">diagnostics</see> that refuse the declaration.</param>
public record DefaultLocaleResolution(string? Locale, IEnumerable<Diagnostic> Diagnostics)
{
    /// <summary>
    /// Gets a value indicating whether the default locale was decided without errors.
    /// </summary>
    public bool Success => !Diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
}
