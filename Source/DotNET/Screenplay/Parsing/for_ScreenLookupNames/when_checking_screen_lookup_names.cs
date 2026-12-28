// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Parsing.for_ScreenLookupNames;

public class when_checking_screen_lookup_names : Specification
{
    IEnumerable<Diagnostic> _diagnostics;

    void Because() => _diagnostics = new ScreenplayCompiler().Compile(Source()).Diagnostics.Where(diagnostic =>
        diagnostic.Severity == DiagnosticSeverity.Error ||
        diagnostic.Code is DiagnosticCodes.ScreenSelectionMissingKey or DiagnosticCodes.UnknownScreenLookupParameter);

    [Fact]
    void should_warn_only_for_known_mismatches() => _diagnostics
        .OrderBy(diagnostic => diagnostic.Location.Line)
        .Select(diagnostic => (diagnostic.Code, diagnostic.Severity, diagnostic.Location.Line, diagnostic.Location.Column))
        .ShouldEqual([
            (DiagnosticCodes.UnknownScreenLookupParameter, DiagnosticSeverity.Warning, 8, 5),
            (DiagnosticCodes.ScreenSelectionMissingKey, DiagnosticSeverity.Warning, 45, 13),
            (DiagnosticCodes.UnknownScreenLookupParameter, DiagnosticSeverity.Warning, 49, 9)
        ]);

    static string Source([CallerFilePath] string path = "") => File.ReadAllText(Path.GetFullPath(Path.Combine(
        Path.GetDirectoryName(path)!, "../../../../Screenplay/Compiler/Conformance/screen-lookup-names.play")));
}
