// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_protected_reads.given;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_explicit_legacy_command_reads : given.a_semantic_binder
{
    [Fact]
    void should_report_the_preview_instead_of_selecting_an_older_model_version()
    {
        var result = Bind("command reads legacy");
        result.Success.ShouldBeFalse();
        result.Value.ShouldBeNull();
        var diagnostic = result.Diagnostics.Single();
        diagnostic.Code.ShouldEqual(DiagnosticCodes.UnsupportedSemanticSyntax);
        diagnostic.Severity.ShouldEqual(DiagnosticSeverity.Error);
        diagnostic.Arguments["issue"].ShouldEqual(DiagnosticArgument.Text("Cratis/Screenplay#1007"));
    }

    [Theory]
    [InlineData(false, DiagnosticCodes.PreservedLegacySemanticSyntax)]
    [InlineData(true, DiagnosticCodes.UnsupportedSemanticSyntax)]
    void should_preserve_unprotected_read_refusals(bool onlyReadPaths, string code)
    {
        var source = a_protected_read_model.Source.Replace("command reads protected", "command reads legacy", StringComparison.Ordinal);
        if (onlyReadPaths) source = source.Replace("reads View by id", string.Empty, StringComparison.Ordinal);
        var result = Bind(source);
        result.Success.ShouldBeFalse();
        result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == code && diagnostic.Severity == DiagnosticSeverity.Error);
        result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Code == DiagnosticCodes.LegacyCommandReadsRepairAvailable ||
            diagnostic.Arguments.Values.Contains(DiagnosticArgument.Text("Cratis/Screenplay#1007")));
    }
}
