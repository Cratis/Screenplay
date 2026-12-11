// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_an_arithmetic_requirement_operand : given.a_refactoring_workspace
{
    [Fact]
    void should_preserve_the_renamed_comparison_through_printing_and_reparse()
    {
        const string source = """
            module Inventory
              feature Reservations
                slice StateChange Reserve
                  event Reserved
                  command Reserve
                    id String identifier
                    a Int
                    b Int
                    validate
                      require a + b <= 10
                        message "Outside range"
                    produces Reserved
                      for id
            """;
        Workspace = ScreenplayWorkspace.Create("Inventory", [Document("inventory", "inventory.play", source)], SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Inventory")));

        var result = Workspace.ProposeProperty(new()
        {
            ExpectedRevision = Workspace.Revision,
            ExpectedCatalogRevision = Workspace.IdentityCatalog.Revision,
            Target = WorkspaceSyntaxIndex.Create(Workspace).Entries.Single(entry => entry.Node is PropertySyntax { Name: "a" }).Handle,
            ExpectedName = "a",
            Action = "rename",
            NewName = "capacity",
            Formatting = WorkspaceAuthoringFormatting.CanonicalizeTouchedDocuments
        });

        Assert.True(result.Accepted, string.Join("; ", result.Conflicts.Select(conflict => conflict.Message)));
        var condition = Assert.IsType<ComparisonConditionSyntax>(WorkspaceSyntaxIndex.Create(result.Workspace).Entries.Single(entry => entry.Node is ComparisonConditionSyntax).Node);
        var arithmetic = Assert.IsType<ArithmeticExpressionSyntax>(condition.LeftExpression);
        Assert.IsType<PathExpressionSyntax>(arithmetic.Left).Path.ShouldEqual("capacity");
        Assert.IsType<PathExpressionSyntax>(arithmetic.Right).Path.ShouldEqual("b");
    }
}
