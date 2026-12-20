// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_AdmissibleSemanticModelCompiler;

public class when_source_deletes_a_persisted_declaration : given.persisted_catalog
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_report_an_application_level_identity_error(bool admissible)
    {
        var documents = Documents(Record, _catalog);
        var compilation = admissible
            ? _compiler.CompileAdmissible("Example", documents).Compilation
            : _compiler.Compile("Example", documents);

        compilation.Success.ShouldBeFalse();
        var error = compilation.Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        error.Code.ShouldEqual(DiagnosticCodes.InvalidSemanticBinding);
        (error.Location!.Line, error.Location.Column).ShouldEqual((1, 1));
    }

    [Fact]
    void should_not_exempt_an_assignment_for_a_missing_child_of_the_pruned_slice()
    {
        var source = Record + Review.Replace("        details Details\n", string.Empty, StringComparison.Ordinal) + Scoped;
        var result = _compiler.CompileAdmissible("Example", Documents(source, _catalog));

        result.Compilation.Success.ShouldBeFalse();
        result.Exclusions.ShouldBeEmpty();
        result.Compilation.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.InvalidSemanticBinding && diagnostic.Location.Line == 1 && diagnostic.Location.Column == 1);
    }
}
