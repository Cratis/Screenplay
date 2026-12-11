// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Strings.for_StringsCatalogValidator;

public class when_ordering_diagnostics : Specification
{
    IReadOnlyList<Diagnostic> _diagnostics;

    void Because() => _diagnostics = StringsCatalogValidator.Validate([
        new("app.nb.strings", "invalid\nshared = \"{other}\""),
        new("app.en.strings", "shared = \"{name}\"\nz = \"Last\"\na = \"First\""),
        new("app.de.strings", "shared = \"{who}\"\nz = \"Last\"\na = \"First\"")]);

    [Fact]
    void should_sort_by_path_then_location_then_code_then_key() =>
        _diagnostics.Select(diagnostic => (diagnostic.Location.Path, diagnostic.Location.Line, diagnostic.Code, KeyOf(diagnostic))).SequenceEqual([
            ("app.de.strings", 1, "PLAY1188", "shared"),
            ("app.nb.strings", 1, "PLAY1187", "a"),
            ("app.nb.strings", 1, "PLAY1187", "z"),
            ("app.nb.strings", 1, "PLAY1190", null),
            ("app.nb.strings", 2, "PLAY1188", "shared")]).ShouldBeTrue();

    static string? KeyOf(Diagnostic diagnostic) => diagnostic.Arguments.TryGetValue("key", out var key) ? key.Value.GetString() : null;
}
