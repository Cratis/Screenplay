// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_protected_reads.with_typed_refusal_arguments;

public class and_a_reducer : given.a_protected_read_model
{
    Diagnostic _diagnostic;

    void Because() => _diagnostic = Bind(Source.Replace("      projection Build => View\n        from Recorded\n          id = $eventSourceId\n          value = value\n        remove with Removed", "      reducer Reduce => View\n        on Recorded\n          ```csharp\n          return context.State;\n          ```", StringComparison.Ordinal))
        .Diagnostics.Single(value => value.Code == DiagnosticCodes.UnprotectableDecisionRead);

    [Fact] void should_carry_four_arguments() => _diagnostic.Arguments.Count.ShouldEqual(4);
    [Fact] void should_name_the_command() => _diagnostic.Arguments["command"].ShouldEqual(DiagnosticArgument.Declaration("command", ["M", "F", "Write", "Update"]));
    [Fact] void should_name_the_read() => _diagnostic.Arguments["read"].ShouldEqual(DiagnosticArgument.Text("View"));
    [Fact] void should_name_the_read_model() => _diagnostic.Arguments["readModel"].ShouldEqual(DiagnosticArgument.Declaration("readmodel", ["M", "F", "Lookup", "View"]));
    [Fact] void should_publish_the_reason_keyword() => _diagnostic.Arguments["reason"].ShouldEqual(DiagnosticArgument.Keyword("reducer"));
    [Fact] void should_keep_the_message_wording() => _diagnostic.Message.ShouldEqual("Read 'View' cannot be protected (reducer): A reducer builds the view. Build the view with a projection, or read a different view.");
}
