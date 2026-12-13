// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Comparison.for_ModelComparison;

public class when_comparing_workflows : Specification
{
    const string Source = """
        concept OrderId : Uuid
        module Sales
          feature Delivery
            slice StateView OrdersView
              readmodel Order
                orderId OrderId key
        workflow FollowOrder
          for Order
          trigger Start manual
            -> Finish
          join Finish all
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_only_report_the_address_gap_for_other_unassigned_declarations(bool hasPersona)
    {
        var source = hasPersona ? Source + "\npersona Operator\n  description \"An operator\"" : Source;
        var difference = ModelComparison.Compare(Model(source), Model(source));

        difference.Declarations.ShouldBeEmpty();
        difference.Sections.SelectMany(section => section.Gaps).Any(gap => gap.Kind == ComparisonGapKind.AddressKeysOnly).ShouldEqual(hasPersona);
    }

    [Fact]
    void should_treat_a_workflow_rename_as_removal_and_addition_even_with_authoritative_identities()
    {
        var before = ComparedModel.WithIdentities(Model(Source).Workspace);
        var after = ComparedModel.WithIdentities(Model(Source.Replace("FollowOrder", "TrackOrder", StringComparison.Ordinal)).Workspace);

        var difference = ModelComparison.Compare(before, after);

        difference.Declarations.Where(change => change.Declaration.Kind == "Workflow").Select(change => change.Change)
            .ShouldContainOnly(DeclarationChangeKind.Removed, DeclarationChangeKind.Added);
    }

    static ComparedModel Model(string source) => ComparedModel.FromSources("Sales", new Dictionary<string, string> { ["application.play"] = source });
}
