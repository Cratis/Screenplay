// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner;

public class when_resolving_the_activation_state : Specification
{
    const string EnrollmentId = "9c858901-8a57-4791-81fe-4c455b099bc9";

    [Theory]
    [InlineData("status", "accepted", false, false, "Accepted", "Accepted", null)]
    [InlineData("state", "ACCEPTED", false, true, "Accepted", "Accepted", null)]
    [InlineData("stage", "accepted", false, false, "Pending", "Accepted", null)]
    [InlineData("status", "unrecognized", false, false, "Pending", "Accepted", null)]
    [InlineData("status", "pending", true, false, "Accepted", "Accepted", null)]
    [InlineData("enrollmentStatus", "accepted", false, false, "Accepted", "Accepted", null)]
    [InlineData("status", "accepted", false, false, "Pending", "Accepted", "currentState")]
    [InlineData("status", "ConditionallyAccepted", false, false, "Conditionally_Accepted", "Conditionally_Accepted", null)]
    void should_run_the_enrollment_lifecycle(
        string member,
        string registeredState,
        bool eligible,
        bool noteBeforeRegistration,
        string expected,
        string acceptedState,
        string? competingMember)
    {
        var source = EnrollmentModel(member, registeredState, eligible, competingMember) + "\n\n" + $$"""
            statemachine EnrollmentLifecycle
              follows EnrollmentStatus
              state Pending initial
                entering invokes NoteEnrollment
                on EnrollmentAccepted when eligible == true -> {{acceptedState}}
              state {{acceptedState}} final
                entering invokes AcceptEnrollment

              specification AcceptingAnEnrollment
                {{(noteBeforeRegistration ? $"given EnrollmentNoted\n      for \"{EnrollmentId}\"" : "")}}
                given EnrollmentRegistered
                  for "{{EnrollmentId}}"
                  eligible = {{(eligible ? "true" : "false")}}
                when append EnrollmentAccepted
                  for "{{EnrollmentId}}"
                then is {{expected}}
                {{(eligible ? "then invokes AcceptEnrollment" : "")}}
            """;

        AssertLifecyclePasses(source);
    }

    [Theory]
    [InlineData("accepted", "false", "then invokes AcceptEnrollment")]
    [InlineData("pending", "true", "then invokes NoteEnrollment\n    then invokes AcceptEnrollment")]
    void should_run_entry_effects_once_for_each_state_entered_on_activation(string registeredState, string eligible, string expectedEffects)
    {
        var source = EnrollmentModel("status", registeredState, false, null) + "\n\n" + $$"""
            statemachine EnrollmentLifecycle
              follows EnrollmentStatus
              state Pending initial
                entering invokes NoteEnrollment
                on EnrollmentRegistered when eligible == true -> Accepted
              state Accepted final
                entering invokes AcceptEnrollment

              specification RegisteringAnEnrollment
                when append EnrollmentRegistered
                  for "{{EnrollmentId}}"
                  eligible = {{eligible}}
                then is Accepted
                {{expectedEffects}}
            """;

        AssertLifecyclePasses(source);
    }

    [Theory]
    [InlineData("stage", "accepted", null, false)]
    [InlineData("status", "accepted", "currentState", false)]
    [InlineData("status", "unrecognized", null, false)]
    [InlineData("stage", "accepted", null, true)]
    void should_run_initial_entry_effects_when_activation_falls_back(string member, string registeredState, string? competingMember, bool transitions)
    {
        var source = EnrollmentModel(member, registeredState, false, competingMember) + "\n\n" + $$"""
            statemachine EnrollmentLifecycle
              follows EnrollmentStatus
              state Pending initial
                entering invokes NoteEnrollment
                on EnrollmentRegistered when eligible == true -> Accepted
              state Accepted final
                entering invokes AcceptEnrollment

              specification RegisteringAnEnrollment
                when append EnrollmentRegistered
                  for "{{EnrollmentId}}"
                  eligible = {{(transitions ? "true" : "false")}}
                then is {{(transitions ? "Accepted" : "Pending")}}
                then invokes NoteEnrollment
                {{(transitions ? "then invokes AcceptEnrollment" : "")}}
            """;

        AssertLifecyclePasses(source);
    }

    [Theory]
    [InlineData("EnrollmentAccepted", null, false, true)]
    [InlineData("EnrollmentAccepted", "EnrollmentAccepted", false, false)]
    [InlineData("EnrollmentAccepted", "EnrollmentNoted", false, true)]
    [InlineData("EnrollmentAccepted", "EnrollmentAccepted", true, true)]
    [InlineData("EnrollmentNoted", null, false, false)]
    void should_only_run_initial_effects_on_the_first_observed_event_for_the_key(string appended, string? prior, bool otherKey, bool invokes)
    {
        const string otherEnrollmentId = "a38dde93-de87-461b-a542-8b096cbfa49e";
        var given = prior is null ? "" : $"given {prior}\n      for \"{(otherKey ? otherEnrollmentId : EnrollmentId)}\"";
        var source = EnrollmentModel("status", "pending", false, null) + "\n\n" + $$"""
            statemachine EnrollmentLifecycle
              follows EnrollmentStatus
              state Pending initial
                entering invokes NoteEnrollment
                on EnrollmentAccepted when eligible == true -> Accepted
              state Accepted final

              specification NotingAnEnrollment
                {{given}}
                when append {{appended}}
                  for "{{EnrollmentId}}"
                then is Pending
                {{(invokes ? "then invokes NoteEnrollment" : "")}}
            """;

        AssertLifecyclePasses(source);
    }

    static string EnrollmentModel(string member, string registeredState, bool projectAcceptance, string? competingMember) =>
        $$"""
            module Admissions
              feature Enrollments
                slice StateChange Register
                  command RegisterEnrollment
                    enrollmentId Uuid identifier
                    eligible Bool
                    produces EnrollmentRegistered
                      for enrollmentId
                      eligible = eligible
                  event EnrollmentRegistered
                    eligible Bool
                slice StateChange Accept
                  command AcceptEnrollment
                    enrollmentId Uuid identifier
                    produces EnrollmentAccepted
                      for enrollmentId
                  event EnrollmentAccepted
                slice StateChange Note
                  command NoteEnrollment
                    enrollmentId Uuid identifier
                    produces EnrollmentNoted
                      for enrollmentId
                  event EnrollmentNoted
                slice StateView Enrollment
                  readmodel EnrollmentStatus
                    enrollmentId Uuid key
                    {{member}} String
                    {{(competingMember is null ? "" : $"{competingMember} String")}}
                    eligible Bool
                  projection EnrollmentProjection => EnrollmentStatus
                    no automap
                    from EnrollmentRegistered
                      {{member}} = "{{registeredState}}"
                      {{(competingMember is null ? "" : $"{competingMember} = \"{registeredState}\"")}}
                      eligible = eligible
                    {{(projectAcceptance ? $"from EnrollmentAccepted\n          {member} = \"accepted\"" : "")}}
            """;

    static void AssertLifecyclePasses(string source)
    {
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Admissions"));
        const string documentKey = "enrollment";
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument(documentKey), documentKey, "enrollment.play", source);
        var compilation = new SemanticModelCompiler().Compile("Admissions", SemanticDocumentSet.Create([document], catalog));
        compilation.Diagnostics.Where(diagnostic => diagnostic.Severity == Diagnostics.DiagnosticSeverity.Error)
            .Select(diagnostic => diagnostic.Message).ShouldBeEmpty();

        var result = SemanticLifecycleRunner.RunAll(compilation.Value!.Model).Single();

        result.Failures.ShouldBeEmpty();
    }
}
