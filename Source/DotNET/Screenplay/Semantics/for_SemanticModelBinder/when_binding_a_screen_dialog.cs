// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Parsing.for_InteractionParser;
using Cratis.Screenplay.Ui;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_a_screen_dialog : given.a_semantic_binder
{
    static readonly string _withoutOpeners = when_opening_a_screen_as_a_dialog.Document.Replace("""
                toolbar invoiceActions
                  item details dialog screen InvoiceDetails
                    parameter invoiceId from item.invoiceId
                on click
                  open dialog screen InvoiceDetails
                    with invoiceId from item.invoiceId
        """,
        "",
        StringComparison.Ordinal);

    [Fact]
    void should_admit_the_dialog_and_bind_parameters_to_the_query_key()
    {
        var model = Admit(when_opening_a_screen_as_a_dialog.Document);
        var slice = model.Application.Modules.Single().Features.Single().Slices.Single();
        var destination = slice.Screens.Single(screen => screen.Name == "InvoiceDetails").Id;
        var key = slice.Queries.Single().Argument!.Id;
        var navigation = slice.Screens.Single(screen => screen.Name == "InvoiceList").Navigation;
        model.SemanticVersion.ShouldEqual(SemanticVersion.V84);
        navigation.Select(opening => (opening.Screen, opening.Opens, opening.Parameters.Single()))
            .ShouldEqual(Enumerable.Repeat<(SemanticId, string?, SemanticScreenNavigationParameter)>((destination, "screen-dialog", new("invoiceId", key, "item.invoiceId")), 2));
    }

    [Fact] void should_not_raise_the_version_without_a_dialog_opening() => Admit(_withoutOpeners).SemanticVersion.ShouldEqual(SemanticVersion.V42);

    ExecutableSemanticModel Admit(string source) => ExecutableScreens.Admit(new ScreenplayCompiler().Parse(source).Value!, Bind(source).Value!).Compilation!.Model;
}
