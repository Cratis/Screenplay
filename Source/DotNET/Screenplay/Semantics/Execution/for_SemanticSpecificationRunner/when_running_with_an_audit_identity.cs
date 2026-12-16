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
                then Observed actor = "fixture-id"
              specification AddsAndSettles
                given identity
                  subject "fixture-id"
                when Add id = "entry-1"
                then Added
                then Observed actor = "fixture-id"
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
        var evaluator = new ReconstructingEvaluator();
        var run = Run(_plan, specification, evaluator);
        Assert.True(run.Passed, string.Join("; ", run.Failures));
        var request = evaluator.Request!;
        request.AuditIdentity.ShouldEqual(new SemanticCausedBy("fixture-id", name, userName));
        (request.Occurrence is not null).ShouldEqual(hasClock);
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
    void should_settle_and_replay_the_same_reaction_when_the_evaluator_reconstructs_facts()
    {
        var model = SemanticModelSerializer.Deserialize(SemanticModelSerializer.Serialize(_plan.Model));
        var replay = SemanticExecutionPlan.Compile(model).Plan!;
        var original = Run("AddsAndSettles");
        var reconstructed = Run(replay, "AddsAndSettles", new ReconstructingEvaluator());
        Assert.True(original.Passed, string.Join("; ", original.Failures));
        Assert.True(reconstructed.Passed, string.Join("; ", reconstructed.Failures));
        var facts = ((SemanticAccepted)reconstructed.Execution).Facts;
        JsonSerializer.SerializeToUtf8Bytes(facts).ShouldEqual(JsonSerializer.SerializeToUtf8Bytes(((SemanticAccepted)original.Execution).Facts));
        var restored = (SemanticAccepted)new SemanticEvaluator().EstablishWorld(replay, facts);
        JsonSerializer.SerializeToUtf8Bytes(restored.World.Facts).ShouldEqual(JsonSerializer.SerializeToUtf8Bytes(facts));
    }

    static SemanticSpecificationRun Run(SemanticExecutionPlan plan, string name, ISemanticEvaluator evaluator)
    {
        var id = plan.Specifications.Values.Single(specification => specification.Name == name).Id;
        return new SemanticSpecificationRunner(evaluator).Run(plan, id);
    }

    sealed class ReconstructingEvaluator : ISemanticEvaluator
    {
        readonly SemanticEvaluator _inner = new();

        public SemanticExecutionRequest? Request { get; private set; }

        public SemanticExecutionResult Execute(SemanticExecutionPlan plan, SemanticWorld world, SemanticExecutionRequest request)
        {
            Request = request;
            var result = _inner.Execute(plan, world, request);
            if (result is not SemanticAccepted accepted) return result;
            return accepted with { Facts = [.. accepted.Facts.Select(fact => fact with { CausedBy = fact.CausedBy is { } identity ? identity with { } : null })] };
        }
    }
}
