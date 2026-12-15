// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Serialization;
using Cratis.Screenplay.Semantics.Serialization.given;

namespace Cratis.Screenplay.Ui.for_UiContractBuilder;

public class when_reading_an_executable_screen_dialog : Specification
{
    UiNavigation _opening;

    void Because()
    {
        var model = SemanticModelSerializer.Deserialize(canonical_serialization_golden_vectors.EsmV84Bytes);
        var contract = UiContractBuilder.For(model);
        _opening = contract.Screens.SelectMany(screen => screen.Navigation).Single(navigation => navigation.Opens == "screen-dialog");
    }

    [Fact]
    void should_open_the_target_screen_as_a_dialog_with_its_parameter() =>
        (_opening.Screen, _opening.Opens, _opening.Parameters!.Single()).ShouldEqual(("InvoiceDetails", "screen-dialog", new("invoiceId", "item.invoiceId")));
}
