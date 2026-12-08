// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Migrations.for_SlotsAndOutlets;

public class when_retrying_a_mixed_slot_migration : given.a_fixture
{
    string _firstMigration;

    void Because()
    {
        Migrate("template-toolbar-slot-with-component");
        _firstMigration = _result.Migrated;
        MigrateSource(_firstMigration);
    }

    [Fact] void should_leave_the_previously_migrated_outlet_alone() => _result.Migrated.ShouldEqual(_firstMigration);
    [Fact] void should_still_report_the_leftovers_for_review() => _result.Outcome.ShouldEqual(MigrationOutcome.NeedsReview);
}
