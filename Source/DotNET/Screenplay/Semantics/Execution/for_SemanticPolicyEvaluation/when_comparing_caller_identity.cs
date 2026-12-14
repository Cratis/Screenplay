// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticPolicyEvaluation;

public class when_comparing_caller_identity : Specification
{
    [Theory]
    [InlineData("authenticated and role \"Approver\" and t.askedBy != $identity.id", null, false)]
    [InlineData("t.askedBy == $identity.id", null, false)]
    [InlineData("not (t.askedBy == $identity.id)", null, false)]
    [InlineData("not (t.askedBy != $identity.id)", null, false)]
    [InlineData("t.askedBy != $identity.id", "user-1", false)]
    [InlineData("t.askedBy != $identity.id", "user-2", true)]
    [InlineData("t.askedBy == $identity.id", "user-1", true)]
    [InlineData("t.askedBy == $identity.id", "user-2", false)]
    [InlineData("t.askedBy == $identity.id or role \"Approver\"", null, false)]
    [InlineData("role \"Supervisor\"", null, false)]
    [InlineData("claim \"department\" matches \"review\"", null, false)]
    void should_run_the_approval_specification(string condition, string? id, bool allowed)
    {
        var model = CompileModel(condition, id, allowed);

        AssertSpecificationPasses(model);
    }

    [Theory]
    [InlineData(SemanticComparisonOperator.LessThan)]
    [InlineData(SemanticComparisonOperator.LessThanOrEqual)]
    [InlineData(SemanticComparisonOperator.GreaterThan)]
    [InlineData(SemanticComparisonOperator.GreaterThanOrEqual)]
    [InlineData(SemanticComparisonOperator.Contains)]
    [InlineData(SemanticComparisonOperator.StartsWith)]
    void should_deny_a_model_comparison_with_no_identifier_even_when_negated(SemanticComparisonOperator @operator)
    {
        var model = CompileModel("t.askedBy == $identity.id", null, false);
        var policy = model.Application.Policies.Single();
        var comparison = (SemanticComparison)((SemanticStatePolicyCondition)policy.Condition).Condition;
        var condition = new SemanticNotPolicyCondition(new SemanticStatePolicyCondition(comparison with { Operator = @operator }));
        var application = model.Application with { Policies = [policy with { Condition = condition }] };

        AssertSpecificationPasses(ExecutableSemanticModel.Create(model.LanguageVersion, model.SemanticVersion, application));
    }

    [Theory]
    [InlineData("t.priority < $identity.id")]
    [InlineData("t.priority <= $identity.id")]
    [InlineData("t.priority > $identity.id")]
    [InlineData("t.priority >= $identity.id")]
    [InlineData("t.askedBy contains $identity.id")]
    [InlineData("t.askedBy starts with $identity.id")]
    [InlineData("t.askedBy != $identity.claims.department")]
    [InlineData("t.askedBy != $identity.roles")]
    [InlineData("t.askedBy != $identity.name")]
    [InlineData("t.askedBy != $identity.userName")]
    [InlineData("t.askedBy != $identity.isAuthenticated")]
    void should_refuse_to_execute_comparisons_outside_the_portable_policy_contract(string condition)
    {
        var result = Compile(condition, null, false);

        result.Value.ShouldBeNull();
        result.Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Code.ShouldEqual(DiagnosticCodes.UnsupportedSemanticSyntax);
    }

    static void AssertSpecificationPasses(ExecutableSemanticModel model)
    {
        var plan = SemanticExecutionPlan.Compile(model).Plan!;
        var run = new SemanticSpecificationRunner().Run(plan, plan.Specifications.Values.Single().Id);

        run.Failures.ShouldBeEmpty();
        run.Passed.ShouldBeTrue();
    }

    static ExecutableSemanticModel CompileModel(string condition, string? id, bool allowed)
    {
        var result = Compile(condition, id, allowed);
        result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        return result.Value!.Model;
    }

    static CompilationResult<SemanticCompilation> Compile(string condition, string? id, bool allowed)
    {
        var source = $$"""
            policy Approver
              reads Ticket as t by ticketId
              require {{condition}}
            module Demo
              feature Review
                slice StateChange Approve
                  command Approve
                    ticketId String identifier
                    authorize Approver
                    produces Approved
                      for ticketId
                  event Approved
                  readmodel Ticket
                    ticketId String key
                    askedBy String
                    priority Int
                  specification ApproveTicket
                    given caller
                      authenticated
                      role "Approver"{{(id is null ? string.Empty : $"\n          id \"{id}\"")}}
                    given readmodel Ticket
                      ticketId = "T-1"
                      askedBy = "user-1"
                      priority = 1
                    when Approve
                      ticketId = "T-1"
                    then {{(allowed ? "Approved" : "denied")}}
            """;
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Demo"));
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument("demo"), "demo", "demo.play", source);
        return new SemanticModelCompiler().Compile("Demo", SemanticDocumentSet.Create([document], catalog));
    }
}
