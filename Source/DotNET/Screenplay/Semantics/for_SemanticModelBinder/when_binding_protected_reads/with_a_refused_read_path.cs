// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_protected_reads;

public class with_a_refused_read_path : given.a_protected_read_model
{
    const string JoinedSource = "      event Removed";

    string WithJoin(string source) => source.Replace(JoinedSource, "      event Removed\n      event JoinRemoved", StringComparison.Ordinal)
        .Replace("        remove with Removed", "        remove with Removed\n        remove via join on JoinRemoved", StringComparison.Ordinal);

    [Fact]
    void should_report_the_refusal_without_a_read_path_cascade()
    {
        var codes = Bind(WithJoin(Source)).Diagnostics.Select(diagnostic => diagnostic.Code).ToArray();
        codes.ShouldContain(DiagnosticCodes.UnprotectableDecisionRead);
        codes.ShouldNotContain(DiagnosticCodes.UnknownReadPath);
    }

    [Fact]
    void should_still_report_a_read_that_was_never_declared()
    {
        var result = Bind(WithJoin(Source.Replace("View.value", "undeclared.value", StringComparison.Ordinal)));
        result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == DiagnosticCodes.UnknownReadPath && diagnostic.Message.Contains("undeclared.value", StringComparison.Ordinal));
    }
}
