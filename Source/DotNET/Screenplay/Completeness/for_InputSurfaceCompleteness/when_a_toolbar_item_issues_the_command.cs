// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Completeness.for_InputSurfaceCompleteness;

public class when_a_toolbar_item_issues_the_command : given.a_model
{
    void Establish() => Compile("""
        module Shop
          feature Orders
            slice StateChange PlaceOrder
              command PlaceOrder
                orderId Uuid identifier
                note String
            slice StateView ListOrders
              screen OrderList
                toolbar actions
                  item place action PlaceOrder for screen
                    label "Place order"
        """);

    void Because() => Findings = ModelCompleteness.Check(Compilation, CompletenessChecks.None);

    [Fact] void should_not_report_a_command_without_an_issuer() =>
        Findings.Any(finding => finding.Code == DiagnosticCodes.CommandWithoutInputSurface).ShouldBeFalse();
}
