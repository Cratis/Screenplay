// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Strings;

/// <summary>
/// Validates <c>.strings</c> catalogs and compares translations within each catalog family.
/// </summary>
public static partial class StringsCatalogValidator
{
    /// <summary>
    /// Finds catalog format errors, invalid values, missing keys and differing placeholder sets.
    /// </summary>
    /// <param name="catalogs">The catalogs to validate.</param>
    /// <returns>The diagnostics in path and source order.</returns>
    public static IReadOnlyList<Diagnostic> Validate(IEnumerable<StringsCatalog> catalogs)
    {
        var diagnostics = new List<Diagnostic>();
        var localized = new List<LocalizedCatalog>();
        foreach (var catalog in catalogs)
        {
            var locale = catalog.Locale;
            var entries = ReadEntries(catalog, locale, diagnostics);
            if (locale is not null)
            {
                localized.Add(new(catalog, locale, entries));
            }
        }

        foreach (var family in localized.GroupBy(catalog => (catalog.Source.Directory, catalog.Source.BaseName)))
        {
            var ordered = family.OrderBy(catalog => catalog.Locale, StringComparer.Ordinal).ToArray();
            if (ordered.Length >= 2)
            {
                CheckFamily(ordered, diagnostics);
            }
        }

        return [.. diagnostics
            .OrderBy(diagnostic => diagnostic.Location.Path, StringComparer.Ordinal)
            .ThenBy(diagnostic => diagnostic.Location.Line)
            .ThenBy(diagnostic => diagnostic.Location.Column)
            .ThenBy(diagnostic => diagnostic.Code, StringComparer.Ordinal)
            .ThenBy(diagnostic => diagnostic.Arguments.TryGetValue("key", out var key) ? key.Value.GetString() : null, StringComparer.Ordinal)];
    }

    static Dictionary<string, ScannedEntry> ReadEntries(StringsCatalog catalog, string? locale, List<Diagnostic> diagnostics)
    {
        var entries = new Dictionary<string, ScannedEntry>(StringComparer.Ordinal);
        foreach (var line in StringsFile.Scan(catalog.Content))
        {
            var location = new SourceLocation(line.Number, 1, catalog.Path);
            switch (line.Line)
            {
                case StringsEntry entry:
                    var placeholders = ReadPlaceholders(entry, location with { Column = line.ValueColumn }, locale, diagnostics);
                    entries.TryAdd(entry.Key, new(line.Number, placeholders));
                    break;
                case null:
                    var key = ReportMalformedLine(line.Text, location, locale, diagnostics);
                    if (key is not null)
                    {
                        entries.TryAdd(key, new(line.Number, null));
                    }
                    break;
            }
        }

        return entries;
    }

    static IReadOnlySet<string>? ReadPlaceholders(StringsEntry entry, SourceLocation valueStart, string? locale, List<Diagnostic> diagnostics)
    {
        try
        {
            return StringsValue.GetPlaceholderNames(StringsValue.Parse(entry.Value));
        }
        catch (InvalidStringsValue exception)
        {
            var arguments = LocaleArgument(locale)
                .With("key", DiagnosticArgument.Text(entry.Key))
                .With("offset", DiagnosticArgument.Index(exception.Position))
                .With("reason", DiagnosticArgument.Text(exception.Reason));
            diagnostics.Add(Diagnostic.Error(
                DiagnosticCodes.InvalidStringsValueSyntax,
                $"Strings key '{entry.Key}' has an invalid value: {exception.Reason}.",
                valueStart with { Column = valueStart.Column + exception.Position },
                arguments));
            return null;
        }
    }

