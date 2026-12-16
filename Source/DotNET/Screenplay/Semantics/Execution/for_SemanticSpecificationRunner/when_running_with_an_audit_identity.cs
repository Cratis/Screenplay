// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Semantics.Serialization;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticSpecificationRunner;

public class when_running_with_an_audit_identity : given.a_v6_scenario
{
    const string Source = """
        policy SignedIn
          require authenticated
        persona Clerk
          policy SignedIn
        module M
          feature F
            slice Automation Entry
              command Register
                id String identifier
                produces Registered
                  for id
                  subject = $context.identity.id
                  name = $identity.name
                  userName = $context.causedBy.userName
              event Registered
                subject String
                name String
                userName String
              command ProtectedRegister
                authorize SignedIn
                produces Protected
              event Protected
              command Add
                id String identifier
                produces Added
                  for id
              event Added
              event Observed
                actor String
              reaction Observe
                when Added
                  produces Observed
                    actor = $context.causedBy.subject
              specification Append
                given identity
                  subject "fixture-id"
                when append Added
                  for "destination"
                then Observed
                  for "destination"
                  actor = "fixture-id"
              specification Named
                given caller
                  authenticated
                  id "authorization-id"
                  claim "sub" = "authorization-claim"
                given identity
                  subject "fixture-id"
                  name "Audit Clerk"
                  userName "clerk"
                when Register id = "destination"
                then Registered
                  subject = "fixture-id"
                  name = "Audit Clerk"
                  userName = "clerk"
              specification Anonymous
                given caller
                given clock "2026-12-16T09:00:00Z"
                given identity
                  subject "fixture-id"
                when Register id = "destination"
                then Registered
                  subject = "fixture-id"
                  name = ""
                  userName = ""
              specification ClaimsOnly
                given caller
                  authenticated
                  id "authorization-id"
                  claim "sub" = "authorization-claim"
                given clock "2026-12-16T09:00:00Z"
                when Register id = "destination"
                then Registered
                  subject = "fixture-id"
                  name = ""
                  userName = ""
              specification PersonaOnly
                given caller as Clerk
                given clock "2026-12-16T09:00:00Z"
                when Register id = "destination"
                then Registered
                  subject = "fixture-id"
                  name = ""
                  userName = ""
              specification AuthorizationStillApplies
                given caller
                given identity
                  subject "fixture-id"
                when ProtectedRegister
                then denied
        """;

    void Establish() => Compile(Source);

    [Theory]
    [InlineData("Named", "Audit Clerk", "clerk", false)]
    [InlineData("Anonymous", "", "", true)]
    void should_append_the_authored_identity_without_deriving_it_from_the_caller(string specification, string name, string userName, bool hasClock)
    {
        var run = Run(specification);
        Assert.True(run.Passed, string.Join("; ", run.Failures));
        var fact = ((SemanticAccepted)run.Execution).Facts.Single();
        fact.CausedBy.ShouldEqual(new SemanticCausedBy("fixture-id", name, userName));
        fact.Occurred.HasValue.ShouldEqual(hasClock);
    }

    [Theory]
    [InlineData("ClaimsOnly")]
    [InlineData("PersonaOnly")]
    void should_keep_identity_reads_unsupported_without_an_explicit_fixture(string specification) =>
        Run(specification).Execution.ShouldBeOfExactType<SemanticUnsupported>();

    [Fact]
    void should_attach_the_identity_to_an_appended_event_before_reactions_read_it()
    {
        var run = Run("Append");
        Assert.True(run.Passed, string.Join("; ", run.Failures));
        ((SemanticAccepted)run.Execution).Facts[0].CausedBy.ShouldEqual(new SemanticCausedBy("fixture-id", "", ""));
    }

    [Fact] void should_not_authenticate_an_anonymous_caller() => Run("AuthorizationStillApplies").Passed.ShouldBeTrue();

    [Fact]
    void should_replay_the_same_event_context_from_the_serialized_model()
    {
        var model = SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(_plan.Model));
        var replay = SemanticExecutionPlan.Compile(model).Plan!;
        var id = replay.Specifications.Values.Single(specification => specification.Name == "Anonymous").Id;
        var run = new SemanticSpecificationRunner().Run(replay, id);
        Assert.True(run.Passed, string.Join("; ", run.Failures));
        ContextBytes(run).ShouldEqual(ContextBytes(Run("Anonymous")));
    }

    static byte[] ContextBytes(SemanticSpecificationRun run) => JsonSerializer.SerializeToUtf8Bytes(
        ((SemanticAccepted)run.Execution).Facts.Select(fact => new { fact.Occurred, fact.CausedBy }));
}
