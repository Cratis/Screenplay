// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RehearsalParser;

public class when_parsing_a_rehearsal_with_access : Specification
{
    const string Source =
        """
        audience Preview
        audience Rehearsers
        audience Testers

        policy RehearsalUsers
          require role "Tester" or claim "access" matches "rehearsal"

        policy Developers
          require role "Developer"

        rehearsal Staging
          available for Rehearsers or Testers
          available with Sold
          authorize RehearsalUsers
          overrides widen for Testers and not Preview
            authorize Developers
          grants Preview

        availability Sold
          for Preview
        """;

    CompilationResult<ApplicationSyntax> _result;
    RehearsalSyntax _rehearsal;

    void Because()
    {
        _result = new ScreenplayCompiler().Compile(Source);
        _rehearsal = _result.Value!.Rehearsals.Single();
    }

    [Fact] void should_report_nothing() => _result.Diagnostics.ShouldBeEmpty();
    [Fact] void should_read_every_available_gate() => _rehearsal.Available.Select(_ => _.Requirement.GetType()).ShouldEqual([typeof(LogicalAvailabilityRequirementSyntax), typeof(AvailabilityReferenceSyntax)]);
    [Fact] void should_read_the_audiences_it_is_available_for() => _rehearsal.Available.First().Audiences().Select(_ => _.Audience).ShouldEqual(["Rehearsers", "Testers"]);
    [Fact] void should_read_the_policy() => ((PolicyReferenceSyntax)_rehearsal.Authorize!.Requirement).Name.ShouldEqual("RehearsalUsers");
    [Fact] void should_read_the_override_permission() => _rehearsal.Overrides!.Permission.ShouldEqual(RehearsalOverridePermission.Widen);
    [Fact] void should_read_who_may_override() => _rehearsal.Overrides!.Available.Audiences().Select(_ => (_.Audience, _.Negated)).ShouldEqual([("Testers", false), ("Preview", true)]);
    [Fact] void should_read_the_policy_overriding_requires() => ((PolicyReferenceSyntax)_rehearsal.Overrides!.Authorize!.Requirement).Name.ShouldEqual("Developers");
    [Fact] void should_keep_the_preset() => _rehearsal.Grants.Select(_ => _.Audience).ShouldContainOnly("Preview");
}
