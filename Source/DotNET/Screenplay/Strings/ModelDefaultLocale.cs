// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Strings;

/// <summary>
/// Decides the default locale of a model from its <c>default locale</c> declaration, the locales its
/// <c>.strings</c> files carry and the default a host supplies (decision 0172).
/// </summary>
/// <remarks>
/// The declaration is authoritative. A host default is used only when the model is silent, and one that
/// disagrees with the declaration is refused rather than silently overridden, so every host of a model
/// arrives at the same default.
/// </remarks>
public static class ModelDefaultLocale
{
    /// <summary>
    /// Decides the default locale against the discovered <c>.strings</c> files of the model.
    /// </summary>
    /// <param name="application">The <see cref="ApplicationSyntax"/> of the model.</param>
    /// <param name="files">The <see cref="StringsFileReference">strings files</see> of the model.</param>
    /// <param name="hostDefault">The default locale the host would use, or <c>null</c> when it has none.</param>
    /// <returns>The <see cref="DefaultLocaleResolution"/>.</returns>
    public static DefaultLocaleResolution Resolve(ApplicationSyntax application, IEnumerable<StringsFileReference> files, string? hostDefault = null) =>
        Resolve(application, files.Select(file => file.Locale).OfType<string>(), hostDefault);

    /// <summary>
    /// Decides the default locale against the locales the <c>.strings</c> files of the model carry.
    /// </summary>
    /// <param name="application">The <see cref="ApplicationSyntax"/> of the model.</param>
    /// <param name="locales">The locale of every <c>.strings</c> file of the model.</param>
    /// <param name="hostDefault">The default locale the host would use, or <c>null</c> when it has none.</param>
    /// <returns>The <see cref="DefaultLocaleResolution"/>.</returns>
    public static DefaultLocaleResolution Resolve(ApplicationSyntax application, IEnumerable<string> locales, string? hostDefault = null)
    {
        if (application.DefaultLocale is not { } declared)
        {
            return new(hostDefault, []);
        }

        var locale = locales.Where(candidate => string.Equals(candidate, declared.Tag, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(candidate => string.Equals(candidate, declared.Tag, StringComparison.Ordinal))
            .ThenBy(candidate => candidate, StringComparer.Ordinal)
            .FirstOrDefault();
        if (locale is null)
        {
            return new(null, [Diagnostic.Error(
                DiagnosticCodes.UnknownDefaultLocale,
                $"The default locale '{declared.Tag}' has no '.strings' file - add '<base>.{declared.Tag}.strings' or declare a locale the model carries",
                declared.Location)]);
        }

        if (hostDefault is not null && !string.Equals(hostDefault, declared.Tag, StringComparison.OrdinalIgnoreCase))
        {
            return new(null, [Diagnostic.Error(
                DiagnosticCodes.ConflictingDefaultLocale,
                $"The host supplies the default locale '{hostDefault}', but the model declares 'default locale {declared.Tag}' - the declaration decides; omit the host default or make it match",
                declared.Location)]);
        }

        return new(locale, []);
    }
}
