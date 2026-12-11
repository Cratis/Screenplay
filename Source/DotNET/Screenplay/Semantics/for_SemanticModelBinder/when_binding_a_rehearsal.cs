// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_a_rehearsal : given.a_semantic_binder
{
    const string Source =
        """
        audience Preview

        rehearsal Staging
          description "Against partners' test systems"
          grants Preview
          suspends Payments/Settlement

        module Payments
          feature Settlement
            slice StateChange SettleInvoice
              event InvoiceSettled
                invoiceId Uuid
        """;

    CompilationResult<SemanticCompilation> _result;

    void Because() => _result = Bind(Source);

    ExecutableSemanticModel Model => _result.Value!.Model;

    SemanticRehearsal Rehearsal => Model.Application.Rehearsals.Single();

    [Fact] void should_bind() => Assert.True(_result.Success, string.Join('\n', _result.Diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")));
    [Fact] void should_select_esm_v74() => Model.SemanticVersion.ShouldEqual(SemanticVersion.V74);
    [Fact] void should_carry_the_name() => Rehearsal.Name.ShouldEqual("Staging");
    [Fact] void should_carry_the_description() => Rehearsal.Description.ShouldEqual("Against partners' test systems");
    [Fact] void should_carry_the_granted_audience() => Rehearsal.Grants.ShouldContainOnly("Preview");
    [Fact] void should_carry_the_suspended_part() => Rehearsal.Suspends.ShouldContainOnly("Payments/Settlement");
    [Fact] void should_round_trip_through_the_canonical_form() => SemanticModelSerializer.Serialize(SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(Model))).ShouldEqual(SemanticModelSerializer.Serialize(Model));
}
