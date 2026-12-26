// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticPolicyEvaluation;

public class when_an_anonymous_policy_is_joined_with_and : Specification
{
    static readonly SemanticApplication _application = new(default, "Anonymous", [], [], [])
    {
        Policies =
        [
            new("Anyone", new SemanticAnonymousCondition()),
            new("SignedIn", new SemanticAuthenticatedCondition()),
            new("Staff", new SemanticRoleCondition("Staff")),
            new("Admin", new SemanticRoleCondition("Admin")),
            new("Opaque", new SemanticOpaquePolicyCondition("opaque")),
            new("Reading", new SemanticAnonymousCondition()) { Reads = [new("account", default, "accountId")] }
        ]
    };

    static SemanticPolicyOutcome Outcome(string other, bool anonymousLast, SemanticCaller? caller)
    {
        SemanticPolicyReference anyone = new("Anyone");
        SemanticPolicyReference decides = new(other);
        var authorization = new SemanticLogicalAuthorization(
            anonymousLast ? decides : anyone,
            SemanticLogicalOperator.And,
            anonymousLast ? anyone : decides);

        return Evaluate(authorization, caller);
    }

    static SemanticPolicyOutcome Evaluate(SemanticAuthorization authorization, SemanticCaller? caller) =>
        SemanticPolicyEvaluation.Evaluate(authorization, _application, caller, new Dictionary<string, SemanticValue>(), null, [], cancellationToken: TestContext.Current.CancellationToken).Outcome;

    [Theory]
    [InlineData("SignedIn", false, false, "", false)]
    [InlineData("SignedIn", true, false, "", false)]
    [InlineData("SignedIn", false, true, "", true)]
    [InlineData("SignedIn", true, true, "", true)]
    [InlineData("Staff", false, true, "Other", false)]
    [InlineData("Staff", true, true, "Other", false)]
    [InlineData("Staff", false, true, "Staff", true)]
    [InlineData("Staff", true, true, "Staff", true)]
    void should_leave_the_decision_to_the_other_policy(string other, bool anonymousLast, bool authenticated, string role, bool allowed) =>
        Outcome(other, anonymousLast, new(authenticated, role.Length == 0 ? [] : [role], [])).ShouldEqual(allowed ? SemanticPolicyOutcome.Allow : SemanticPolicyOutcome.Deny);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_deny_a_missing_caller(bool anonymousLast) => Outcome("SignedIn", anonymousLast, null).ShouldEqual(SemanticPolicyOutcome.Deny);

    [Theory]
    [InlineData("Other", false)]
    [InlineData("Staff", true)]
    [InlineData("Admin", true)]
    void should_leave_the_decision_to_a_group_of_others(string role, bool allowed) => Evaluate(
        new SemanticLogicalAuthorization(
            new SemanticPolicyReference("Anyone"),
            SemanticLogicalOperator.And,
            new SemanticLogicalAuthorization(new SemanticPolicyReference("Staff"), SemanticLogicalOperator.Or, new SemanticPolicyReference("Admin"))),
        new(true, [role], [])).ShouldEqual(allowed ? SemanticPolicyOutcome.Allow : SemanticPolicyOutcome.Deny);

    [Fact]
    void should_leave_an_opaque_policy_without_a_provider_unsupported() => Evaluate(
        new SemanticLogicalAuthorization(new SemanticPolicyReference("Anyone"), SemanticLogicalOperator.And, new SemanticPolicyReference("Opaque")),
        new(true, [], [])).ShouldEqual(SemanticPolicyOutcome.Unsupported);

    [Fact]
    void should_hold_the_anonymous_policy_without_reading_state() => SemanticPolicyEvaluation.Evaluate(
        new SemanticLogicalAuthorization(new SemanticPolicyReference("Reading"), SemanticLogicalOperator.And, new SemanticPolicyReference("SignedIn")),
        _application,
        new(true, [], []),
        new Dictionary<string, SemanticValue>(),
        null,
        [],
        cancellationToken: TestContext.Current.CancellationToken).Outcome.ShouldEqual(SemanticPolicyOutcome.Allow);
}
