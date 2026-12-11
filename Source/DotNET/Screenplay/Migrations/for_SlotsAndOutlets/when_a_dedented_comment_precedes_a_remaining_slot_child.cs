// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Migrations.for_SlotsAndOutlets;

public class when_a_dedented_comment_precedes_a_remaining_slot_child : given.a_fixture
{
    const string Source = """
        module Shop
          screen template OrderPage
            fits slot content
            toolbar
              button refresh title "Refresh" runs refresh
        // Keep the search box here for now.
              component Cratis.Components.SearchBox search
            main
        """;

    void Because() => MigrateSource(Source);

    [Fact]
    void should_keep_the_comment_and_component_in_the_slot() =>
        _result.Migrated.ShouldContain("    toolbar\n// Keep the search box here for now.\n      component Cratis.Components.SearchBox search\n    outlet toolbar of actions in toolbar");
}
