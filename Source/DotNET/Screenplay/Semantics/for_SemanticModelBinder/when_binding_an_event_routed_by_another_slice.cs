// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder;

public class when_binding_an_event_routed_by_another_slice : given.a_semantic_binder
{
    const string Kari = "\"kari\"";
    const string KariId = "\"33333333-3333-4333-8333-000000000003\"";

    static string Source(string memberType, string itemType, string member, string action = "given LoanTaken") => $$"""
        concept ItemId   : {{itemType}}
        concept MemberId : {{memberType}}
        module Lending
          feature Loans
            slice StateChange BorrowItem
              command BorrowItem
                itemId   ItemId identifier
                memberId MemberId
                produces ItemBorrowed
                  for itemId
                  memberId = memberId
                produces LoanTaken
                  for memberId
                  itemId = itemId
              event ItemBorrowed
                memberId MemberId
              event LoanTaken
                itemId ItemId
            slice StateChange ReturnItem
              command ReturnItem
                itemId   ItemId identifier
                produces ItemReturned
                  for itemId
              event ItemReturned
              specification Returning
                {{action}}
                  for {{member}}
                  itemId = "11111111-1111-4111-8111-000000000001"
                when ReturnItem
                  itemId = "11111111-1111-4111-8111-000000000001"
                then ItemReturned
                  for "11111111-1111-4111-8111-000000000001"
        """;

    [Theory]
    [InlineData("String", "Uuid", Kari)]
    [InlineData("String", "String", Kari)]
    [InlineData("Uuid", "Uuid", KariId)]
    void should_type_the_given_by_the_property_the_producing_command_routes_it_to(string memberType, string itemType, string member) =>
        ShouldPass(Source(memberType, itemType, member));

    [Fact]
    void should_type_a_named_example_the_same_way() =>
        ShouldPass(WithExample(Source("String", "Uuid", Kari), Kari));

    [Fact]
    void should_type_an_event_a_reaction_appends_to_the_same_source() =>
        ShouldPass(Source("String", "Uuid", Kari, "given LoanCounted") + """

            slice Automation CountLoan
              event LoanCounted
                itemId ItemId
              reaction CountLoan
                when LoanTaken
                  produces LoanCounted
                    itemId = itemId
        """);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_use_the_projected_identity_when_a_reaction_routes_the_event_by_another_type(bool asExample)
    {
        const string item = "\"11111111-1111-4111-8111-000000000001\"";
        var source = Source("String", "Uuid", item) + """

            slice Automation ImportLoan
              event LoanImported
                item ItemId
              reaction ImportLoan
                when LoanImported
                  produces LoanTaken
                    for item
                    itemId = item
            slice StateView LoanOverview
              readmodel Loan
                id ItemId key
                count Int
              projection LoanProjection => Loan
                from LoanTaken key $eventSourceId
                  increment count
        """;
        ShouldPass(asExample ? WithExample(source, item) : source);
    }

    [Theory]
    [InlineData("itemId ItemId identifier")]
    [InlineData("memberId MemberId identifier\n                itemId ItemId")]
    void should_prefer_the_projected_identity_to_a_lifecycle_subject_when_commands_route_the_event_by_different_types(string renewProperties)
    {
        var source = Source("String", "Uuid", Kari);
        source = source[..source.IndexOf("      specification Returning", StringComparison.Ordinal)] + $$"""
            slice StateChange RenewItem
              command RenewItem
                {{renewProperties}}
                produces LoanTaken
                  for itemId
                  itemId = itemId
            slice StateChange OpenDesk
              command OpenDesk
                deskId DeskId identifier
                produces DeskOpened
                  for deskId
              event DeskOpened
            slice StateView Desks
              readmodel Desk
                id DeskId key
                openings Int
              projection DeskProjection => Desk
                from DeskOpened key $eventSourceId
                  increment openings
            slice StateView LoanOverview
              readmodel Loan
                id ItemId key
                count Int
              projection LoanProjection => Loan
                from LoanTaken key $eventSourceId
                  increment count
        concept DeskId : String
        statemachine DeskLifecycle
          follows Desk
          state Closed initial
            on DeskOpened -> Open
          state Open final
          specification Opening
            given LoanTaken
              for "11111111-1111-4111-8111-000000000001"
              itemId = "11111111-1111-4111-8111-000000000001"
            when append DeskOpened
              for "front"
            then state Open
        """;
        var result = Bind(source);
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(value => value.Message)));
        var specification = SemanticLifecycleRunner.RunAll(result.Value!.Model).Single();
        specification.Failures.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Uuid", Kari, "found 'kari'")]
    [InlineData("String", "42", "found 42")]
    void should_refuse_a_value_of_another_type_and_name_the_event_and_both_types(string memberType, string member, string found)
    {
        var diagnostic = Bind(Source(memberType, "Uuid", member)).Diagnostics.Single(value => value.Severity == DiagnosticSeverity.Error);
        diagnostic.Code.ShouldEqual(DiagnosticCodes.InvalidSemanticBinding);
        diagnostic.Message.ShouldContain("'LoanTaken'");
        diagnostic.Message.ShouldContain("'MemberId'");
        diagnostic.Message.ShouldContain(found);
    }

    static string WithExample(string source, string member)
    {
        const string values = "itemId = \"11111111-1111-4111-8111-000000000001\"";
        var given = $"given LoanTaken\n          for {member}\n          {values}";
        source.ShouldContain(given);
        return source.Replace(given, "given SavedLoan")
            .Replace("      specification Returning", $"      example SavedLoan : LoanTaken\n        for {member}\n        {values}\n      specification Returning");
    }

    void ShouldPass(string source)
    {
        var result = Bind(source);
        Assert.True(result.Success, string.Join('\n', result.Diagnostics.Select(value => value.Message)));
        var plan = SemanticExecutionPlan.Compile(result.Value!.Model).Plan!;
        var run = new SemanticSpecificationRunner().Run(plan, plan.Specifications.Values.Single().Id);
        run.Failures.ShouldBeEmpty();
        run.Passed.ShouldBeTrue();
    }
}
