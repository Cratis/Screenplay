// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.for_Documentation.given;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Semantics.for_SemanticModelBinder.given;

namespace Cratis.Screenplay.for_Documentation;

public class when_running_the_member_loan_limit_fixture : a_semantic_binder
{
    readonly SemanticEvaluator _evaluator = new();
    SemanticExecutionPlan _plan;

    void Establish()
    {
        var source = File.ReadAllText(Path.Combine(DocumentationExamples.Root(), "screenplay", "fixtures", "member-loan-limit.play"));
        new ScreenplayCompiler().Compile(source).Diagnostics.ShouldBeEmpty();
        var bound = Bind(source);
        bound.Diagnostics.ShouldBeEmpty();
        bound.Success.ShouldBeTrue();
        var lowered = SemanticExecutionPlan.Compile(bound.Value!.Model);
        lowered.Plan.ShouldNotBeNull();
        _plan = lowered.Plan!;
    }

    [Theory]
    [InlineData("TakingTheThirdLoan")]
    [InlineData("RefusingTheFourthLoan")]
    [InlineData("BorrowingAgainAfterAReturn")]
    public void should_satisfy_the_authored_expectations(string name)
    {
        var specification = _plan.Specifications.Values.Single(specification => specification.Name == name);
        var run = new SemanticSpecificationRunner().Run(_plan, specification.Id);
        run.Failures.ShouldBeEmpty();
        run.Passed.ShouldBeTrue();
    }

    [Fact]
    void should_reject_returning_a_loan_under_another_member_without_appending()
    {
        var world = WorldWithTwoLoans();
        var result = (SemanticRejected)_evaluator.Execute(_plan, world, Request("ReturnItem", ("itemId", "item-1"), ("memberId", "grace")));
        result.Category.ShouldEqual(SemanticRejectionCategory.Validation);
        result.World.Facts.ShouldEqual(world.Facts);
    }

    [Theory]
    [InlineData("RegisterMember", "memberId", "ada", "OneRegistrationPerMember")]
    [InlineData("RegisterItem", "itemId", "item-1", "OneRegistrationPerItem")]
    public void should_reject_a_second_registration_without_resetting_loan_state(string command, string field, string id, string constraint)
    {
        var world = WorldWithTwoLoans();
        var result = (SemanticRejected)_evaluator.Execute(_plan, world, Request(command, (field, id)));
        result.Category.ShouldEqual(SemanticRejectionCategory.Constraint);
        result.Code.ShouldEqual(constraint);
        result.World.Facts.ShouldEqual(world.Facts);
    }

    [Theory]
    [InlineData("ada", true)]
    [InlineData("grace", false)]
    public void should_conflict_only_when_both_decisions_read_the_same_members_count(string secondMember, bool conflict)
    {
        var world = WorldWithTwoLoans();
        var first = _evaluator.Decide(_plan, world, Request("BorrowItem", ("itemId", "item-3"), ("memberId", "ada")));
        var second = _evaluator.Decide(_plan, world, Request("BorrowItem", ("itemId", "item-4"), ("memberId", secondMember)));

        var committed = (SemanticAccepted)first.Commit(world);
        ShouldRecordBorrow(committed, world, "item-3", "ada");
        var result = second.Commit(committed.World);
        if (conflict)
        {
            ((SemanticConflict)result).Category.ShouldEqual(SemanticConflictCategory.DecisionStateChanged);
            result.World.Facts.ShouldEqual(committed.World.Facts);
        }
        else
        {
            ShouldRecordBorrow((SemanticAccepted)result, committed.World, "item-4", "grace");
        }
    }

    SemanticWorld WorldWithTwoLoans()
    {
        var world = Execute(SemanticWorld.Empty, "RegisterMember", ("memberId", "ada"));
        world = Execute(world, "RegisterMember", ("memberId", "grace"));
        foreach (var item in new[] { "item-1", "item-2", "item-3", "item-4" })
        {
            world = Execute(world, "RegisterItem", ("itemId", item));
        }

        world = Execute(world, "BorrowItem", ("itemId", "item-1"), ("memberId", "ada"));
        return Execute(world, "BorrowItem", ("itemId", "item-2"), ("memberId", "ada"));
    }

    SemanticWorld Execute(SemanticWorld world, string command, params (string Name, string Value)[] values) =>
        ((SemanticAccepted)_evaluator.Execute(_plan, world, Request(command, values))).World;

    SemanticExecutionRequest Request(string command, params (string Name, string Value)[] values)
    {
        var declaration = _plan.Commands.Values.Single(candidate => candidate.Name == command);
        return SemanticExecutionRequest.Create(
            declaration.Id,
            [.. values.Select(value => new SemanticPropertyValue(declaration.Properties.Single(property => property.Name == value.Name).Id, SemanticValue.Text(value.Value)))],
            []);
    }

    void ShouldRecordBorrow(SemanticAccepted result, SemanticWorld before, string item, string member) =>
        result.World.Facts.Skip(before.Facts.Length).Select(fact => (_plan.Events[fact.EventContract].Name, fact.Destination, fact.Values.Single().Value))
            .ShouldEqual([("ItemBorrowed", SemanticValue.Text(item), SemanticValue.Text(member)), ("LoanTaken", SemanticValue.Text(member), SemanticValue.Text(item))]);
}
