// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.Semantics.for_SemanticRehearsals;

public class when_applying_a_rehearsal : for_SemanticModelBinder.given.a_semantic_binder
{
    const string Source =
        """
        audience Plus
        audience Preview

        rehearsal Staging
          grants Preview
          suspends Payments/Settlement/SettleInvoice
          suspends Payments/Refunds

        module Payments
          feature Settlement
            slice StateChange SettleInvoice
              event InvoiceSettled
                invoiceId Uuid
          feature Refunds
            slice StateChange RefundInvoice
              event InvoiceRefunded
                invoiceId Uuid
        """;

    SemanticApplication _application;
    SemanticAvailabilityState _state;

    void Establish() => _application = Bind(Source).Value!.Model.Application;

    void Because() => _state = SemanticRehearsals.Apply(_application, new(["Plus"]), "staging");

    SemanticFeature Feature(string name) => _application.Modules.Single().Features.Single(feature => feature.Name == name);

    [Fact] void should_keep_the_production_audiences() => _state.Audiences.ShouldContain("Plus");
    [Fact] void should_add_the_audience_the_rehearsal_grants() => _state.Audiences.ShouldContain("Preview");
    [Fact] void should_suspend_the_slice() => _state.Suspended.ShouldContain(Feature("Settlement").Slices.Single().Id);
    [Fact] void should_suspend_the_feature() => _state.Suspended.ShouldContain(Feature("Refunds").Id);
    [Fact] void should_suspend_nothing_else() => _state.Suspended.Count.ShouldEqual(2);
}
