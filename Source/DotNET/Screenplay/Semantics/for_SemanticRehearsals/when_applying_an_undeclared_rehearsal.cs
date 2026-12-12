// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.Semantics.for_SemanticRehearsals;

public class when_applying_an_undeclared_rehearsal : for_SemanticModelBinder.given.a_semantic_binder
{
    const string Source =
        """
        rehearsal Staging

        module Payments
          feature Settlement
            slice StateChange SettleInvoice
              event InvoiceSettled
                invoiceId Uuid
        """;

    SemanticApplication _application;
    Exception _error;

    void Establish() => _application = Bind(Source).Value!.Model.Application;

    void Because() => _error = Catch.Exception(() => SemanticRehearsals.Apply(_application, new([]), "Demo"));

    [Fact] void should_refuse() => _error.ShouldBeOfExactType<InvalidSemanticContract>();
}
