// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp.for_McpIndex;

public class when_indexing_a_scenario
{
    const string Source = """
        module Orders
          feature Fulfillment
            scenario OrderToDelivery
              step Place
                when PlaceOrder
            slice StateChange Placing
              command PlaceOrder
        """;

    [Fact]
    void should_list_the_scenario_as_a_feature_declaration_not_a_specification()
    {
        var snapshot = new McpSnapshot([given.synthetic_model.Document("scenarios", Source)]);
        snapshot.Index.Find("Orders.Fulfillment.OrderToDelivery", "Scenario").Length.ShouldEqual(1);
        snapshot.Index.Find("Orders.Fulfillment.OrderToDelivery", "Specification").ShouldBeEmpty();
    }

    [Fact]
    void should_refuse_execution_of_the_application_at_the_scenario()
    {
        var workspace = ScreenplayWorkspace.Create("Orders",
            [WorkspaceDocument.Create("orders", PortablePlayPath.Parse("orders.play"), Encoding.UTF8.GetBytes(Source))],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Orders")));
        var report = McpSpecificationExecution.Run(workspace);
        report.Outcome.ShouldEqual("unbound");
        report.Executed.ShouldEqual(0);
        var refusal = Assert.Single(report.Diagnostics, diagnostic => diagnostic.Code == DiagnosticCodes.UnsupportedSemanticSyntax);
        refusal.Arguments["issue"].ShouldEqual(DiagnosticArguments.ForIssue("Cratis/Screenplay#394")["issue"]);
        refusal.Arguments["subject"].ShouldEqual(DiagnosticArgument.Declaration("scenario", ["Orders", "Fulfillment", "OrderToDelivery"]));
        refusal.Location.Line.ShouldEqual(3);
    }
}
