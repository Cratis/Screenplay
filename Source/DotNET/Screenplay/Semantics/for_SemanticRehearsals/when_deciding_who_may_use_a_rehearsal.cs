// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.Semantics.for_SemanticRehearsals;

public class when_deciding_who_may_use_a_rehearsal : for_SemanticModelBinder.given.a_semantic_binder
{
    const string Source =
        """
        audience Rehearsers
        audience Testers
        audience Preview

        policy RehearsalUsers
          require role "Tester"

        rehearsal Staging
          available for Rehearsers
          authorize RehearsalUsers
          overrides narrow for Testers
          grants Rehearsers
          grants Testers

        rehearsal Gated
          available for Rehearsers

        rehearsal Demo
        """;

    SemanticApplication _application;

    void Establish() => _application = Bind(Source).Value!.Model.Application;

    SemanticRehearsalAccess Access(string rehearsal, bool authenticated, bool authorized, params string[] audiences) =>
        SemanticRehearsals.Access(_application, rehearsal, new([.. audiences]), authenticated, _ => authorized);

    [Fact] void should_let_an_authorized_caller_it_is_available_to_select_it() => Access("Staging", true, true, "Rehearsers").ShouldEqual(SemanticRehearsalAccess.Selectable);
    [Fact] void should_refuse_a_caller_it_is_not_available_to_before_authorizing() => Access("Staging", true, false).ShouldEqual(SemanticRehearsalAccess.NotAvailable);
    [Fact] void should_refuse_a_caller_who_does_not_satisfy_the_policy() => Access("Staging", true, false, "Rehearsers").ShouldEqual(SemanticRehearsalAccess.Forbidden);
    [Fact] void should_never_let_the_rehearsal_grant_access_to_itself() => Access("Staging", true, true, "Preview").ShouldEqual(SemanticRehearsalAccess.NotAvailable);
    [Fact] void should_require_an_authenticated_caller_when_only_availability_decides() => Access("Gated", false, true, "Rehearsers").ShouldEqual(SemanticRehearsalAccess.Forbidden);
    [Fact] void should_let_nobody_select_a_rehearsal_without_access() => Access("Demo", true, true, "Rehearsers").ShouldEqual(SemanticRehearsalAccess.Forbidden);
    [Fact] void should_grant_the_override_permission_to_a_caller_holding_its_audience() => SemanticRehearsals.OverridePermission(_application, "Staging", new(["Testers"]), true, _ => false).ShouldEqual(SemanticAvailabilityOverridePermission.Narrow);
    [Fact] void should_grant_no_override_permission_to_a_caller_without_its_audience() => SemanticRehearsals.OverridePermission(_application, "Staging", new(["Rehearsers"]), true, _ => true).ShouldBeNull();
}
