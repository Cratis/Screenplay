// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

[PerFactSpecificationLifecycle]
public class when_following_a_command_approver_reference : given.a_refactoring_workspace
{
    [Fact]
    void should_rename_the_approval_reference_along_with_its_persona()
    {
        const string source = """
            policy Reviewers
              require role "reviewer"
            persona Clerk
              policy Reviewers
            module Ledger
              feature Settlements
                slice StateChange Releases
                  command Release
                    approve by Clerk
                    produces event Released
            """;
        Workspace = ScreenplayWorkspace.Create("Ledger", [Document("ledger", "application.play", source)], SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Ledger")));
        const string newName = "Approvers";
        var request = Rename<PersonaSyntax>("Clerk", newName);
        var result = Workspace.ProposeRename(request);
        Assert.True(result.Accepted, string.Join(Environment.NewLine, result.Conflicts.Select(conflict => conflict.Message)));
        var reparsed = new ScreenplayCompiler().Compile(result.Workspace!.Documents.Single().Text);
        reparsed.Success.ShouldBeTrue();
        reparsed.Value!.Modules.Single().Features.Single().Slices.Single().Commands.Single().Approve!.By.ShouldEqual(newName);
    }
}