    static string? ReportMalformedLine(string text, SourceLocation location, string? locale, List<Diagnostic> diagnostics)
    {
        var match = KeyPrefixRegex().Match(text);
        var key = match.Success ? match.Groups[1].Value : null;
        var arguments = LocaleArgument(locale).With("text", DiagnosticArgument.Text(text));
        if (key is not null)
        {
            arguments = arguments.With("key", DiagnosticArgument.Text(key));
        }

        diagnostics.Add(Diagnostic.Error(
            DiagnosticCodes.MalformedStringsLine,
            $"Invalid strings line: '{text}' - expected '<key.path> = \"<value>\"'.",
            location,
            arguments));
        return key;
    }

    static DiagnosticArguments LocaleArgument(string? locale) => locale is null
        ? DiagnosticArguments.Empty
        : DiagnosticArguments.Empty.With("locale", DiagnosticArgument.Text(locale));

    static void CheckFamily(LocalizedCatalog[] family, List<Diagnostic> diagnostics)
    {
        var english = family.FirstOrDefault(catalog => string.Equals(catalog.Locale, "en", StringComparison.OrdinalIgnoreCase));
        foreach (var key in family.SelectMany(catalog => catalog.Entries.Keys).Distinct(StringComparer.Ordinal))
        {
            var definedIn = family.First(catalog => catalog.Entries.ContainsKey(key));
            var reference = english?.Entries.GetValueOrDefault(key)?.Placeholders is not null
                ? english
                : family.FirstOrDefault(catalog => catalog.Entries.GetValueOrDefault(key)?.Placeholders is not null);
            var referenceNames = reference?.Entries[key].Placeholders;

            foreach (var catalog in family)
            {
                if (!catalog.Entries.TryGetValue(key, out var entry))
                {
                    diagnostics.Add(Diagnostic.Warning(
                        DiagnosticCodes.MissingStringsKey,
                        $"Strings key '{key}' is defined in '{definedIn.Locale}' but missing from '{catalog.Locale}'.",
                        SourceLocation.Start.In(catalog.Source.Path),
                        LocaleArgument(catalog.Locale)
                            .With("key", DiagnosticArgument.Text(key))
                            .With("definedIn", DiagnosticArgument.Text(definedIn.Locale))));
                }
                else if (reference is not null && referenceNames is not null && entry.Placeholders is { } names && !referenceNames.SetEquals(names))
                {
                    ReportPlaceholderMismatch(key, catalog, entry.Line, reference.Locale, referenceNames, names, diagnostics);
                }
            }
        }
    }

    static void ReportPlaceholderMismatch(
        string key,
        LocalizedCatalog catalog,
        int line,
        string reference,
        IReadOnlySet<string> referenceNames,
        IReadOnlySet<string> names,
        List<Diagnostic> diagnostics)
    {
        var arguments = LocaleArgument(catalog.Locale)
            .With("key", DiagnosticArgument.Text(key))
            .With("reference", DiagnosticArgument.Text(reference));
        arguments = WithDifference(arguments, "missing", referenceNames, names);
        arguments = WithDifference(arguments, "extra", names, referenceNames);

        diagnostics.Add(Diagnostic.Error(
            DiagnosticCodes.MismatchedStringsPlaceholders,
            $"Strings key '{key}' in '{catalog.Locale}' uses different placeholders than in '{reference}'.",
            new(line, 1, catalog.Source.Path),
            arguments));
    }

    static DiagnosticArguments WithDifference(DiagnosticArguments arguments, string name, IReadOnlySet<string> from, IReadOnlySet<string> except)
    {
        var difference = string.Join(',', from.Where(placeholder => !except.Contains(placeholder)).Order(StringComparer.Ordinal));
        return difference.Length == 0 ? arguments : arguments.With(name, DiagnosticArgument.Text(difference));
    }

    [GeneratedRegex(@"^([A-Za-z_]\w*(?:\.\w+)*)\s*=", RegexOptions.NonBacktracking)]
    private static partial Regex KeyPrefixRegex();

    sealed record LocalizedCatalog(StringsCatalog Source, string Locale, Dictionary<string, ScannedEntry> Entries);

    sealed record ScannedEntry(int Line, IReadOnlySet<string>? Placeholders);
}
