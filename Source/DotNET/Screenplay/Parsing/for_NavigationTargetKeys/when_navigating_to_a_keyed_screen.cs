// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Parsing.for_NavigationTargetKeys;

public class when_navigating_to_a_keyed_screen : Specification
{
    IEnumerable<Diagnostic> _warnings;

    void Because() => _warnings = new ScreenplayCompiler().Compile(Source()).Diagnostics
        .Where(diagnostic => diagnostic.Code == DiagnosticCodes.NavigationParameterMissesScreenKey);

    [Fact]
    void should_warn_only_for_mismatched_known_address_keys() => _warnings
        .OrderBy(diagnostic => diagnostic.Location.Line)
        .Select(diagnostic => (diagnostic.Location.Line, diagnostic.Location.Column, diagnostic.Severity))
        .ShouldEqual([(3, 5, DiagnosticSeverity.Warning), (7, 3, DiagnosticSeverity.Warning), (10, 5, DiagnosticSeverity.Warning),
            (34, 5, DiagnosticSeverity.Warning), (42, 5, DiagnosticSeverity.Warning),
            (47, 5, DiagnosticSeverity.Warning), (98, 11, DiagnosticSeverity.Warning)]);

    [Fact] void should_name_the_supplied_parameter_and_target_key() => _warnings.All(warning =>
        warning.Message.Contains("'id'", StringComparison.Ordinal) && warning.Message.Contains("'recordId'", StringComparison.Ordinal)).ShouldBeTrue();

    static string Source([CallerFilePath] string path = "") => File.ReadAllText(Path.GetFullPath(Path.Combine(
        Path.GetDirectoryName(path)!, "../../../../Screenplay/Compiler/Conformance/navigation-target-keys.play")));
}
