// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner;

public class when_resolving_the_activation_state : Specification
{
    [Theory]
    [InlineData("status", "accepted", false, false, "Accepted")]
    [InlineData("state", "ACCEPTED", false, true, "Accepted")]
    [InlineData("stage", "accepted", false, false, "Pending")]
    [InlineData("status", "unrecognized", false, false, "Pending")]
    [InlineData("status", "pending", true, false, "Accepted")]
    void should_run_the_enrollment_lifecycle(string member, string registeredState, bool eligible, bool noteBeforeRegistration, string expected)
    {
        var source = $$"""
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
                    eligible Bool
                  projection EnrollmentProjection => EnrollmentStatus
                    no automap
                    from EnrollmentRegistered
                      {{member}} = "{{registeredState}}"
                      eligible = eligible
                    {{(eligible ? $"from EnrollmentAccepted\n          {member} = \"accepted\"" : "")}}

            statemachine EnrollmentLifecycle
              follows EnrollmentStatus
              state Pending initial
                on EnrollmentAccepted when eligible == true -> Accepted
              state Accepted final
                entering invokes AcceptEnrollment

              specification AcceptingAnEnrollment
                {{(noteBeforeRegistration ? "given EnrollmentNoted\n      for \"9c858901-8a57-4791-81fe-4c455b099bc9\"" : "")}}
                given EnrollmentRegistered
                  for "9c858901-8a57-4791-81fe-4c455b099bc9"
                  eligible = {{(eligible ? "true" : "false")}}
                when append EnrollmentAccepted
                  for "9c858901-8a57-4791-81fe-4c455b099bc9"
                then is {{expected}}
                {{(eligible ? "then invokes AcceptEnrollment" : "")}}
            """;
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
