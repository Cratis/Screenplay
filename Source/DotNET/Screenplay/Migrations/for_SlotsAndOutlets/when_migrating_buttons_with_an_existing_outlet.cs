// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Migrations.for_SlotsAndOutlets;

public class when_migrating_buttons_with_an_existing_outlet : given.a_fixture
{
    const string Source = """
        module Shop
          screen template OrderPage
            fits slot content
            toolbar
                button refresh title "Refresh" runs refresh
                  confirm "Refresh now?"
            main
            category Orders
            outlet toolbar of {0} in toolbar
              default print title "Print" {1}
        """;

    [Fact]
    void should_move_the_button_to_the_compatible_outlet()
    {
        MigrateSource(string.Format(System.Globalization.CultureInfo.InvariantCulture, Source, "actions", "runs refresh"));
        _result.Diagnostics.ShouldBeEmpty();
        _result.Outcome.ShouldEqual(MigrationOutcome.Migrated);
        var parsed = new ScreenplayCompiler().Parse(_result.Migrated).Value!;
        var outlet = parsed.Modules.Single().ScreenTemplates.Single().Outlets.Single();
        var buttons = outlet.Items.OfType<ToolbarButtonSyntax>().ToArray();
        buttons.Select(button => button.Id).ShouldEqual(["print", "refresh"]);
        buttons[1].Confirm.ShouldEqual("Refresh now?");
    }

    [Fact]
    void should_leave_a_conflicting_outlet_and_button_for_review()
    {
        var source = string.Format(System.Globalization.CultureInfo.InvariantCulture, Source, "navigation", "to feature Orders");
        MigrateSource(source);
        _result.Migrated.ShouldEqual(source);
        _result.Outcome.ShouldEqual(MigrationOutcome.NeedsReview);
        _result.Reviews.Select(review => review.Location.Line).ShouldContain(4);
    }
}
