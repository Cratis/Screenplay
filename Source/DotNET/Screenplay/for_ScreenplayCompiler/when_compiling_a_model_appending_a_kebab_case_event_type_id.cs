// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_compiling_a_model_appending_a_kebab_case_event_type_id : given.a_compiler
{
    const string Source =
        """
        module Sales
          feature Orders
            slice Translate ReceiveOrders
              direction inbound
              event OrderReceived
                orderId String
              capture OrderIntake
                source api
                  api Orders
                  route /orders
                key orderId
                append order-received
                  when added
                    orderId = $.orderId
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = _compiler.Compile(Source);

    // A model's events are declared identifiers, so a kebab-case id names no declared event: it is the standalone capture's
    // way to name a registered event type, and a model only gets the unknown-event warning.
    [Fact] void should_parse_the_append() => _result.Diagnostics.Any(_ => _.Code == DiagnosticCodes.InvalidAppendDeclaration).ShouldBeFalse();
    [Fact] void should_warn_that_the_event_is_unknown() => _result.Diagnostics.Where(_ => _.Code == DiagnosticCodes.UnknownEvent).ShouldEachConformTo(_ => _.Severity == DiagnosticSeverity.Warning);
    [Fact] void should_name_the_event_in_the_warning() => _result.Diagnostics.Single(_ => _.Code == DiagnosticCodes.UnknownEvent).Message.ShouldContain("order-received");
}
